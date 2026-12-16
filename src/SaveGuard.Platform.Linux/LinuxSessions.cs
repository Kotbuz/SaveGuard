using System.Diagnostics;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.Platform.Linux;

/// <summary>One active game per desktop session, including launches outside SaveGuard.</summary>
public sealed class LinuxSessions : IProcessWatcher, IGameLauncher, IDisposable
{
    private readonly object _gate = new();
    private readonly Timer _timer;
    private GameProfile[] _watch = [];
    private GameProfile? _pending, _active;
    private Process? _child;
    private bool _manual, _disposed, _polling;
    private long _launchTime;
    private int _misses;
    public bool IsEnabled { get; private set; }
    public bool IsRunning => RunningGame != null;
    public GameProfile? RunningGame { get { lock (_gate) return _pending ?? (_manual ? _active : null); } }

    public event EventHandler<GameProfile>? GameStarted;
    public event EventHandler<GameProfile>? GameStopped;
    public event EventHandler<GameProfile>? GameProcessDetected;
    public event EventHandler<GameProfile>? GameProcessExited;
    public event Action<string>? LaunchTimedOut;

    public LinuxSessions() => _timer = new Timer(Poll);

    public void Configure(IEnumerable<GameProfile> games, bool enabled)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            IsEnabled = enabled;
            _watch = enabled ? games.Where(g => !string.IsNullOrWhiteSpace(g.ExecutablePath) ||
                (g.LaunchViaSteam && Path.IsPathFullyQualified(g.GameFolder))).ToArray() : [];
            if (!_manual && _active != null && !_watch.Any(game => game.Id == _active.Id)) _active = null;
            Schedule();
        }
    }

    private void Schedule()
    {
        if (_watch.Length > 0 || _pending != null || _active != null) _timer.Change(0, 2000);
        else _timer.Change(Timeout.Infinite, Timeout.Infinite);
    }

    public void Start(GameProfile game)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_active != null || _pending != null) throw new InvalidOperationException("A game is already running.");
            ProcessStartInfo info;
            if (game.LaunchViaSteam)
            {
                if (!LinuxLibrary.ValidId(game.SteamAppId) || !Directory.Exists(game.GameFolder))
                    throw new InvalidOperationException("Steam AppID / " + game.GameFolder);
                info = new ProcessStartInfo("xdg-open") { ArgumentList = { $"steam://rungameid/{game.SteamAppId}" } };
            }
            else
            {
                var exe = game.ExecutablePath;
                if (!Path.IsPathFullyQualified(exe) || !File.Exists(exe)) throw new FileNotFoundException(exe);
                info = new ProcessStartInfo(exe)
                {
                    WorkingDirectory = Path.GetDirectoryName(exe)!,
                    Arguments = game.LaunchArguments ?? ""
                };
            }
            info.UseShellExecute = false;
            var child = Process.Start(info) ?? throw new InvalidOperationException(info.FileName);
            _manual = true;
            _misses = 0;
            if (game.LaunchViaSteam)
            {
                // xdg-open exits immediately. Wait for the game, not the Steam client.
                child.Dispose();
                _pending = game;
                _launchTime = Stopwatch.GetTimestamp();
            }
            else
            {
                _child = child;
                _active = game;
            }
            Schedule();
        }
        if (!game.LaunchViaSteam) GameStarted?.Invoke(this, game);
    }

    private void Poll(object? unused)
    {
        lock (_gate)
        {
            if (_disposed || _polling) return;
            _polling = true;
        }
        try
        {
            var processes = Snapshot();
            Action? signal = null;
            lock (_gate)
            {
                if (_disposed) return;
                if (_active is { } current)
                {
                    if (_child is { HasExited: false } || Matches(current, processes)) _misses = 0;
                    else if (++_misses >= 2)
                    {
                        var stopped = _manual ? GameStopped : GameProcessExited;
                        _child?.Dispose();
                        _child = null;
                        _active = null;
                        _manual = false;
                        Schedule();
                        signal = () => stopped?.Invoke(this, current);
                    }
                }
                else if (_pending != null && Stopwatch.GetElapsedTime(_launchTime).TotalSeconds > 120)
                {
                    var name = _pending.Name;
                    _pending = null;
                    _manual = false;
                    Schedule();
                    signal = () => LaunchTimedOut?.Invoke(name);
                }
                else
                {
                    var game = _pending is { } pending
                        ? Matches(pending, processes) ? pending : null
                        : _watch.FirstOrDefault(g => Matches(g, processes));
                    if (game != null)
                    {
                        _manual = _pending != null;
                        _pending = null;
                        _active = game;
                        _misses = 0;
                        var started = _manual ? GameStarted : GameProcessDetected;
                        signal = () => started?.Invoke(this, game);
                    }
                }
            }
            signal?.Invoke();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A failed /proc read does not mean the game exited.
        }
        finally { lock (_gate) _polling = false; }
    }

    private static bool Matches(GameProfile game, HashSet<string> processes)
    {
        if (!string.IsNullOrWhiteSpace(game.ExecutablePath) && processes.Contains(game.ExecutablePath)) return true;
        if (!game.LaunchViaSteam || !Path.IsPathFullyQualified(game.GameFolder)) return false;
        var prefix = Path.TrimEndingDirectorySeparator(game.GameFolder) + "/";
        return prefix != "/" && processes.Any(path => path.StartsWith(prefix, StringComparison.Ordinal));
    }

    private static HashSet<string> Snapshot()
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var proc in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(proc), out var pid) || pid == Environment.ProcessId) continue;
            try
            {
                var exe = new FileInfo(proc + "/exe").LinkTarget;
                if (exe == null) continue;
                paths.Add(exe);
                // Wine may expose the Windows executable only in its argument list.
                var name = Path.GetFileName(exe);
                if (!name.StartsWith("wine", StringComparison.OrdinalIgnoreCase) &&
                    name is not ("bash" or "sh" or "dash" or "python3")) continue;
                foreach (var arg in File.ReadAllText(proc + "/cmdline").Split('\0', StringSplitOptions.RemoveEmptyEntries))
                {
                    var path = arg.StartsWith(@"Z:\", StringComparison.OrdinalIgnoreCase)
                        ? arg[2..].Replace('\\', '/') : arg;
                    if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !path.StartsWith('/'))
                    {
                        var cwd = new DirectoryInfo(proc + "/cwd").LinkTarget;
                        if (cwd != null) path = Path.Combine(cwd, Path.GetFileName(path.Replace('\\', '/')));
                    }
                    if (path.StartsWith('/') && (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                        path.EndsWith(".sh", StringComparison.Ordinal) || path.EndsWith(".py", StringComparison.Ordinal)))
                        paths.Add(path);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return paths;
    }

    // Stopping a Proton game must not terminate shared Wine or Steam processes.
    public void Stop(GameProfile game) => throw new PlatformNotSupportedException();

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _timer.Dispose();
            _child?.Dispose();
        }
    }
}
