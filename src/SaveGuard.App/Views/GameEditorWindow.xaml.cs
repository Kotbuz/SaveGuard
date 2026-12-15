using System.Windows;

namespace SaveGuard.App.Views;

/// <summary>
/// Окно добавления/редактирования игры.
/// </summary>
public partial class GameEditorWindow : Window
{
    public GameEditorWindow()
    {
        InitializeComponent();
        Closed += (_, _) => (DataContext as ViewModels.GameEditorViewModel)?.CancelScans();
    }
}
