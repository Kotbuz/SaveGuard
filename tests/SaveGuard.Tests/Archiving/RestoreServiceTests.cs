using System.IO.Compression;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Archiving;
using SaveGuard.Infrastructure.Config;
using Xunit;

namespace SaveGuard.Tests.Archiving;

public sealed class RestoreServiceTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _savesFolder;
    private readonly AppPaths _paths;
    private readonly BackupService _backupService;
    private readonly RestoreService _restoreService;

    public RestoreServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "SaveGuardRestoreTests", Guid.NewGuid().ToString("N"));
        _savesFolder = Path.Combine(_tempRoot, "saves");
        Directory.CreateDirectory(_savesFolder);

        _paths = new AppPaths(Path.Combine(_tempRoot, "appdata"));
        _paths.EnsureCreated();
        _backupService = new BackupService(_paths, NullLogger<BackupService>.Instance);
        _restoreService = new RestoreService(_backupService, NullLogger<RestoreService>.Instance);
    }

    [Fact]
    public void Restore_BringsBackFileContents()
    {
        var game = NewGame();
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "good-save");
        var entry = _backupService.CreateBackup(game, BackupReason.Manual);

        // Портитим текущее сохранение.
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "corrupted");

        var result = _restoreService.Restore(game, entry, createSafetyBackup: false);

        result.Success.Should().BeTrue();
        result.RestoredFileCount.Should().Be(1);
        File.ReadAllText(Path.Combine(_savesFolder, "slot1.sav")).Should().Be("good-save");
    }

    [Fact]
    public void Restore_CreatesSafetyBackup_OfCurrentState()
    {
        var game = NewGame();
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "v1");
        var entry = _backupService.CreateBackup(game, BackupReason.Manual);

        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "v2-current");

        var result = _restoreService.Restore(game, entry, createSafetyBackup: true);

        result.Success.Should().BeTrue();
        result.PreRestoreBackup.Should().NotBeNull();
        File.Exists(result.PreRestoreBackup!.ArchivePath).Should().BeTrue();

        // Страховочный бэкап должен содержать именно текущее (v2) состояние.
        using var archive = ZipFile.OpenRead(result.PreRestoreBackup.ArchivePath);
        using var reader = new StreamReader(archive.GetEntry("slot1.sav")!.Open());
        reader.ReadToEnd().Should().Be("v2-current");
    }

    [Fact]
    public void Restore_MissingArchive_Fails()
    {
        var game = NewGame();
        var entry = new BackupEntry { ArchivePath = Path.Combine(_tempRoot, "missing.zip") };

        var result = _restoreService.Restore(game, entry, createSafetyBackup: false);

        result.Success.Should().BeFalse();
    }

    [Fact]
    public void Restore_WhenTargetFileLocked_ReportsFileLocked()
    {
        var game = NewGame();
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "good");
        var entry = _backupService.CreateBackup(game, BackupReason.Manual);

        // Открываем целевой файл на запись, чтобы восстановление не смогло его заменить.
        var targetPath = Path.Combine(_savesFolder, "slot1.sav");
        using var lockStream = new FileStream(
            targetPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var result = _restoreService.Restore(game, entry, createSafetyBackup: false);

        result.Success.Should().BeFalse();
        result.LikelyFileLocked.Should().BeTrue();
    }

    [Fact]
    public void Restore_RestoresNestedFiles()
    {
        var game = NewGame();
        var nested = Path.Combine(_savesFolder, "profile");
        Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "config.dat"), "nested-content");
        var entry = _backupService.CreateBackup(game, BackupReason.Manual);

        Directory.Delete(nested, recursive: true);

        var result = _restoreService.Restore(game, entry, createSafetyBackup: false);

        result.Success.Should().BeTrue();
        File.Exists(Path.Combine(nested, "config.dat")).Should().BeTrue();
        File.ReadAllText(Path.Combine(nested, "config.dat")).Should().Be("nested-content");
    }

    [Fact]
    public void RestoreRollsBackWhenSecondFileIsLocked()
    {
        var game = NewGame();
        var a = Path.Combine(_savesFolder, "a");
        var b = Path.Combine(_savesFolder, "b");
        File.WriteAllText(a, "old");
        File.WriteAllText(b, "old");
        var archive = _backupService.CreateBackup(game, BackupReason.Manual);
        File.WriteAllText(a, "current");
        using var locked = File.Open(b, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        _restoreService.Restore(game, archive, false).Success.Should().BeFalse();
        File.ReadAllText(a).Should().Be("current");
        _restoreService.Restore(game, archive).SafetyBackupFailed.Should().BeTrue();
    }

    [Fact]
    public void OnlyExplicitFullRestoreRemovesExtraFiles()
    {
        var game = NewGame();
        File.WriteAllText(Path.Combine(_savesFolder, "a"), "old");
        var archive = _backupService.CreateBackup(game, BackupReason.Manual);
        var extra = Path.Combine(_savesFolder, "extra");
        File.WriteAllText(extra, "current");
        _restoreService.Restore(game, archive).Success.Should().BeTrue();
        File.Exists(extra).Should().BeTrue();
        _restoreService.Restore(game, archive, replaceFolder: true).Success.Should().BeTrue();
        File.Exists(extra).Should().BeFalse();
    }

    [Fact]
    public void SafetyCopyIncludesOverwrittenFilesOutsideCurrentFilter()
    {
        var game = NewGame();
        var path = Path.Combine(_savesFolder, "slot.dat");
        File.WriteAllText(path, "old");
        var entry = _backupService.CreateBackup(game, BackupReason.Manual);
        File.WriteAllText(path, "current");
        game.SelectionMode = SaveSelectionMode.Filter;
        game.FileFilter = "*.sav";
        var result = _restoreService.Restore(game, entry);
        result.Success.Should().BeTrue();
        using var safety = ZipFile.OpenRead(result.PreRestoreBackup!.ArchivePath);
        using var reader = new StreamReader(safety.GetEntry("slot.dat")!.Open());
        reader.ReadToEnd().Should().Be("current");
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
