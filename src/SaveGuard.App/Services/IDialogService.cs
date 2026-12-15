using SaveGuard.App.ViewModels;

namespace SaveGuard.App.Services;

/// <summary>
/// Показывает пользователю диалоговые окна и системные диалоги выбора.
/// </summary>
public interface IDialogService
{
    /// <summary>
    /// Открывает окно выбора папки. Возвращает путь или null, если пользователь отменил.
    /// </summary>
    string? PickFolder(string title, string? initialFolder = null);

    /// <summary>
    /// Открывает окно выбора файла. Возвращает путь или null, если пользователь отменил.
    /// </summary>
    string? PickFile(string title, string filter, string? initialFolder = null);

    /// <summary>Открывает диалог сохранения файла. Возвращает путь или null при отмене.</summary>
    string? SaveFile(string title, string filter, string? suggestedFileName = null);

    void PrepareGameEditor();

    /// <summary>
    /// Открывает окно редактора игры. Возвращает true, если пользователь сохранил изменения.
    /// </summary>
    /// <param name="viewModel">ViewModel редактора.</param>
    bool EditGame(GameEditorViewModel viewModel);

    /// <summary>Показывает содержимое или сравнение архивов бэкапов.</summary>
    void ShowBackupDetails(BackupDetailsViewModel viewModel);

    /// <summary>Показывает информационное сообщение.</summary>
    void ShowInfo(string message, string title = "SaveGuard");

    /// <summary>Показывает сообщение об ошибке.</summary>
    void ShowError(string message, string title = "SaveGuard");

    /// <summary>Запрашивает подтверждение. Возвращает true, если пользователь согласен.</summary>
    bool Confirm(string message, string title = "SaveGuard");
}
