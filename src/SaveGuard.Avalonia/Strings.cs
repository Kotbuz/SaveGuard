using Avalonia;
using SaveGuard.Infrastructure.Localization;

namespace SaveGuard.Desktop;

internal static class Strings
{
    private static readonly Dictionary<string, (string Ru, string En)> Preview = new()
    {
        ["Demo"] = ("Тестовые данные", "Sample data"),
        ["DemoOnly"] = ("Изменения действуют до выхода из приложения.", "Changes last until you exit the application."),
        ["DemoSteam"] = ("Доступны только примеры игр.", "Only sample games are available."),
        ["Auto"] = ("Авто", "Auto"),
        ["Manual"] = ("Вручную", "Manual"),
        ["Quick"] = ("Быстрый", "Quick"),
        ["PreRestore"] = ("До отката", "Pre-restore"),
        ["AddFirst"] = ("Добавьте игру, чтобы начать.", "Add a game to get started."),
        ["Playing"] = ("Имитация запуска", "Simulated launch"),
        ["Stopped"] = ("Имитация остановки", "Simulated stop"),
        ["RestoreDemo"] = ("Имитация восстановления", "Simulated restore"),
        ["Last"] = ("Последняя копия", "Last backup"),
        ["MB"] = ("МБ", "MB"),
        ["DemoSettings"] = ("Тестовый режим. Файлы и системные настройки не меняются.", "Preview mode. Files and system settings stay unchanged."),
        ["DemoExport"] = ("Профили и копии сохранены в памяти. Импорт вернёт этот снимок до выхода из приложения.", "Profiles and backups were copied to memory. Import restores this snapshot until you exit."),
        ["DemoImport"] = ("Заменить текущие тестовые профили и копии последним экспортом?", "Replace sample profiles and backups with the last export?"),
        ["NoExport"] = ("Сначала экспортируйте тестовые профили.", "Export the sample profiles first."),
        ["Imported"] = ("Тестовые профили восстановлены.", "Sample profiles restored."),
        ["DemoUpdates"] = ("В прототипе проверка обновлений отключена.", "Update checks are disabled in this preview."),
        ["DemoNotification"] = ("Пример уведомления о создании резервной копии.", "Sample notification for a completed backup."),
        ["DemoRemoval"] = ("Удалить тестовую игру «{0}» вместе с её копиями?", "Remove the sample game “{0}” and its backups?"),
        ["DemoFolder"] = ("Путь используется только в прототипе.", "This path is only used in the preview."),
        ["SameBackup"] = ("Выберите две разные копии.", "Select two different backups."),
        ["FolderRequired"] = ("Укажите папку бэкапов.", "Enter a backup folder."),
        ["KB"] = ("КБ", "KB"),
        ["Numbers"] = ("Укажите целые числа в полях расписания.", "Enter whole numbers in all schedule fields.")
    };

    public static bool English { get; private set; }

    public static string Get(string key)
    {
        if (Preview.TryGetValue(key, out var item)) return English ? item.En : item.Ru;
        return (English ? LocalizationStrings.En : LocalizationStrings.Ru)[key];
    }

    public static void SetLanguage(Application app, bool english)
    {
        English = english;
        foreach (var key in LocalizationStrings.Ru.Keys.Concat(Preview.Keys))
            app.Resources["L." + key] = Get(key);
    }
}
