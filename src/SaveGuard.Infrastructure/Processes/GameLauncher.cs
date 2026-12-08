using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.Infrastructure.Processes;

/// <summary>
/// Запускает игру и отслеживает её процесс через System.Diagnostics.Process.
/// </summary>
public sealed class GameLauncher : IGameLauncher
{
    private readonly ILogger<GameLauncher> _logger;
    private readonly object _sync = new();

    private Process? _process;
    private GameProfile? _runningGame;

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
                return _process is { HasExited: false };
            }
        }
    }

    public GameProfile? RunningGame
    {
        get
        {
            lock (_sync)
            {
                return _runningGame;
            }
        }
    }

    public event EventHandler<GameProfile>? GameStarted;
    public event EventHandler<GameProfile>? GameStopped;

    public void Start(GameProfile game)
    {
        lock (_sync)
        {
            if (_process is { HasExited: false })
            {
                throw new InvalidOperationException(
                    $"Игра \"{_runningGame?.Name}\" уже запущена.");
            }

            if (string.IsNullOrWhiteSpace(game.ExecutablePath) || !File.Exists(game.ExecutablePath))
            {
                throw new InvalidOperationException(
                    $"Исполняемый файл игры не найден: {game.ExecutablePath}");
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = game.ExecutablePath,
                Arguments = game.LaunchArguments ?? string.Empty,
                WorkingDirectory = string.IsNullOrWhiteSpace(game.GameFolder)
                    ? Path.GetDirectoryName(game.ExecutablePath) ?? string.Empty
                    : game.GameFolder,
                UseShellExecute = true,
            };

            var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            process.Exited += OnProcessExited;

            if (!process.Start())
            {
                throw new InvalidOperationException($"Не удалось запустить игру \"{game.Name}\".");
            }

            _process = process;
            _runningGame = game;

            _logger.LogInformation(
                "Игра {Game} запущена (PID {Pid})", game.Name, process.Id);
        }

        GameStarted?.Invoke(this, game);
    }

    public void Stop()
    {
        Process? process;
        GameProfile? game;

        lock (_sync)
        {
            process = _process;
            game = _runningGame;
        }

        if (process is null || process.HasExited)
        {
            return;
        }

        try
        {
            _logger.LogInformation("Завершение игры {Game}", game?.Name);
            process.CloseMainWindow();

            // Даём игре время корректно закрыться.
            if (!process.WaitForExit(5000))
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось корректно завершить игру");
        }
    }

    private void OnProcessExited(object? sender, EventArgs e)
    {
        GameProfile? game;

        lock (_sync)
        {
            game = _runningGame;
            _process?.Dispose();
            _process = null;
            _runningGame = null;
        }

        if (game is not null)
        {
            _logger.LogInformation("Игра {Game} завершена", game.Name);
            GameStopped?.Invoke(this, game);
        }
    }
}
