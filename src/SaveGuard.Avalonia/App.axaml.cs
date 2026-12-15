using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SaveGuard.Desktop.Views;

namespace SaveGuard.Desktop;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        Strings.SetLanguage(this, english: false);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            try
            {
                desktop.MainWindow = new MainWindow();
            }
            catch (Exception ex)
            {
                desktop.MainWindow = PromptWindow.StartupError(ex.Message);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
