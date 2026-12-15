using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using SaveGuard.Core.Models;
using static SaveGuard.Desktop.Strings;

namespace SaveGuard.Desktop.Views;

public partial class AppSettingsPanel : UserControl
{
    private static readonly string[] CompressionModes = ["Optimal", "Fastest", "NoCompression"];
    private readonly AppSettings _draft = new() { BackupRootFolder = @"D:\SaveGuard\Backups", Language = "ru" };
    private bool _capturing;

    internal event Action? ExportRequested;
    internal event Action? ImportRequested;
    internal event Action<AppSettings>? Applied;

    private Window OwnerWindow => (Window)TopLevel.GetTopLevel(this)!;

    public AppSettingsPanel()
    {
        InitializeComponent();
        DataContext = _draft;
        ThemePicker.SelectedIndex = CompressionPicker.SelectedIndex = 0;
        LanguagePicker.SelectedIndex = 1;
        VersionText.Text = typeof(App).Assembly.GetName().Version?.ToString(3);
        Shortcut.AddHandler(KeyDownEvent, OnShortcutKey, RoutingStrategies.Tunnel);
        ShowShortcut();
    }

    internal void SetTheme(ThemeVariant theme)
    {
        ThemePicker.SelectedIndex = theme == ThemeVariant.Dark ? 2 : theme == ThemeVariant.Light ? 1 : 0;
    }

    internal void SetLocale(bool english)
    {
        LanguagePicker.SelectedIndex = english ? 2 : 1;
        ShowShortcut();
    }

    private void Export(object? sender, RoutedEventArgs e) => ExportRequested?.Invoke();
    private void Import(object? sender, RoutedEventArgs e) => ImportRequested?.Invoke();

    private async void Browse(object? sender, RoutedEventArgs e)
    {
        var path = await PromptWindow.Pick(OwnerWindow, "BrowseBackupsFolder",
            [@"D:\SaveGuard\Backups", @"C:\Users\Player\Documents\SaveGuard", @"E:\Games\Backups"]);
        if (path != null) Folder.SetCurrentValue(TextBox.TextProperty, path);
    }

    private async void TestNotification(object? sender, RoutedEventArgs e) =>
        await PromptWindow.Info(OwnerWindow, "TestNotificationTitle", Get("DemoNotification"));

    private async void CheckUpdates(object? sender, RoutedEventArgs e) =>
        await PromptWindow.Info(OwnerWindow, "CheckUpdates", Get("DemoUpdates"));

    private void Capture(object? sender, RoutedEventArgs e)
    {
        Shortcut.Focus();
        _capturing = true;
        Shortcut.Content = Get("PressKey");
    }

    private void OnShortcutKey(object? sender, KeyEventArgs e)
    {
        if (!_capturing) return;
        if (e.Key == Key.Tab) return;
        e.Handled = true;
        if (e.Key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or
            Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.None) return;
        if (e.Key != Key.Escape)
            _draft.QuickBackupHotkey = new KeyGesture(e.Key, e.KeyModifiers).ToString();
        ShowShortcut();
    }

    private void EndCapture(object? sender, RoutedEventArgs e) => ShowShortcut();

    private void Reset(object? sender, RoutedEventArgs e)
    {
        _draft.QuickBackupHotkey = null;
        ShowShortcut();
    }

    private void ShowShortcut()
    {
        _capturing = false;
        Shortcut.Content = _draft.QuickBackupHotkey ?? Get("AssignKey");
    }

    internal static bool IsEnglish(string language) => language == "en" ||
        (language == "System" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "ru");

    private async void Apply(object? sender, RoutedEventArgs e) => await SaveSettingsAsync();

    internal async Task SaveSettingsAsync()
    {
        if (string.IsNullOrWhiteSpace(Folder.Text))
        {
            await PromptWindow.Info(OwnerWindow, "GroupStorage", Get("FolderRequired"));
            Folder.Focus();
            return;
        }

        _draft.Theme = ThemePicker.SelectedIndex switch { 1 => "Light", 2 => "Dark", _ => "System" };
        _draft.Language = LanguagePicker.SelectedIndex switch { 1 => "ru", 2 => "en", _ => "System" };
        _draft.Compression = CompressionModes[CompressionPicker.SelectedIndex];
        Applied?.Invoke(_draft);
        ShowShortcut();
    }
}
