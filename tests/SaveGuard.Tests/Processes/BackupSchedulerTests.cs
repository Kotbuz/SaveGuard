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

    [Fact]
    public void ComputeRetryDelay_SmallFile_ReturnsMinimum()
    {
        var game = NewGame();
        File.WriteAllText(Path.Combine(_savesFolder, "slot.sav"), "tiny");

        var delay = BackupScheduler.ComputeRetryDelay(game);

        delay.TotalSeconds.Should().Be(5);
    }

    [Fact]
    public void ComputeRetryDelay_HugeFile_ReturnsMaximum()
    {
        var game = NewGame();
        // Создаём «разреженный» файл большого размера без реальной записи данных.
        using (var fs = new FileStream(Path.Combine(_savesFolder, "slot.sav"), FileMode.Create))
        {
            fs.SetLength(500L * 1024 * 1024); // 500 МБ
        }

        var delay = BackupScheduler.ComputeRetryDelay(game);

        delay.TotalSeconds.Should().Be(15);
    }

    [Fact]
    public void ComputeRetryDelay_MediumFile_ScalesWithSize()
    {
        var game = NewGame();
        // 50 МБ → ~5 сек при 10 МБ/с, но зажимается минимумом 5 сек;
        // берём 100 МБ → ~10 сек.
        using (var fs = new FileStream(Path.Combine(_savesFolder, "slot.sav"), FileMode.Create))
        {
            fs.SetLength(100L * 1024 * 1024);
        }

        var delay = BackupScheduler.ComputeRetryDelay(game);

        delay.TotalSeconds.Should().BeApproximately(10, 0.5);
    }

    [Fact]
    public async Task Tick_WhenBackupRejected_RetriesAndSucceeds()
    {
        var game = NewGame();
        game.BackupInterval = TimeSpan.FromMilliseconds(200);
        File.WriteAllText(Path.Combine(_savesFolder, "slot.sav"), "v1");

        // Первая попытка отклоняется, повторная — успешна.
        _backupService.FailOnceWithValidation = true;

        var created = 0;
        var rejected = 0;
        _scheduler.BackupCreated += (_, _) => Interlocked.Increment(ref created);
        _scheduler.BackupRejected += (_, _) => Interlocked.Increment(ref rejected);

        _scheduler.Start(game);

        await Task.Delay(300);
        File.WriteAllText(Path.Combine(_savesFolder, "slot.sav"), "v2-changed");

        // Ждём повторную попытку (задержка минимум 5 секунд + запас).
        await Task.Delay(7000);
        _scheduler.Stop();

        rejected.Should().BeGreaterThanOrEqualTo(1);
        created.Should().BeGreaterThanOrEqualTo(1);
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
        public string Compression { private get; set; } = "Optimal";

        public BackupEntry? CreateIfChanged(GameProfile game, string? baseline, out string signature)
        {
            signature = SaveGuard.Infrastructure.Archiving.SaveFileCollector.ComputeSignature(game);
            return signature == baseline ? null : CreateBackup(game, BackupReason.Auto);
        }

        public BackupEntry? CreateSafetyBackup(GameProfile game, IReadOnlyList<string> replacementPaths)
            => throw new NotSupportedException();

        public int CreatedCount { get; private set; }

        /// <summary>Первый вызов бросает исключение проверки, последующие успешны.</summary>
        public bool FailOnceWithValidation { get; set; }

        private bool _failed;

        public BackupEntry CreateBackup(GameProfile game, BackupReason reason)
        {
            if (FailOnceWithValidation && !_failed)
            {
                _failed = true;
                throw new SaveGuard.Core.BackupValidationException("Тестовое отклонение бэкапа.");
            }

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

        public IReadOnlyList<SaveFileInfo> GetBackupFilePreview(GameProfile game, CancellationToken token = default) =>
            Array.Empty<SaveFileInfo>();
    }
}
