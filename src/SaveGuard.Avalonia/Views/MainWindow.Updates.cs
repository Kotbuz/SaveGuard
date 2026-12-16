using Avalonia.Threading;
using Velopack;
using static SaveGuard.Desktop.Strings;

namespace SaveGuard.Desktop.Views;

public partial class MainWindow
{
    private bool _checking;
    private static UpdateManager? CreateUpdater()
    {
        // Only Windows release packages use the public update feed.
#if LOCAL_UPDATE_TEST
        var feed = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "feed"));
        if (!Directory.Exists(feed)) return null;
        var manager = new UpdateManager(feed);
        return manager.IsInstalled ? manager : null;
#elif STABLE_WINDOWS_RELEASE
        var manager = new UpdateManager(new Velopack.Sources.GithubSource(
            "https://github.com/Kotbuz/SaveGuard", accessToken: null, prerelease: false));
        return manager.IsInstalled ? manager : null;
#else
        return null;
#endif
    }

    private async void CheckAtStartup()
    {
        _checking = true;
        try
        {
            var manager = CreateUpdater();
            if (manager == null) return;
            var update = await manager.CheckForUpdatesAsync();
            if (!_closed && update != null)
            {
                Status.Text = string.Format(Get("UpdateAvailableMessage"), update.TargetFullRelease.Version);
                Notify(Get("UpdateAvailableTitle"), Status.Text);
            }
        }
        catch (Exception ex) { ReportError(string.Format(Get("UpdateCheckError"), ex.Message)); }
        finally { _checking = false; }
    }

    private async void CheckUpdates() => await Run(async () =>
    {
        if (_checking) return;
        var manager = CreateUpdater();
        if (manager == null)
        {
            await PromptWindow.Info(this, "CheckUpdates", Get("UpdatePreview"));
            return;
        }
        Status.Text = Get("CheckingUpdates");
        var update = await manager.CheckForUpdatesAsync();
        Status.Text = Get("Ready");
        if (update == null)
        {
            await PromptWindow.Info(this, "NoUpdates", string.Format(Get("LatestVersion"), manager.CurrentVersion));
            return;
        }
        if (_session.Running != null) throw new InvalidOperationException(Get("AlreadyRunning"));
        if (!await PromptWindow.Ask(this, "CheckUpdates",
            string.Format(Get("UpdateConfirm"), update.TargetFullRelease.Version, manager.CurrentVersion), "InstallUpdate")) return;
        Status.Text = Get("UpdateDownloading");
        await manager.DownloadUpdatesAsync(update);
        _session.Verify();
        if (_session.Running != null) throw new InvalidOperationException(Get("AlreadyRunning"));
        manager.WaitExitThenApplyUpdates(update.TargetFullRelease, false, true, []);
        Dispatcher.UIThread.Post(ExitFromTray);
    });
}
