using System.Drawing;
using System.Windows;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace SaveGuard.App.Services;

/// <summary>
/// Реализация иконки в трее на основе WinForms NotifyIcon.
/// </summary>
public sealed class TrayService : ITrayService
{
    private NotifyIcon? _notifyIcon;

    public event EventHandler? OpenRequested;
    public event EventHandler? QuickBackupRequested;
    public event EventHandler? ExitRequested;

    public void Show()
    {
        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = true;
            return;
        }

        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть SaveGuard", null, (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Быстрый бэкап", null, (_, _) => QuickBackupRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        _notifyIcon = new NotifyIcon
        {
            Text = "SaveGuard — защита сохранений игр",
            Icon = LoadIcon(),
            ContextMenuStrip = menu,
            Visible = true,
        };

        _notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    public void Hide()
    {
        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
        }
    }

    public void ShowNotification(string title, string message)
    {
        _notifyIcon?.ShowBalloonTip(3000, title, message, ToolTipIcon.Info);
    }

    private static Icon LoadIcon()
    {
        try
        {
            // Берём иконку из ресурсов приложения (та же, что у окна).
            var uri = new Uri("pack://application:,,,/saveguard.ico");
            var stream = Application.GetResourceStream(uri)?.Stream;
            if (stream is not null)
            {
                return new Icon(stream);
            }
        }
        catch (Exception)
        {
            // Игнорируем — используем системную иконку.
        }

        return SystemIcons.Application;
    }

    public void Dispose()
    {
        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }
    }
}
