using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.Platform.Windows.Processes;

/// <summary>
/// Отслеживает запуск процессов игр, запущенных вне SaveGuard, с помощью периодического
/// опроса списка процессов (лёгкий режим, без внедрения в процессы).
/// </summary>
public sealed class ProcessWatcher : IProcessWatcher, IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private readonly ILogger<ProcessWatcher> _logger;
    private readonly object _sync = new();

    private Timer? _timer;
    private bool _enabled;
    private bool _polling;
    private bool _disposed;
    private Dictionary<string, GameProfile> _watchedGames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GameProfile> _detected = new(StringComparer.OrdinalIgnoreCase);

    public ProcessWatcher(ILogger<ProcessWatcher> logger)
    {
        _logger = logger;
    }

    public bool IsEnabled
    {
        get
        {
            lock (_sync)
            {
                return _enabled;
            }
        }
    }

    public event EventHandler<GameProfile>? GameProcessDetected;
    public event EventHandler<GameProfile>? GameProcessExited;

    public void Configure(IEnumerable<GameProfile> games, bool enabled)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            // Ключ наблюдения — имя исполняемого файла без расширения.
            _watchedGames = games
                .Where(g => !string.IsNullOrWhiteSpace(g.ExecutablePath))
                .GroupBy(g => Path.GetFileNameWithoutExtension(g.ExecutablePath), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(grp => grp.Key, grp => grp.First(), StringComparer.OrdinalIgnoreCase);

            foreach (var (name, previous) in _detected.ToArray())
            {
                if (!_watchedGames.TryGetValue(name, out var game) || game.Id != previous.Id)
                    _detected.Remove(name);
            }
            _enabled = enabled;

            if (enabled && _watchedGames.Count != 0)
            {
                _timer ??= new Timer(OnPoll, null, TimeSpan.Zero, PollInterval);
                _logger.LogInformation("Режим наблюдения включён, игр под наблюдением: {Count}", _watchedGames.Count);
            }
            else
            {
                _timer?.Dispose();
                _timer = null;
                _detected.Clear();
                _logger.LogInformation("Режим наблюдения выключен");
            }
        }
    }

    private void OnPoll(object? state)
    {
        Dictionary<string, GameProfile> watched;
        lock (_sync)
        {
            if (!_enabled || _polling || _watchedGames.Count == 0) return;
            _polling = true;
            watched = _watchedGames;
        }

        try
        {
            HashSet<string> running;
            try
            {
                running = Snapshot();
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // A failed poll must not signal that every game exited.
                _logger.LogWarning(ex, "Не удалось получить список процессов");
                return;
            }

            foreach (var (name, game) in watched)
                HandleState(name, game, running.Contains(name));
        }
        finally
        {
            lock (_sync) _polling = false;
        }
    }

    private static HashSet<string> Snapshot()
    {
        var processes = Process.GetProcesses();
        try
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var process in processes)
                names.Add(process.ProcessName);
            return names;
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }

    private void HandleState(string processName, GameProfile game, bool isRunning)
    {
        bool started = false;
        bool stopped = false;

        lock (_sync)
        {
            if (!_enabled || !_watchedGames.TryGetValue(processName, out var current) || current != game) return;
            var alreadyDetected = _detected.ContainsKey(processName);

            if (isRunning && !alreadyDetected)
            {
                _detected[processName] = game;
                started = true;
            }
            else if (!isRunning && alreadyDetected)
            {
                _detected.Remove(processName);
                stopped = true;
            }
        }

        if (started)
        {
            _logger.LogInformation("Обнаружен запуск игры {Game}", game.Name);
            GameProcessDetected?.Invoke(this, game);
        }
        else if (stopped)
        {
            _logger.LogInformation("Игра {Game} завершена (наблюдение)", game.Name);
            GameProcessExited?.Invoke(this, game);
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _disposed = true;
            _enabled = false;
            _timer?.Dispose();
            _timer = null;
            _detected.Clear();
        }
    }
}
