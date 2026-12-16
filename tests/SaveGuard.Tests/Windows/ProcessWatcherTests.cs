using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Platform.Windows.Processes;

namespace SaveGuard.Tests.Windows;

public class ProcessWatcherTests
{
    [Fact]
    public async Task DetectsActiveProcessAmongManyProfilesAndStopsPollingOnDispose()
    {
        using var process = Process.GetCurrentProcess();
        using var watcher = new ProcessWatcher(NullLogger<ProcessWatcher>.Instance);
        var games = Enumerable.Range(0, 50)
            .Select(i => new GameProfile { ExecutablePath = $"SaveGuard-absent-{i}.exe" }).ToList();
        var active = new GameProfile { ExecutablePath = process.ProcessName.ToUpperInvariant() + ".exe" };
        games.Add(active);
        var detected = new TaskCompletionSource<GameProfile>(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.GameProcessDetected += (_, game) => detected.TrySetResult(game);
        watcher.Configure(games, true);
        Assert.Same(active, await detected.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        watcher.Dispose();
        Assert.False(watcher.IsEnabled);
        Assert.Throws<ObjectDisposedException>(() => watcher.Configure(games, true));
    }
}
