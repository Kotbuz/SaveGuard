using Microsoft.Extensions.Logging;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Archiving;

namespace SaveGuard.Infrastructure.Processes;

/// <summary>
/// Периодически создаёт бэкапы, пока игра запущена, но только если сохранения изменились.
/// </summary>
public sealed class BackupScheduler : IBackupScheduler, IDisposable
{
    private readonly IBackupService _backupService;
    private readonly ILogger<BackupScheduler> _logger;
    private readonly object _sync = new();

    private Timer? _timer;
    private GameProfile? _game;
    private string? _lastSignature;

    public BackupScheduler(IBackupService backupService, ILogger<BackupScheduler> logger)
    {
        _backupService = backupService;
        _logger = logger;
    }

    public bool IsActive
    {
        get
        {
            lock (_sync)
            {
                return _timer is not null;
            }
        }
    }

    public GameProfile? CurrentGame
    {
        get
        {
            lock (_sync)
            {
                return _game;
            }
        }
    }

    public event EventHandler<BackupEntry>? BackupCreated;
    public event EventHandler<GameProfile>? BackupSkipped;

    public void Start(GameProfile game)
    {
        Stop();

        var interval = game.BackupInterval <= TimeSpan.Zero
            ? TimeSpan.FromMinutes(10)
            : game.BackupInterval;

        lock (_sync)
        {
            _game = game;
            _lastSignature = null;

            // Сразу запоминаем текущую сигнатуру, чтобы не делать бэкап при старте,
            // если игра ещё ничего не сохранила.
            _lastSignature = SaveFileCollector.ComputeSignature(game);

            _timer = new Timer(OnTick, null, interval, interval);
            _logger.LogInformation(
                "Планировщик запущен для {Game}, период {Interval}",
                game.Name, interval);
        }
    }

    public void Stop()
    {
        Timer? timer;
        GameProfile? game;

        lock (_sync)
        {
            timer = _timer;
            game = _game;
            _timer = null;
            _game = null;
            _lastSignature = null;
        }

        if (timer is not null)
        {
            timer.Dispose();
            _logger.LogInformation("Планировщик остановлен для {Game}", game?.Name);
        }
    }

    private void OnTick(object? state)
    {
        GameProfile? game;
        string? lastSignature;

        lock (_sync)
        {
            game = _game;
            lastSignature = _lastSignature;
        }

        if (game is null)
        {
            return;
        }

        try
        {
            var signature = SaveFileCollector.ComputeSignature(game);

            if (signature == lastSignature)
            {
                _logger.LogDebug("Сохранения игры {Game} не изменились — бэкап пропущен", game.Name);
                BackupSkipped?.Invoke(this, game);
                return;
            }

            var entry = _backupService.CreateBackup(game, BackupReason.Auto);

            lock (_sync)
            {
                _lastSignature = signature;
            }

            BackupCreated?.Invoke(this, entry);
        }
        catch (InvalidOperationException ex)
        {
            // Нет файлов сохранений — просто пропускаем тик.
            _logger.LogDebug(ex, "Автобэкап пропущен для {Game}", game.Name);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка автобэкапа для {Game}", game.Name);
        }
    }

    public void Dispose() => Stop();
}
