using System.Runtime.InteropServices;
using SaveGuard.Core.Abstractions;

namespace SaveGuard.Platform.Windows;

/// <summary>Shell callbacks are delivered to the main HWND even when it is hidden.</summary>
public sealed class WindowsShell : IDesktopShell
{
    private const uint Callback = 0x8000 + 74, HotkeyMessage = 0x312;
    private const int HotkeyId = 0x5A17;
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private readonly nint _window;
    private readonly nint _icon;
    private bool _registered;
    public bool Visible { get; private set; }
    public event Action? Open;
    public event Action? Quick;
    public event Action? Exit;
    public event Action? TrayLost;
    public string OpenText { get; set; } = "SaveGuard";
    public string QuickText { get; set; } = "Quick backup";
    public string ExitText { get; set; } = "Exit";

    public WindowsShell(nint window)
    {
        _window = window;
        _icon = ExtractIcon(0, Environment.ProcessPath!, 0);
        if (_icon > 1) Add();
    }

    private NotifyData Data(uint flags) => new()
    {
        Size = (uint)Marshal.SizeOf<NotifyData>(), Window = _window, Id = 1, Flags = flags,
        Message = Callback, Icon = _icon, Tip = "SaveGuard", Title = "", Body = ""
    };

    private void Add()
    {
        var data = Data(1 | 2 | 4); // NIF_MESSAGE | NIF_ICON | NIF_TIP
        Visible = Shell_NotifyIcon(0, ref data);
    }

    public bool Notify(string title, string message)
    {
        var data = Data(0x10); // NIF_INFO
        data.Title = title[..Math.Min(title.Length, 63)];
        data.Body = message[..Math.Min(message.Length, 255)];
        data.InfoFlags = 1;
        return Visible && Shell_NotifyIcon(1, ref data);
    }

    public bool Register(uint modifiers, uint key)
    {
        if (_registered) UnregisterHotKey(_window, HotkeyId);
        _registered = key != 0 && RegisterHotKey(_window, HotkeyId, modifiers | 0x4000, key);
        return key == 0 || _registered;
    }

    public bool Handle(uint message, nint wParam, nint lParam)
    {
        if (message == _taskbarCreated && message != 0)
        {
            Add();
            if (!Visible) TrayLost?.Invoke();
            return false;
        }
        if (message == HotkeyMessage && wParam == HotkeyId && _registered)
        {
            Quick?.Invoke();
            return true;
        }
        if (message != Callback || wParam != 1) return false;
        switch ((int)lParam)
        {
            case 0x203: // WM_LBUTTONDBLCLK
            case 0x405: // NIN_BALLOONUSERCLICK
                Open?.Invoke();
                break;
            case 0x205: // WM_RBUTTONUP
                Menu();
                break;
        }
        return true;
    }

    private void Menu()
    {
        if (!GetCursorPos(out var point)) return;
        var menu = CreatePopupMenu();
        if (menu == 0) return;
        try
        {
            AppendMenu(menu, 0, 1, OpenText);
            AppendMenu(menu, 0, 2, QuickText);
            AppendMenu(menu, 0x800, 0, "");
            AppendMenu(menu, 0, 3, ExitText);
            SetForegroundWindow(_window);
            var choice = TrackPopupMenu(menu, 0x102, point.X, point.Y, 0, _window, 0);
            PostMessage(_window, 0, 0, 0);
            switch (choice)
            {
                case 1: Open?.Invoke(); break;
                case 2: Quick?.Invoke(); break;
                case 3: Exit?.Invoke(); break;
            }
        }
        finally { DestroyMenu(menu); }
    }

    public void Dispose()
    {
        Register(0, 0);
        var data = Data(0);
        if (Visible) Shell_NotifyIcon(2, ref data);
        Visible = false;
        if (_icon > 1) DestroyIcon(_icon);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, Message;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Body;
        public uint Timeout;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Title;
        public uint InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [DllImport("shell32", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(uint action, ref NotifyData data);
    [DllImport("shell32", CharSet = CharSet.Unicode)] private static extern nint ExtractIcon(nint instance, string file, uint index);
    [DllImport("user32")] private static extern bool DestroyIcon(nint icon);
    [DllImport("user32")] private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32")] private static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32")] private static extern nint CreatePopupMenu();
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern bool AppendMenu(nint menu, uint flags, nuint id, string label);
    [DllImport("user32")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32")] private static extern int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint window, nint rect);
    [DllImport("user32")] private static extern bool DestroyMenu(nint menu);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);
}
