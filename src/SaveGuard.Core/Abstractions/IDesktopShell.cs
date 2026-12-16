namespace SaveGuard.Core.Abstractions;

public interface IDesktopShell : IDisposable
{
    bool Visible { get; }
    event Action? Open;
    event Action? Quick;
    event Action? Exit;
    event Action? TrayLost;
    string OpenText { get; set; }
    string QuickText { get; set; }
    string ExitText { get; set; }
    bool Notify(string title, string message);
    bool Register(uint modifiers, uint key);
}
