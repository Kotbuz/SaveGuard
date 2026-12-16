using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using SaveGuard.Core.Models;
using SaveGuard.Desktop;
using SaveGuard.Desktop.Services;
using SaveGuard.Desktop.Views;
using SaveGuard.Infrastructure.Config;
using SaveGuard.Platform.Linux;

[assembly: SupportedOSPlatform("linux")]

internal static class Program
{
    static void Check(bool success, string step)
    {
        if (!success) throw new InvalidOperationException(step);
        Console.WriteLine("OK " + step);
    }

    static T Find<T>(Control parent, string name) where T : Control =>
        parent.FindControl<T>(name) ?? throw new InvalidOperationException(name);

    static void Click(Control owner, string button) =>
        Find<Button>(owner, button).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    static async Task Wait(Func<bool> ready, string step)
    {
        for (var i = 0; i < 160 && !ready(); i++) await Task.Delay(100);
        Check(ready(), step);
    }

    public static int Main()
    {
        if (!OperatingSystem.IsLinux()) return 0;
        var temp = Directory.CreateTempSubdirectory("saveguard-smoke-").FullName;
        try
        {
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", temp);
            Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", Path.Combine(temp, "config"));
            AppBuilder.Configure<App>().UsePlatformDetect().SetupWithoutStarting();
            var data = new AppPaths();
            Check(data.RootFolder == Path.Combine(temp, "SaveGuard"), "XDG data");
            var steam = Directory.CreateDirectory(Path.Combine(temp, "Steam/steamapps")).FullName;
            var library = Path.Combine(temp, "Extra Library");
            var folder = Directory.CreateDirectory(Path.Combine(library, "steamapps/common/Test Game")).FullName;
            File.WriteAllText(Path.Combine(steam, "libraryfolders.vdf"),
                $"\"libraryfolders\" {{ \"1\" {{ \"path\" \"{library}\" }} }}");
            File.WriteAllText(Path.Combine(library, "steamapps/appmanifest_987654321.acf"),
                "\"AppState\" { \"appid\" \"987654321\" \"name\" \"Test Game\" \"installdir\" \"Test Game\" }");
            var saves = Directory.CreateDirectory(Path.Combine(library,
                "steamapps/compatdata/987654321/pfx/drive_c/users/steamuser/AppData/Local/Test Game")).FullName;
            var documents = Directory.CreateDirectory(Path.Combine(temp, "My Documents")).FullName;
            var linkedSaves = Directory.CreateDirectory(Path.Combine(documents, "My Games/Test Game")).FullName;
            Directory.CreateSymbolicLink(Path.GetFullPath(Path.Combine(saves, "../../../Documents")), documents);
            var scanner = new LinuxLibrary();
            Check(scanner.ScanInstalledGames().Any(g => g.InstallFolder == folder), "secondary Steam library");
            Check(scanner.FindCandidates("Test Game", folder, "987654321").Contains(saves), "Proton prefix");
            Check(scanner.FindCandidates("Test Game", folder, "987654321").Contains(linkedSaves), "linked Documents");
            var exe = Path.Combine(folder, "TestGame");
            File.Copy("/bin/sleep", exe);
            File.SetUnixFileMode(exe, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            Check(scanner.FindCandidates(folder).Contains(exe), "native executable");

            var game = new GameProfile
            {
                Name = "Test Game", GameFolder = folder, ExecutablePath = exe, SaveFolder = saves,
                BackupInterval = TimeSpan.FromSeconds(1), SelectionMode = SaveSelectionMode.WholeFolder,
                Enabled = true, ValidateBackupSize = false, LaunchArguments = "4"
            };
            var first = Path.Combine(saves, "Slot.sav");
            var second = Path.Combine(saves, "slot.sav");
            File.WriteAllText(first, "one");
            File.WriteAllText(second, "two");
            new JsonConfigStore(data).Save(new AppSettings { Games = [game], WatchModeEnabled = true, Language = "ru" });
            var main = new MainWindow(data);
            main.Show();
            var exitCode = 1;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(70));
            Dispatcher.UIThread.Post(async () =>
            {
                try
                {
                    var history = Find<ListBox>(main, "History");
                    var workspace = Find<Grid>(main, "Workspace");
                    var running = Find<Border>(main, "Running");
                    await Wait(() => workspace.IsEnabled && main.IsVisible, "main window");
                    Click(main, "Manual");
                    await Wait(() => history.ItemCount == 1 && workspace.IsEnabled, "manual ZIP");
                    var archive = ((BackupRow)history.SelectedItem!).Entry;
                    using (var zip = ZipFile.OpenRead(archive.ArchivePath))
                        Check(zip.GetEntry("Slot.sav") != null && zip.GetEntry("slot.sav") != null, "case-sensitive ZIP");
                    File.WriteAllText(first, "new one");
                    File.WriteAllText(second, "new two");
                    Click(main, "Quick");
                    await Wait(() => history.ItemCount == 2 && workspace.IsEnabled, "quick ZIP");
                    history.SelectedItem = history.Items.OfType<BackupRow>().Single(r => !r.Entry.IsQuick);
                    Click(main, "Restore");
                    await Wait(() => main.OwnedWindows.OfType<PromptWindow>().Any(), "restore confirmation");
                    Click(main.OwnedWindows.OfType<PromptWindow>().Single(), "Accept");
                    await Wait(() => workspace.IsEnabled && history.ItemCount == 3 &&
                        File.ReadAllText(first) == "one" && File.ReadAllText(second) == "two", "restore with safety ZIP");

                    using var child = Process.Start(exe, "7")!;
                    await Wait(() => running.IsVisible, "external game detected");
                    await Task.Delay(500);
                    File.WriteAllText(second, "automatic");
                    await Wait(() => history.Items.OfType<BackupRow>().Any(r => r.Entry.Reason == BackupReason.Auto),
                        "scheduled backup");
                    Check(!child.HasExited, "backup before process exit");
                    File.WriteAllText(first, "last save");
                    await Wait(() => !running.IsVisible, "game exit");
                    await Wait(() => history.Items.OfType<BackupRow>().Count(r => r.Entry.Reason == BackupReason.Auto) >= 2,
                        "last change captured");
                    Click(main, "Add");
                    await Wait(() => main.OwnedWindows.OfType<GameEditorWindow>().Any(), "folder-only editor");
                    var editor = main.OwnedWindows.OfType<GameEditorWindow>().Single();
                    Find<TextBox>(editor, "GameName").Text = "Manual folder";
                    Find<TextBox>(editor, "Saves").Text = saves;
                    await Task.Delay(900);
                    Click(editor, "SaveButton");
                    await Wait(() => workspace.IsEnabled && new JsonConfigStore(data).Load().Games.Count == 2, "folder-only profile");
                    var settingsTab = Find<TabItem>(main, "SettingsTab");
                    Click(main, "Language");
                    await Wait(() => Equals(settingsTab.Header, "Transfer & settings"), "English UI");
                    Click(main, "Language");
                    await Wait(() => Equals(settingsTab.Header, "Перенос и настройки"), "Russian UI");
                    main.Close();
                    using var reopened = new ProfileStore(new AppPaths(), false);
                    Check(reopened.Settings.Games.Count == 2, "profile reopened");
                    using var launcher = new LinuxSessions();
                    int starts = 0, stops = 0;
                    launcher.GameStarted += (_, _) => Interlocked.Increment(ref starts);
                    launcher.GameStopped += (_, _) => Interlocked.Increment(ref stops);
                    launcher.Start(game);
                    await Wait(() => Volatile.Read(ref starts) == 1, "direct launch");
                    await Wait(() => Volatile.Read(ref stops) == 1, "direct exit");

                    // Stub the desktop protocol handler and Wine process. Never start the user's Steam.
                    var bin = Directory.CreateDirectory(Path.Combine(temp, "bin")).FullName;
                    var handler = Path.Combine(bin, "xdg-open");
                    var wine = Path.Combine(bin, "wine64-preloader");
                    File.Copy("/bin/sleep", wine);
                    File.WriteAllText(handler, "#!/bin/bash\n[[ $1 == steam://rungameid/987654321 ]] || exit 1\nexec -a \"$SG_TEST_GAME\" \"$SG_TEST_WINE\" 5\n");
                    File.SetUnixFileMode(handler, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                    File.SetUnixFileMode(wine, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                    Environment.SetEnvironmentVariable("SG_TEST_GAME", "Z:" + folder.Replace('/', '\\') + @"\Game.exe");
                    Environment.SetEnvironmentVariable("SG_TEST_WINE", wine);
                    Environment.SetEnvironmentVariable("PATH", bin);
                    game.SteamAppId = "987654321";
                    game.LaunchViaSteam = true;
                    game.ExecutablePath = "";
                    launcher.Start(game);
                    await Wait(() => Volatile.Read(ref starts) == 2, "simulated Proton launch");
                    await Wait(() => Volatile.Read(ref stops) == 2, "simulated Proton exit");
                    exitCode = 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex);
                    Console.Error.WriteLine(Find<TextBlock>(main, "Status").Text);
                }
                finally { timeout.Cancel(); }
            });
            Dispatcher.UIThread.MainLoop(timeout.Token);
            return exitCode;
        }
        finally { Directory.Delete(temp, recursive: true); }
    }
}
