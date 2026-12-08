using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SaveGuard.App.Services;

/// <summary>
/// Регистрирует глобальную горячую клавишу для быстрого бэкапа.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 0x5A17;

    private readonly Window _window;
    private HwndSource? _source;
    private bool _registered;

    public HotkeyService(Window window)
    {
        _window = window;
    }

    /// <summary>Событие: нажата горячая клавиша быстрого бэкапа.</summary>
    public event EventHandler? QuickBackupPressed;

    /// <summary>
    /// Пытается зарегистрировать горячую клавишу (например, "Ctrl+Shift+F5").
    /// Возвращает false, если комбинация занята или не распознана.
    /// </summary>
    public bool Register(string? hotkey)
    {
        Unregister();

        if (string.IsNullOrWhiteSpace(hotkey) || !TryParse(hotkey, out var modifiers, out var key))
        {
            return false;
        }

        var handle = new WindowInteropHelper(_window).Handle;
        if (handle == IntPtr.Zero)
        {
            return false;
        }

        _source = HwndSource.FromHwnd(handle);
        _source?.AddHook(Hook);

        _registered = RegisterHotKey(handle, HotkeyId, modifiers, key);
        return _registered;
    }

    public void Unregister()
    {
        if (_registered)
        {
            var handle = new WindowInteropHelper(_window).Handle;
            if (handle != IntPtr.Zero)
            {
                UnregisterHotKey(handle, HotkeyId);
            }

            _registered = false;
        }

        _source?.RemoveHook(Hook);
        _source = null;
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            QuickBackupPressed?.Invoke(this, EventArgs.Empty);
            handled = true;
        }

        return IntPtr.Zero;
    }

    /// <summary>
    /// Формирует читаемую строку горячей клавиши из модификаторов и виртуального кода
    /// (например, "Ctrl+Shift+F5" или "Ctrl+MediaNextTrack").
    /// </summary>
    public static string Format(uint modifiers, uint key)
    {
        var parts = new List<string>();
        if ((modifiers & 0x0002) != 0) parts.Add("Ctrl");
        if ((modifiers & 0x0001) != 0) parts.Add("Alt");
        if ((modifiers & 0x0004) != 0) parts.Add("Shift");
        if ((modifiers & 0x0008) != 0) parts.Add("Win");

        parts.Add(FormatKey(key));
        return string.Join("+", parts);
    }

    private static string FormatKey(uint key)
    {
        var wpfKey = System.Windows.Input.KeyInterop.KeyFromVirtualKey((int)key);
        var name = wpfKey.ToString();

        // Имена вида "D0".."D9" и "NumPad0" — оставляем читаемыми.
        if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1]))
        {
            return name[1].ToString();
        }

        // Неизвестные клавиши без имени — показываем код.
        return string.IsNullOrEmpty(name) || name == "None"
            ? $"VK{key}"
            : name;
    }

    internal static bool TryParse(string hotkey, out uint modifiers, out uint key)
    {
        modifiers = 0;
        key = 0;

        var parts = hotkey.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        foreach (var part in parts)
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control":
                    modifiers |= 0x0002; // MOD_CONTROL
                    break;
                case "alt":
                    modifiers |= 0x0001; // MOD_ALT
                    break;
                case "shift":
                    modifiers |= 0x0004; // MOD_SHIFT
                    break;
                case "win":
                    modifiers |= 0x0008; // MOD_WIN
                    break;
                default:
                    if (!TryParseKey(part, out key))
                    {
                        return false;
                    }

                    break;
            }
        }

        return key != 0;
    }

    private static bool TryParseKey(string token, out uint key)
    {
        key = 0;
        token = token.Trim();

        // Виртуальный код: VK<десятичное число> — для клавиш без удобного имени
        // (мультимедиа, дополнительные клавиши панелей и т.п.).
        if (token.StartsWith("VK", StringComparison.OrdinalIgnoreCase) &&
            token.Length > 2 &&
            uint.TryParse(token[2..], out var vk) && vk is > 0 and <= 0xFE)
        {
            key = vk;
            return true;
        }

        // Функциональные клавиши: F1..F24.
        if (token.StartsWith('F') && token.Length >= 2 &&
            int.TryParse(token[1..], out var fn) && fn is >= 1 and <= 24)
        {
            key = (uint)(0x70 + (fn - 1)); // VK_F1 = 0x70
            return true;
        }

        if (token.Length == 1)
        {
            var c = char.ToUpperInvariant(token[0]);
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                key = c;
                return true;
            }
        }

        // Имена клавиш WPF (например, MediaNextTrack, NumPad0, BrowserHome) —
        // нужны для клавиш с дополнительных панелей и мультимедиа.
        if (Enum.TryParse<System.Windows.Input.Key>(token, ignoreCase: true, out var wpfKey) &&
            wpfKey != System.Windows.Input.Key.None)
        {
            var keyCode = System.Windows.Input.KeyInterop.VirtualKeyFromKey(wpfKey);
            if (keyCode > 0)
            {
                key = (uint)keyCode;
                return true;
            }
        }

        return false;
    }

    public void Dispose() => Unregister();

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
