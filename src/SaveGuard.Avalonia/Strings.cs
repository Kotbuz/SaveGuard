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
        ["MiB"] = ("МиБ", "MiB"),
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
