using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Processes;
using Xunit;

namespace SaveGuard.Tests.Processes;

public sealed class BackupSchedulerTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _savesFolder;
    private readonly FakeBackupService _backupService;
    private readonly BackupScheduler _scheduler;

    public BackupSchedulerTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "SaveGuardSchedulerTests", Guid.NewGuid().ToString("N"));
        _savesFolder = Path.Combine(_tempRoot, "saves");
        Directory.CreateDirectory(_savesFolder);

        _backupService = new FakeBackupService();
        _scheduler = new BackupScheduler(_backupService, NullLogger<BackupScheduler>.Instance);
    }

    [Fact]
    public void Start_SetsActiveAndCurrentGame()
    {
        var game = NewGame();

        _scheduler.Start(game);

        _scheduler.IsActive.Should().BeTrue();
        _scheduler.CurrentGame.Should().Be(game);
    }

    [Fact]
    public void Stop_ClearsState()
    {
        var game = NewGame();
        _scheduler.Start(game);

        _scheduler.Stop();

        _scheduler.IsActive.Should().BeFalse();
        _scheduler.CurrentGame.Should().BeNull();
    }

    [Fact]
    public async Task Tick_WhenFilesUnchanged_SkipsBackup()
    {
        var game = NewGame();
        game.BackupInterval = TimeSpan.FromMilliseconds(200);
        File.WriteAllText(Path.Combine(_savesFolder, "slot.sav"), "data");

        _scheduler.Start(game);

        // Ждём несколько тиков без изменений файлов.
        await Task.Delay(700);
        _scheduler.Stop();

        _backupService.CreatedCount.Should().Be(0);
    }

    [Fact]
    public async Task Tick_WhenFilesChanged_CreatesBackup()
    {
        var game = NewGame();
        game.BackupInterval = TimeSpan.FromMilliseconds(200);
        File.WriteAllText(Path.Combine(_savesFolder, "slot.sav"), "v1");

        _scheduler.Start(game);

        // Меняем файл — планировщик должен создать бэкап на следующем тике.
        await Task.Delay(300);
        File.WriteAllText(Path.Combine(_savesFolder, "slot.sav"), "v2-much-longer");
        await Task.Delay(500);
        _scheduler.Stop();

        _backupService.CreatedCount.Should().BeGreaterThanOrEqualTo(1);
    }

    private GameProfile NewGame() => new()
    {
        Name = "Test Game",
        SaveFolder = _savesFolder,
        SelectionMode = SaveSelectionMode.WholeFolder,
        BackupInterval = TimeSpan.FromMilliseconds(200),
    };

    public void Dispose()
    {
        _scheduler.Dispose();
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    /// <summary>Фейковый движок бэкапов: считает вызовы, не пишет на диск.</summary>
    private sealed class FakeBackupService : IBackupService
    {
        public int CreatedCount { get; private set; }

        public BackupEntry CreateBackup(GameProfile game, BackupReason reason)
        {
            CreatedCount++;
            return new BackupEntry
            {
                GameProfileId = game.Id,
                Reason = reason,
                ArchivePath = $"auto_{CreatedCount}.zip",
            };
        }

        public BackupEntry CreateQuickBackup(GameProfile game)
        {
            CreatedCount++;
            return new BackupEntry { GameProfileId = game.Id, Reason = BackupReason.Quick, IsQuick = true };
        }

        public void ApplyRetention(GameProfile game)
        {
        }

        public IReadOnlyList<SaveFileInfo> GetBackupFilePreview(GameProfile game) =>
            Array.Empty<SaveFileInfo>();
    }
}
