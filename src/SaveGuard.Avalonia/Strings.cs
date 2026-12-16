using Avalonia;
using SaveGuard.Infrastructure.Localization;

namespace SaveGuard.Desktop;

internal static class Strings
{
    private static readonly Dictionary<string, (string Ru, string En)> Preview = new()
    {
        ["Auto"] = ("Авто", "Auto"),
        ["Manual"] = ("Вручную", "Manual"),
        ["Quick"] = ("Быстрый", "Quick"),
        ["PreRestore"] = ("До отката", "Pre-restore"),
        ["AddFirst"] = ("Добавьте игру, чтобы начать.", "Add a game to get started."),
        ["Last"] = ("Последняя копия", "Last backup"),
        ["FolderOnly"] = ("Для ручных копий достаточно названия и папки сохранений. Для автобэкапов укажите исполняемый файл или выберите игру в Steam.", "For manual backups, enter a name and a save folder. For automatic backups, choose an executable or a Steam game."),
        ["SteamRequired"] = ("Укажите числовой Steam AppID и папку установленной игры.", "Enter a numeric Steam AppID and the game installation folder."),
        ["SteamPending"] = ("Ожидание запуска в Steam — {0}", "Waiting for Steam to start {0}"),
        ["SteamTimeout"] = ("Не удалось обнаружить процесс игры «{0}». Проверьте запуск в Steam и путь к игре.", "Could not detect {0}. Check Steam and the installation path."),
        ["StartupHint"] = ("При включении Windows будет запускать текущий файл приложения.", "Windows will launch this executable at sign-in."),
        ["TrayOpen"] = ("Открыть SaveGuard", "Open SaveGuard"),
        ["TrayExit"] = ("Выход", "Exit"),
        ["TrayUnavailable"] = ("Значок в трее недоступен. Окно останется открытым.", "Tray icon unavailable. The window will stay open."),
        ["UpdatePreview"] = ("Проверка обновлений доступна в пакетах Windows с поддержкой Velopack.", "Update checks are available in Velopack packages for Windows."),
        ["InstallUpdate"] = ("Установить", "Install"),
        ["Live"] = ("Локальные данные", "Local data"),
        ["LiveHint"] = ("Профили и архивы на этом компьютере", "Profiles and backups on this computer"),
        ["Error"] = ("Ошибка", "Error"),
        ["Busy"] = ("Выполняется операция…", "Working…"),
        ["ExportLocation"] = ("Выберите файл .zip вне папки резервных копий.", "Choose a .zip file outside the backup folder."),
        ["NewLocation"] = ("Перенести архивы в {0}? Существующие файлы не перезаписываются.", "Move archives to {0}? Existing files will not be overwritten."),
        ["StopWarning"] = ("Закрыть «{0}»? Через 5 секунд игра может быть завершена принудительно. Сохраните прогресс перед выходом.", "Close “{0}”? The game may be stopped forcibly after 5 seconds. Save progress first."),
        ["AlreadyRunning"] = ("Сначала завершите текущую игровую сессию.", "End the current game session first."),
        ["ImportWarning"] = ("Импортировать профили ({0}) и архивы? Используйте только доверенные пакеты. Проверьте пути перед запуском и восстановлением.", "Import {0} profiles and their backups? Use trusted packages only. Check paths before launching or restoring."),
        ["ImportReplace"] = ("Заменить профиль «{0}» и одноимённые архивы, включая quick.zip?", "Replace profile “{0}” and matching archive names, including quick.zip?"),
        ["GameDisabled"] = ("Автобэкапы отключены", "Automatic backups disabled"),
        ["PathConflict"] = ("Папки сохранений и архивов не должны пересекаться.", "Save and backup folders must not overlap."),
        ["ExeMissing"] = ("Файл запуска не найден.", "Executable file not found."),
        ["SameBackup"] = ("Выберите две разные копии.", "Select two different backups."),
        ["FolderRequired"] = ("Укажите папку бэкапов.", "Enter a backup folder."),
        ["Numbers"] = ("Укажите целые числа в полях расписания.", "Enter whole numbers in all schedule fields.")
    };

    public static bool English { get; private set; }

    public static string Get(string key)
    {
        if (OperatingSystem.IsLinux())
        {
            if (key == "LiveHint") return English ? "Local Linux profiles and backups" : "Локальные профили и архивы Linux";
            if (key == "NoExe") return English ? "No native executables found" : "Исполняемые файлы Linux не найдены";
            if (key == "RefreshExe") return English ? "Find native executables" : "Найти исполняемые файлы Linux";
        }
        if (Preview.TryGetValue(key, out var item)) return English ? item.En : item.Ru;
        return (English ? LocalizationStrings.En : LocalizationStrings.Ru)[key];
    }

    public static void SetLanguage(Application app, bool english)
    {
        if (English == english && app.Resources.ContainsKey("L.Ready")) return;
        English = english;
        foreach (var key in LocalizationStrings.Ru.Keys.Concat(Preview.Keys))
            app.Resources["L." + key] = Get(key);
    }
}
