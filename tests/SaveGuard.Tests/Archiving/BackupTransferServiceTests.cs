using System.IO.Compression;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Archiving;
using SaveGuard.Infrastructure.Config;
using Xunit;

namespace SaveGuard.Tests.Archiving;

public sealed class BackupTransferServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(
        Path.GetTempPath(), "SaveGuardTransferTests", Guid.NewGuid().ToString("N"));
    private readonly AppPaths _paths;
    private readonly BackupTransferService _service;

    public BackupTransferServiceTests()
    {
        _paths = new AppPaths(Path.Combine(_tempRoot, "appdata"));
        _paths.EnsureCreated();
        _service = new BackupTransferService(_paths, NullLogger<BackupTransferService>.Instance);
    }

    [Fact]
    public void ExportAndImport_RestoresProfilesAndBackupFiles()
    {
        var sourceProfile = new GameProfile { Name = "Game" };
        var sourceFolder = _paths.GetGameBackupsFolder(sourceProfile.Id);
        Directory.CreateDirectory(sourceFolder);
        var backupPath = Path.Combine(sourceFolder, "quick.zip");
        using (var backup = ZipFile.Open(backupPath, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(backup.CreateEntry("save.dat").Open()))
        {
            writer.Write("save-data");
        }

        var packagePath = Path.Combine(_tempRoot, "transfer.zip");
        _service.Export(packagePath, new[] { sourceProfile });

        var profiles = _service.ReadProfiles(packagePath);
        profiles.Should().ContainSingle().Which.Name.Should().Be("Game");

        var targetId = Guid.NewGuid();
        _service.ImportBackups(packagePath, new Dictionary<Guid, Guid>
        {
            [sourceProfile.Id] = targetId,
        });

        var importedBackup = Path.Combine(_paths.GetGameBackupsFolder(targetId), "quick.zip");
        using var imported = ZipFile.OpenRead(importedBackup);
        using var reader = new StreamReader(imported.GetEntry("save.dat")!.Open());
        reader.ReadToEnd().Should().Be("save-data");
    }

    [Fact]
    public void ReadProfiles_RejectsUnsafePackageEntryPaths()
    {
        var packagePath = Path.Combine(_tempRoot, "unsafe.zip");
        var profile = new GameProfile { Name = "Game" };
        using (var package = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(package.CreateEntry("profiles.json").Open()))
            {
                writer.Write(JsonSerializer.Serialize(
                    new[] { profile },
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
            }

            package.CreateEntry($"backups/{profile.Id:N}/../../outside.zip");
        }

        var act = () => _service.ReadProfiles(packagePath);

        act.Should().Throw<InvalidDataException>()
            .WithMessage("*неизвестную запись*");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
