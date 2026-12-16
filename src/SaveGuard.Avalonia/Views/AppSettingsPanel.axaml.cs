using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using SaveGuard.Core.Models;
using SaveGuard.Desktop.Services;
using static SaveGuard.Desktop.Strings;

namespace SaveGuard.Desktop.Views;

public partial class AppSettingsPanel : UserControl
{
    private static readonly string[] CompressionModes = ["Optimal", "Fastest", "NoCompression"];
    private AppSettings _draft = new();
    private bool _capturing;

    internal event Action? ExportRequested;
    internal event Action? ImportRequested;
    internal event Func<AppSettings, Task>? Applied;

    private Window OwnerWindow => (Window)TopLevel.GetTopLevel(this)!;

    public AppSettingsPanel()
    {
        InitializeComponent();
        DataContext = _draft;
        ThemePicker.SelectedIndex = CompressionPicker.SelectedIndex = 0;
        LanguagePicker.SelectedIndex = 1;
        VersionText.Text = typeof(App).Assembly.GetName().Version?.ToString(3);
        Shortcut.AddHandler(KeyDownEvent, OnShortcutKey, RoutingStrategies.Tunnel);
#if !LOCAL_UPDATE_TEST && !STABLE_WINDOWS_RELEASE
        CheckOnStartup.IsEnabled = false;
#endif
        ShowShortcut();
    }

    internal void LoadSettings(AppSettings settings)
    {
        _draft = settings.WithGames(settings.Games);
        DataContext = _draft;
        ThemePicker.SelectedIndex = settings.Theme switch { "Light" => 1, "Dark" => 2, _ => 0 };
        LanguagePicker.SelectedIndex = settings.Language switch { "ru" => 1, "en" => 2, _ => 0 };
        CompressionPicker.SelectedIndex = Math.Max(0, Array.IndexOf(CompressionModes, settings.Compression));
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
        try
        {
            var path = await Pickers.Folder(OwnerWindow, "BrowseBackupsFolder");
            if (path != null) Folder.SetCurrentValue(TextBox.TextProperty, path);
        }
        catch (Exception ex) { await PromptWindow.Info(OwnerWindow, "Error", ex.Message); }
    }

    internal event Action? TestRequested;
    internal event Action? CheckRequested;
    private void TestNotification(object? sender, RoutedEventArgs e) => TestRequested?.Invoke();
    private void CheckUpdates(object? sender, RoutedEventArgs e) => CheckRequested?.Invoke();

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
        {
            // Keep the text readable by the shared 1.1.2 profile parser, including OEM keys.
            var parts = new List<string>();
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control)) parts.Add("Ctrl");
            if (e.KeyModifiers.HasFlag(KeyModifiers.Alt)) parts.Add("Alt");
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
            if (e.KeyModifiers.HasFlag(KeyModifiers.Meta)) parts.Add("Win");
            parts.Add(e.Key is >= Key.D0 and <= Key.D9 ? (e.Key - Key.D0).ToString() : e.Key.ToString());
            _draft.QuickBackupHotkey = string.Join("+", parts);
        }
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
        if (Applied != null) await Applied(_draft);
        ShowShortcut();
    }
}
