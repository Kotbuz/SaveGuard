using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.Platform.Windows.Processes;

/// <summary>
/// Запускает игру и отслеживает её по имени процесса.
/// Устойчиво к случаям, когда запускаемый exe — обёртка/лончер, а реальный
/// игровой процесс появляется позже (например, после синхронизации Steam Cloud).
/// </summary>
public sealed class GameLauncher : IGameLauncher, IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    // Сколько ждать появления стабильного процесса игры после запуска
    // (покрывает синхронизацию Steam Cloud и передачу управления).
    private static readonly TimeSpan LaunchGrace = TimeSpan.FromMinutes(5);

    // Сколько процесс должен непрерывно существовать, чтобы считать игру «работающей».
    private static readonly TimeSpan StabilityWindow = TimeSpan.FromSeconds(15);

    // Сколько ждать после исчезновения стабильного процесса, прежде чем считать игру
    // завершённой (покрывает перезапуски и синхронизацию при выходе).
    private static readonly TimeSpan StopGrace = TimeSpan.FromSeconds(60);

    private readonly ILogger<GameLauncher> _logger;
    private readonly object _sync = new();

    private GameProfile? _game;
    private string? _processName;
    private Process? _launched;
    private Timer? _timer;

    private bool _stable;
    private DateTime _startUtc;
    private DateTime? _presentSince;
    private DateTime? _absentSince;

    public GameLauncher(ILogger<GameLauncher> logger)
    {
        _logger = logger;
    }

    public bool IsRunning
    {
        get
        {
            lock (_sync)
            {
                return _game is not null;
            }
        }
    }

    public GameProfile? RunningGame
    {
        get
        {
            lock (_sync)
            {
                return _game;
            }
        }
    }

    public event EventHandler<GameProfile>? GameStarted;
    public event EventHandler<GameProfile>? GameStopped;

    public void Start(GameProfile game)
    {
        lock (_sync)
        {
            if (_game is not null)
            {
                throw new InvalidOperationException(
                    $"Игра \"{_game.Name}\" уже запускается или запущена.");
            }

            if (string.IsNullOrWhiteSpace(game.ExecutablePath) || !File.Exists(game.ExecutablePath))
            {
                throw new InvalidOperationException(
                    $"Исполняемый файл игры не найден: {game.ExecutablePath}");
            }

            _game = game;
            _processName = Path.GetFileNameWithoutExtension(game.ExecutablePath);
            _stable = false;
            _presentSince = null;
            _absentSince = null;
            _startUtc = DateTime.UtcNow;

            var launchViaSteam = game.LaunchViaSteam &&
                                 !string.IsNullOrWhiteSpace(game.SteamAppId);

            try
            {
                if (launchViaSteam)
                {
                    // Запуск через Steam: корректно инициализирует Steamworks
                    // (иначе «SteamAPI_Init() failed»). Отслеживание — по имени
                    // процесса игры, как и при прямом запуске.
                    var startInfo = new ProcessStartInfo
                    {
                        FileName = $"steam://rungameid/{game.SteamAppId}",
                        UseShellExecute = true,
                    };

                    Process.Start(startInfo);
                    _launched = null;

                    _logger.LogInformation(
                        "Игра {Game} запускается через Steam (AppID {AppId}, процесс {Process})",
                        game.Name, game.SteamAppId, _processName);
                }
                else
                {
                    var startInfo = new ProcessStartInfo
                    {
                        FileName = game.ExecutablePath,
                        Arguments = game.LaunchArguments ?? string.Empty,
                        WorkingDirectory = string.IsNullOrWhiteSpace(game.GameFolder)
                            ? Path.GetDirectoryName(game.ExecutablePath) ?? string.Empty
                            : game.GameFolder,
                        UseShellExecute = true,
                    };

                    _launched = Process.Start(startInfo);

                    _logger.LogInformation(
                        "Игра {Game} запускается (процесс {Process})", game.Name, _processName);
                }
            }
            catch (Exception ex)
            {
                _game = null;
                _processName = null;
                throw new InvalidOperationException(
                    $"Не удалось запустить игру \"{game.Name}\": {ex.Message}", ex);
            }

            _timer = new Timer(OnPoll, null, TimeSpan.Zero, PollInterval);
        }

        GameStarted?.Invoke(this, game);
    }

    public void Stop(GameProfile game)
    {
        var processName = Path.GetFileNameWithoutExtension(game.ExecutablePath);

        try
        {
            var processes = Process.GetProcessesByName(processName);
            foreach (var process in processes)
            {
                try
                {
                    if (!string.Equals(process.MainModule?.FileName, game.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                        continue;
                    _logger.LogInformation("Завершение процесса {Process} (PID {Pid})", processName, process.Id);
                    process.CloseMainWindow();

                    if (!process.WaitForExit(5000))
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Не удалось завершить процесс {Process}", processName);
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ошибка при завершении игры {Game}", game.Name);
        }

        EndSession();
    }

    private void OnPoll(object? state)
    {
        GameProfile? game;
        string? processName;
        Process? launched;

        lock (_sync)
        {
            if (_game is null)
            {
                return;
            }

            game = _game;
            processName = _processName!;
            launched = _launched;
        }

        bool gameRunning;
        try
        {
            var processes = Process.GetProcessesByName(processName);
            gameRunning = processes.Length > 0;
            foreach (var process in processes) process.Dispose();
        }
        catch (Exception)
        {
            return;
        }

        bool launcherAlive;
        try
        {
            launcherAlive = launched is { HasExited: false };
        }
        catch (Exception)
        {
            launcherAlive = false;
        }

        var now = DateTime.UtcNow;

        if (gameRunning)
        {
            lock (_sync)
            {
                _presentSince ??= now;
                _absentSince = null;

                if (!_stable && now - _presentSince.Value >= StabilityWindow)
                {
                    _stable = true;
                    _logger.LogInformation("Игра {Game} стабильно работает", game.Name);
                }
            }

            return;
        }

        // Процесс игры не найден.
        lock (_sync)
        {
            _presentSince = null;
        }

        if (_stable)
        {
            // Игра работала стабильно и пропала — ждём StopGrace.
            DateTime since;
            lock (_sync)
            {
                _absentSince ??= now;
                since = _absentSince.Value;
            }

            if (now - since > StopGrace)
            {
                EndSession();
            }

            return;
        }

        // Ещё фаза запуска: процесс либо ещё не появился, либо кратко мелькнул
        // и передал управление (например, Steam). Ждём до LaunchGrace.
        if (launcherAlive)
        {
            lock (_sync)
            {
                _absentSince = null;
            }

            return;
        }

        if (now - _startUtc > LaunchGrace)
        {
            _logger.LogWarning(
                "Игра {Game} не появилась за {Grace} — запуск отменён", game.Name, LaunchGrace);
            EndSession();
        }
    }

    private void EndSession()
    {
        GameProfile? game;

        lock (_sync)
        {
            if (_game is null)
            {
                return;
            }

            game = _game;
            _timer?.Dispose();
            _timer = null;
            _game = null;
            _processName = null;
            _stable = false;
            _presentSince = null;
            _absentSince = null;

            _launched?.Dispose();
            _launched = null;
        }

        _logger.LogInformation("Игра {Game} завершена", game.Name);
        GameStopped?.Invoke(this, game);
    }

    public void Dispose() => EndSession();
}
