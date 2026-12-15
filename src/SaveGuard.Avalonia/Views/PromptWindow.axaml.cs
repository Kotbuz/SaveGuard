using Avalonia.Controls;
using Avalonia.Interactivity;
using static SaveGuard.Desktop.Strings;

namespace SaveGuard.Desktop.Views;

public partial class PromptWindow : Window
{
    public PromptWindow() => InitializeComponent();

    private void Dismiss(object? sender, RoutedEventArgs e) => Close(false);
    private void Confirm(object? sender, RoutedEventArgs e) => Close(true);

    private static PromptWindow Create(string titleKey, string text, string? action)
    {
        var dialog = new PromptWindow { Title = Get(titleKey) };
        dialog.Message.Text = text;
        dialog.Cancel.IsVisible = action != null;
        dialog.Accept.Content = Get(action ?? "Close");
        return dialog;
    }

    public static PromptWindow StartupError(string message) => Create("Error", message, null);

    public static Task<bool> Ask(Window owner, string titleKey, string text, string action) =>
        Create(titleKey, text, action).ShowDialog<bool>(owner);

    public static Task Info(Window owner, string titleKey, string text) =>
        Create(titleKey, text, null).ShowDialog<bool>(owner);

    public static async Task<string?> Pick(Window owner, string titleKey, string[] paths)
    {
        var dialog = Create(titleKey, Get(titleKey), "Pick");
        dialog.Choices.ItemsSource = paths;
        dialog.Choices.SelectedIndex = 0;
        dialog.Choices.IsVisible = true;
        return await dialog.ShowDialog<bool>(owner) ? dialog.Choices.SelectedItem as string : null;
    }
}
