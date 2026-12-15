using System.IO.Compression;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.Infrastructure.Archiving;

/// <summary>Экспорт и импорт профилей игр вместе с их архивами бэкапов.</summary>
public sealed class BackupTransferService : IBackupTransferService
{
    private const string ProfilesEntryName = "profiles.json";
    private const string BackupsFolderName = "backups";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IAppPaths _paths;
    private readonly ILogger<BackupTransferService> _logger;

    public BackupTransferService(IAppPaths paths, ILogger<BackupTransferService> logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public void Export(string packagePath, IReadOnlyCollection<GameProfile> games)
    {
        lock (BackupService.ArchiveGate) ExportCore(packagePath, games);
    }

    private void ExportCore(string packagePath, IReadOnlyCollection<GameProfile> games)
    {
        var tempPath = packagePath + ".tmp";
        try
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            using (var archive = ZipFile.Open(tempPath, ZipArchiveMode.Create))
            {
                var profilesEntry = archive.CreateEntry(ProfilesEntryName);
                using (var stream = profilesEntry.Open())
                {
                    JsonSerializer.Serialize(stream, games, SerializerOptions);
                }

                foreach (var game in games)
                {
                    var gameFolder = _paths.GetGameBackupsFolder(game.Id);
                    if (!Directory.Exists(gameFolder))
                    {
                        continue;
                    }

                    foreach (var backupPath in Directory.EnumerateFiles(gameFolder, "*.zip"))
                    {
                        var entryName = $"{BackupsFolderName}/{game.Id:N}/{Path.GetFileName(backupPath)}";
                        var entry = archive.CreateEntry(entryName, CompressionLevel.NoCompression);
                        using var source = new FileStream(
                            backupPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var destination = entry.Open();
                        source.CopyTo(destination);
                    }
                }
            }

            File.Move(tempPath, packagePath, overwrite: true);
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    public IReadOnlyList<GameProfile> ReadProfiles(string packagePath)
    {
        using var archive = ZipFile.OpenRead(packagePath);
        var profilesEntry = archive.GetEntry(ProfilesEntryName)
            ?? throw new InvalidDataException("Пакет SaveGuard не содержит profiles.json.");
        RestoreService.CheckLimits(archive);
        if (profilesEntry.Length > 16 * 1024 * 1024) throw new InvalidDataException(ProfilesEntryName);
        using var profilesStream = profilesEntry.Open();
        var profiles = JsonSerializer.Deserialize<List<GameProfile>>(profilesStream, SerializerOptions)
            ?? throw new InvalidDataException("Список профилей в пакете пуст или повреждён.");

        ValidateProfiles(profiles);
        ValidatePackageEntries(archive, profiles);
        return profiles;
    }

    public void ImportBackups(string packagePath, IReadOnlyDictionary<Guid, Guid> profileIdMap)
    {
        lock (BackupService.ArchiveGate) ImportCore(packagePath, profileIdMap);
    }

    private void ImportCore(string packagePath, IReadOnlyDictionary<Guid, Guid> profileIdMap)
    {
        using var archive = ZipFile.OpenRead(packagePath);
        var profilesEntry = archive.GetEntry(ProfilesEntryName)
            ?? throw new InvalidDataException("Пакет SaveGuard не содержит profiles.json.");
        RestoreService.CheckLimits(archive);
        if (profilesEntry.Length > 16 * 1024 * 1024) throw new InvalidDataException(ProfilesEntryName);
        using var profilesStream = profilesEntry.Open();
        var profiles = JsonSerializer.Deserialize<List<GameProfile>>(profilesStream, SerializerOptions)
            ?? throw new InvalidDataException("Список профилей в пакете пуст или повреждён.");
        ValidateProfiles(profiles);
        ValidatePackageEntries(archive, profiles);

        var sourceIds = profiles.Select(game => game.Id).ToHashSet();
        if (profileIdMap.Keys.Any(id => !sourceIds.Contains(id)) ||
            profileIdMap.Values.Any(id => id == Guid.Empty))
        {
            throw new InvalidDataException("Некорректное сопоставление профилей для импорта.");
        }

        foreach (var entry in archive.Entries)
        {
            if (!TryParseBackupEntry(entry.FullName, out var sourceId, out var fileName) ||
                !profileIdMap.TryGetValue(sourceId, out var targetId))
            {
                continue;
            }

            var targetFolder = _paths.GetGameBackupsFolder(targetId);
            Directory.CreateDirectory(targetFolder);
            var targetPath = Path.Combine(targetFolder, fileName);
            var tempPath = targetPath + ".import.tmp";

            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }

                using (var source = entry.Open())
                using (var destination = new FileStream(
                           tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    source.CopyTo(destination);
                }

                string[] entryNames;
                using (var importedArchive = ZipFile.OpenRead(tempPath))
                {
                    entryNames = importedArchive.Entries.Select(item => item.FullName).ToArray();
                    if (entryNames.Length == 0 || entryNames.Any(name => name.EndsWith('/')))
                    {
                        throw new InvalidDataException(
                            $"Архив бэкапа \"{fileName}\" пуст или содержит некорректные записи.");
                    }
                }

                BackupService.ValidateArchive(tempPath, entryNames);
                File.Move(tempPath, targetPath, overwrite: true);
            }
            catch
            {
                TryDelete(tempPath);
                throw;
            }
        }
    }

    private static void ValidateProfiles(IReadOnlyCollection<GameProfile> profiles)
    {
        if (profiles.Any(game => game.Id == Guid.Empty || string.IsNullOrWhiteSpace(game.Name) ||
                (!string.IsNullOrWhiteSpace(game.SingleFilePath) &&
                    (Path.IsPathRooted(game.SingleFilePath) || game.SingleFilePath.Contains(':') ||
                     game.SingleFilePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains("..")))) ||
            profiles.Select(game => game.Id).Distinct().Count() != profiles.Count)
        {
            throw new InvalidDataException("В пакете указаны некорректные или повторяющиеся профили.");
        }
    }

    private static void ValidatePackageEntries(
        ZipArchive archive,
        IReadOnlyCollection<GameProfile> profiles)
    {
        var profileIds = profiles.Select(game => game.Id).ToHashSet();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            if (!names.Add(entry.FullName))
            {
                throw new InvalidDataException($"Пакет содержит повторяющуюся запись \"{entry.FullName}\".");
            }

            if (entry.FullName == ProfilesEntryName)
            {
                continue;
            }

            if (!TryParseBackupEntry(entry.FullName, out var profileId, out _))
            {
                throw new InvalidDataException($"Пакет содержит неизвестную запись \"{entry.FullName}\".");
            }

            if (!profileIds.Contains(profileId))
            {
                throw new InvalidDataException($"Архив \"{entry.FullName}\" не связан с профилем пакета.");
            }
        }
    }

    private static bool TryParseBackupEntry(string entryName, out Guid profileId, out string fileName)
    {
        profileId = Guid.Empty;
        fileName = string.Empty;
        var parts = entryName.Split('/');
        if (parts.Length != 3 ||
            parts[0] != BackupsFolderName ||
            !Guid.TryParseExact(parts[1], "N", out profileId) ||
            string.IsNullOrWhiteSpace(parts[2]) ||
            !string.Equals(Path.GetFileName(parts[2]), parts[2], StringComparison.Ordinal) ||
            !string.Equals(Path.GetExtension(parts[2]), ".zip", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        fileName = parts[2];
        return true;
    }

    private void TryDelete(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось удалить временный файл переноса {File}", path);
        }
    }
}
