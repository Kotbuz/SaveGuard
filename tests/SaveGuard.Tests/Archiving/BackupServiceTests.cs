using System.IO.Compression;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Archiving;
using SaveGuard.Infrastructure.Config;
using Xunit;

namespace SaveGuard.Tests.Archiving;

public sealed class BackupServiceTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _savesFolder;
    private readonly AppPaths _paths;
    private readonly BackupService _service;

    public BackupServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "SaveGuardBackupTests", Guid.NewGuid().ToString("N"));
        _savesFolder = Path.Combine(_tempRoot, "saves");
        Directory.CreateDirectory(_savesFolder);

        _paths = new AppPaths(Path.Combine(_tempRoot, "appdata"));
        _paths.EnsureCreated();
        _service = new BackupService(_paths, NullLogger<BackupService>.Instance);
    }

    [Fact]
    public void CreateBackup_ArchivesAllFilesRecursively()
    {
        var game = NewGame();
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "save-one");
        Directory.CreateDirectory(Path.Combine(_savesFolder, "profile"));
        File.WriteAllText(Path.Combine(_savesFolder, "profile", "config.dat"), "cfg");

        var entry = _service.CreateBackup(game, BackupReason.Auto);

        File.Exists(entry.ArchivePath).Should().BeTrue();
        entry.SizeBytes.Should().BeGreaterThan(0);
        entry.IsQuick.Should().BeFalse();

        using var archive = ZipFile.OpenRead(entry.ArchivePath);
        archive.Entries.Select(e => e.FullName)
            .Should().BeEquivalentTo("slot1.sav", "profile/config.dat");
    }

    [Fact]
    public void CreateBackup_WithFileFilter_OnlyIncludesMatchingFiles()
    {
        var game = NewGame();
        game.SelectionMode = SaveSelectionMode.Filter;
        game.FileFilter = "*.sav";
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "save-one");
        File.WriteAllText(Path.Combine(_savesFolder, "settings.ini"), "not a save");

        var entry = _service.CreateBackup(game, BackupReason.Manual);

        using var archive = ZipFile.OpenRead(entry.ArchivePath);
        archive.Entries.Select(e => e.FullName).Should().ContainSingle().Which.Should().Be("slot1.sav");
    }

    [Fact]
    public void CreateBackup_NoFiles_Throws()
    {
        var game = NewGame();

        var act = () => _service.CreateBackup(game, BackupReason.Auto);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void CreateQuickBackup_OverwritesPreviousQuickFile()
    {
        var game = NewGame();
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "v1");

        var first = _service.CreateQuickBackup(game);
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "v2-longer-content");
        var second = _service.CreateQuickBackup(game);

        first.ArchivePath.Should().Be(second.ArchivePath);
        Path.GetFileName(second.ArchivePath).Should().Be("quick.zip");
        second.IsQuick.Should().BeTrue();

        using var archive = ZipFile.OpenRead(second.ArchivePath);
        using var reader = new StreamReader(archive.GetEntry("slot1.sav")!.Open());
        reader.ReadToEnd().Should().Be("v2-longer-content");
    }

    [Fact]
    public void ApplyRetention_RemovesArchivesBeyondMaxCount()
    {
        var game = NewGame();
        game.MaxBackups = 2;
        game.MaxAgeDays = 0;
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "data");

        for (var i = 0; i < 4; i++)
        {
            _service.CreateBackup(game, BackupReason.Auto);
            Thread.Sleep(1100); // гарантируем разное время записи файлов
        }

        var gameFolder = _paths.GetGameBackupsFolder(game.Id);
        Directory.EnumerateFiles(gameFolder, "*.zip").Should().HaveCount(2);
    }

    [Fact]
    public void ApplyRetention_RemovesArchivesOlderThanMaxAge()
    {
        var game = NewGame();
        game.MaxBackups = 0;
        game.MaxAgeDays = 7;
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "data");

        var oldEntry = _service.CreateBackup(game, BackupReason.Auto);
        var gameFolder = _paths.GetGameBackupsFolder(game.Id);

        // Состариваем архив на 30 дней.
        File.SetLastWriteTimeUtc(oldEntry.ArchivePath, DateTime.UtcNow.AddDays(-30));

        _service.ApplyRetention(game);

        File.Exists(oldEntry.ArchivePath).Should().BeFalse();
    }

    [Fact]
    public void ApplyRetention_DoesNotTouchQuickArchive()
    {
        var game = NewGame();
        game.MaxBackups = 1;
        game.MaxAgeDays = 1;
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "data");

        var quick = _service.CreateQuickBackup(game);
        File.SetLastWriteTimeUtc(quick.ArchivePath, DateTime.UtcNow.AddDays(-100));

        _service.ApplyRetention(game);

        File.Exists(quick.ArchivePath).Should().BeTrue();
    }

    [Fact]
    public void CreateBackup_RejectsSuspiciouslySmallArchive()
    {
        var game = NewGame();
        game.MaxBackups = 0;
        game.MaxAgeDays = 0;
        game.ValidateBackupSize = true;
        game.BackupSizeTolerancePercent = 30;

        // Несколько «нормальных» бэкапов крупного (плохо сжимаемого) файла.
        File.WriteAllBytes(Path.Combine(_savesFolder, "slot1.sav"), RandomBytes(200_000));
        _service.CreateBackup(game, BackupReason.Auto);
        Thread.Sleep(1100); // гарантируем разное имя архива (точность до секунды)
        _service.CreateBackup(game, BackupReason.Auto);

        // Теперь файл внезапно почти пустой — размер резко упадёт.
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "tiny");

        var act = () => _service.CreateBackup(game, BackupReason.Auto);

        act.Should().Throw<SaveGuard.Core.BackupValidationException>();
        Directory.EnumerateFiles(_paths.GetGameBackupsFolder(game.Id), "*.tmp")
            .Should().BeEmpty();
    }

    [Fact]
    public void ValidateArchive_RejectsUnexpectedEntryList()
    {
        var archivePath = Path.Combine(_tempRoot, "invalid.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("actual.sav");
        }

        var act = () => BackupService.ValidateArchive(archivePath, new[] { "expected.sav" });

        act.Should().Throw<InvalidDataException>()
            .WithMessage("*состав файлов не совпадает*");
    }

    [Fact]
    public void ValidateArchive_RejectsUnreadableArchive()
    {
        var archivePath = Path.Combine(_tempRoot, "invalid.zip");
        File.WriteAllText(archivePath, "not a zip archive");

        var act = () => BackupService.ValidateArchive(archivePath, Array.Empty<string>());

        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void CreateBackup_WithoutHistory_DoesNotReject()
    {
        var game = NewGame();
        game.ValidateBackupSize = true;

        // Первый бэкап сравнивать не с чем — он должен создаться.
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "tiny");

        var entry = _service.CreateBackup(game, BackupReason.Auto);

        File.Exists(entry.ArchivePath).Should().BeTrue();
    }

    [Fact]
    public void CreateBackup_ValidationDisabled_AllowsSmallArchive()
    {
        var game = NewGame();
        game.MaxBackups = 0;
        game.MaxAgeDays = 0;
        game.ValidateBackupSize = false;

        File.WriteAllBytes(Path.Combine(_savesFolder, "slot1.sav"), RandomBytes(200_000));
        _service.CreateBackup(game, BackupReason.Auto);
        _service.CreateBackup(game, BackupReason.Auto);

        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "tiny");

        var entry = _service.CreateBackup(game, BackupReason.Auto);

        File.Exists(entry.ArchivePath).Should().BeTrue();
    }

    [Fact]
    public void CreateBackup_MedianValidationIgnoresSingleOutlier()
    {
        var game = NewGame();
        game.MaxBackups = 0;
        game.MaxAgeDays = 0;
        game.ValidateBackupSize = true;
        game.BackupSizeTolerancePercent = 30;

        var savePath = Path.Combine(_savesFolder, "slot1.sav");
        for (var i = 0; i < 3; i++)
        {
            File.WriteAllBytes(savePath, RandomBytes(200_000));
            _service.CreateBackup(game, BackupReason.Auto);
            Thread.Sleep(1100);
        }

        File.WriteAllBytes(savePath, RandomBytes(1_000_000));
        _service.CreateBackup(game, BackupReason.Auto);
        Thread.Sleep(1100);

        File.WriteAllBytes(savePath, RandomBytes(150_000));

        var act = () => _service.CreateBackup(game, BackupReason.Auto);

        act.Should().NotThrow();
    }

    private static byte[] RandomBytes(int count)
    {
        var buffer = new byte[count];
        Random.Shared.NextBytes(buffer);
        return buffer;
    }

    [Fact]
    public void FailedQuickBackupKeepsLastArchive()
    {
        var game = NewGame();
        var path = Path.Combine(_savesFolder, "slot.sav");
        File.WriteAllText(path, "original");
        var entry = _service.CreateQuickBackup(game);
        var original = File.ReadAllBytes(entry.ArchivePath);
        using var locked = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Action save = () => _service.CreateQuickBackup(game);
        save.Should().Throw<IOException>();
        File.ReadAllBytes(entry.ArchivePath).Should().Equal(original);
    }

    [Fact]
    public void PreviewHonorsCancellation()
    {
        Action scan = () => _service.GetBackupFilePreview(NewGame(), new CancellationToken(true));
        scan.Should().Throw<OperationCanceledException>();
    }

    [Fact]
    public void AutoDetectsRenameAndSkipsUnchangedFiles()
    {
        var game = NewGame();
        var file = Path.Combine(_savesFolder, "first");
        File.WriteAllText(file, "state");
        _service.CreateIfChanged(game).Should().NotBeNull();
        _service.CreateIfChanged(game).Should().BeNull();
        File.Move(file, file + "2");
        _service.CreateIfChanged(game).Should().NotBeNull();
    }

    [Fact]
    public async Task ConcurrentManualBackupsProduceDistinctArchives()
    {
        var game = NewGame();
        game.MaxBackups = 0;
        File.WriteAllText(Path.Combine(_savesFolder, "save"), "data");
        var entries = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => Task.Run(() => _service.CreateBackup(game, BackupReason.Manual))));
        entries.Select(x => x.ArchivePath).Should().OnlyHaveUniqueItems();
        foreach (var entry in entries)
        {
            using var zip = ZipFile.OpenRead(entry.ArchivePath);
            zip.Entries.Should().ContainSingle();
        }
    }

    [Fact]
    public void SingleFileMustStayWithinSaveFolder()
    {
        var game = NewGame();
        game.SelectionMode = SaveSelectionMode.SingleFile;
        game.SingleFilePath = Path.Combine("..", "other.dat");
        Action preview = () => _service.GetBackupFilePreview(game);
        preview.Should().Throw<InvalidDataException>();
    }

    [Theory]
    [InlineData("Optimal")]
    [InlineData("Fastest")]
    [InlineData("NoCompression")]
    public void CompressionOptionsPreserveContent(string level)
    {
        _service.Compression = level;
        File.WriteAllText(Path.Combine(_savesFolder, "slot"), "data");
        var entry = _service.CreateBackup(NewGame(), BackupReason.Manual);
        using var zip = ZipFile.OpenRead(entry.ArchivePath);
        using var reader = new StreamReader(zip.GetEntry("slot")!.Open());
        reader.ReadToEnd().Should().Be("data");
    }

    private GameProfile NewGame() => new()
    {
        Name = "Test Game",
        SaveFolder = _savesFolder,
        SelectionMode = SaveSelectionMode.WholeFolder,
    };

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
