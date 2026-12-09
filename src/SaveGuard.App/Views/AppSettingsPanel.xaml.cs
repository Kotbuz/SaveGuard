using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SaveGuard.App.ViewModels;

namespace SaveGuard.App.Views;

/// <summary>
/// Панель настроек приложения.
/// </summary>
public partial class AppSettingsPanel : UserControl
{
    public AppSettingsPanel()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnCaptureHotkeyClick(object sender, RoutedEventArgs e)
    {
        Keyboard.Focus(this);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not AppSettingsViewModel vm || !vm.IsCapturingHotkey)
        {
            return;
        }

        // Escape отменяет ожидание, не назначая клавишу.
        if (e.Key == Key.Escape)
        {
            vm.CancelCapture();
            e.Handled = true;
            return;
        }

        // Клавишу, нажатую вместе с Alt, WPF отдаёт в SystemKey.
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        // Ждём именно «основную» клавишу, а не сам модификатор.
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            e.Handled = true;
            return;
        }

        var virtualKey = KeyInterop.VirtualKeyFromKey(key);
        if (virtualKey <= 0)
        {
            e.Handled = true;
            return;
        }

        vm.ApplyCapturedHotkey(ToHotkeyModifiers(Keyboard.Modifiers), (uint)virtualKey);
        e.Handled = true;
    }

    private static uint ToHotkeyModifiers(ModifierKeys modifiers)
    {
        uint result = 0;
        if (modifiers.HasFlag(ModifierKeys.Control)) result |= 0x0002; // MOD_CONTROL
        if (modifiers.HasFlag(ModifierKeys.Alt)) result |= 0x0001;     // MOD_ALT
        if (modifiers.HasFlag(ModifierKeys.Shift)) result |= 0x0004;   // MOD_SHIFT
        if (modifiers.HasFlag(ModifierKeys.Windows)) result |= 0x0008; // MOD_WIN
        return result;
    }
}
