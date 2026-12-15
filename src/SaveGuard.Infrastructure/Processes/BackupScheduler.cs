using Microsoft.Extensions.Logging;
using SaveGuard.Core;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Archiving;

namespace SaveGuard.Infrastructure.Processes;

/// <summary>
/// Периодически создаёт бэкапы, пока игра запущена, но только если сохранения изменились.
/// Если бэкап отклонён проверкой корректности (файл ещё записывается), делает
/// несколько быстрых повторных попыток.
/// </summary>
public sealed class BackupScheduler : IBackupScheduler, IDisposable
{
    // Сколько раз повторять попытку, если бэкап отклонён.
    private const int MaxRetryAttempts = 3;

    // Границы задержки перед повторной попыткой.
    private const double MinRetrySeconds = 5;
    private const double MaxRetrySeconds = 15;

    // Оценка скорости записи сохранения: ~10 МБ в секунду. По ней вычисляем,
    // сколько подождать, прежде чем файл «успокоится».
    private const double RetryMegabytesPerSecond = 10;

    private readonly IBackupService _backupService;
    private readonly ILogger<BackupScheduler> _logger;
    private readonly object _sync = new();

    private Timer? _timer;
    private GameProfile? _game;
    private string? _lastSignature;
    private CancellationTokenSource? _retryCts;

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
    public event EventHandler<string>? BackupRejected;

    public void Start(GameProfile game)
    {
        Stop();

        var interval = game.BackupInterval <= TimeSpan.Zero
            ? TimeSpan.FromMinutes(10)
            : game.BackupInterval;

        lock (_sync)
        {
            _game = game;
            _retryCts = new CancellationTokenSource();

            // Сразу запоминаем текущую сигнатуру, чтобы не делать бэкап при старте,
            // если игра ещё ничего не сохранила.
            _lastSignature = null;
            var session = _retryCts;
            _ = Task.Run(() =>
            {
                try
                {
                    var initial = SaveFileCollector.ComputeSignature(game);
                    lock (_sync)
                    {
                        if (_retryCts == session) _lastSignature ??= initial;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Initial scan failed");
                }
            });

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
        CancellationTokenSource? retryCts;

        lock (_sync)
        {
            timer = _timer;
            game = _game;
            retryCts = _retryCts;
            _timer = null;
            _game = null;
            _lastSignature = null;
            _retryCts = null;
        }

        // Отменяем возможные отложенные повторные попытки.
        retryCts?.Cancel();
        retryCts?.Dispose();

        if (timer is not null)
        {
            timer.Dispose();
            _logger.LogInformation("Планировщик остановлен для {Game}", game?.Name);
        }
    }

    private int _busy;

    private void OnTick(object? state)
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0) return;
        try { Tick(); }
        finally { Volatile.Write(ref _busy, 0); }
    }

    private void Tick()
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
            var entry = _backupService.CreateIfChanged(game, lastSignature, out var signature);

            lock (_sync)
            {
                if (_game == game) _lastSignature = signature;
            }

            if (entry != null) BackupCreated?.Invoke(this, entry);
            else BackupSkipped?.Invoke(this, game);
        }
        catch (Exception ex) when (ex is BackupValidationException or IOException or UnauthorizedAccessException)
        {
            // Бэкап отклонён проверкой корректности — сообщаем и планируем повторы.
            _logger.LogWarning(ex, "Автобэкап отклонён для {Game}", game.Name);
            BackupRejected?.Invoke(this, ex.Message);
            ScheduleRetry(game);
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

    /// <summary>
    /// Планирует до <see cref="MaxRetryAttempts"/> повторных попыток бэкапа с
    /// задержкой, вычисленной по размеру сохранения. Запускается, когда бэкап был
    /// отклонён (вероятно, файл ещё записывался).
    /// </summary>
    private void ScheduleRetry(GameProfile game)
    {
        CancellationToken token;
        lock (_sync)
        {
            if (_retryCts is null)
            {
                return;
            }

            token = _retryCts.Token;
        }

        var delay = ComputeRetryDelay(game);
        _logger.LogInformation(
            "Повтор бэкапа для {Game} через {Delay:0.#} с", game.Name, delay.TotalSeconds);

        _ = Task.Run(async () =>
        {
            for (var attempt = 1; attempt <= MaxRetryAttempts; attempt++)
            {
                try
                {
                    await Task.Delay(delay, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                // Игра могла смениться или планировщик остановиться.
                lock (_sync)
                {
                    if (_game is null || _game.Id != game.Id)
                    {
                        return;
                    }
                }

                try
                {
                    var entry = _backupService.CreateIfChanged(game, null, out var signature);
                    lock (_sync)
                    {
                        if (_game == game) _lastSignature = signature;
                    }

                    _logger.LogInformation(
                        "Повторная попытка {Attempt} успешна для {Game}", attempt, game.Name);
                    if (entry != null) BackupCreated?.Invoke(this, entry);
                    return;
                }
                catch (Exception ex) when (ex is BackupValidationException or IOException or UnauthorizedAccessException)
                {
                    _logger.LogWarning(
                        "Повторная попытка {Attempt} отклонена для {Game}: {Message}",
                        attempt, game.Name, ex.Message);
                }
                catch (InvalidOperationException ex)
                {
                    // Нет файлов — дальше пробовать бессмысленно.
                    _logger.LogDebug(ex, "Повторный бэкап пропущен для {Game}", game.Name);
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Ошибка повторного бэкапа для {Game}", game.Name);
                    return;
                }
            }

            _logger.LogWarning("Повторные попытки бэкапа исчерпаны для {Game}", game.Name);
            BackupRejected?.Invoke(
                this,
                "Не удалось создать бэкап после нескольких попыток — сохранение, " +
                "вероятно, всё ещё записывается.");
        }, token);
    }

    /// <summary>
    /// Вычисляет задержку перед повторной попыткой по суммарному размеру
    /// сохранений: чем больше файл, тем дольше он пишется. Ограничена
    /// диапазоном [<see cref="MinRetrySeconds"/>, <see cref="MaxRetrySeconds"/>].
    /// </summary>
    internal static TimeSpan ComputeRetryDelay(GameProfile game)
    {
        long totalBytes = 0;
        try
        {
            totalBytes = SaveFileCollector.DescribeFiles(game).Sum(f => f.SizeBytes);
        }
        catch (Exception)
        {
            // Не удалось оценить размер — используем минимальную задержку.
        }

        var megabytes = totalBytes / (1024.0 * 1024.0);
        var seconds = megabytes / RetryMegabytesPerSecond;
        seconds = Math.Clamp(seconds, MinRetrySeconds, MaxRetrySeconds);
        return TimeSpan.FromSeconds(seconds);
    }

    public void Dispose() => Stop();
}
