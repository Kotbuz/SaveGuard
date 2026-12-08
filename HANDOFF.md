# SaveGuard — передача проекта (handoff)

Документ содержит весь контекст проекта, чтобы продолжить работу на другом компьютере
или передать другому разработчику/агенту. Читать сверху вниз.

---

## 1. Что это за проект

**SaveGuard** — утилита для Windows, которая делает резервные копии сохранений игр там,
где встроенного бэкапа нет (или он неудобный). Программа запускает игру сама, пока игра
работает — периодически копирует сохранения, а из интерфейса можно просматривать историю
копий и восстанавливать любую из них.

- **Стек:** C# / .NET 8, WPF, MVVM (CommunityToolkit.Mvvm), Serilog.
- **Платформа:** только Windows (10/11).
- **Имя продукта:** SaveGuard (`SaveGuard.exe`).
- **Репозиторий:** папка `SaveGuard` (локально `C:\Users\<user>\source\repos\SaveGuard`).
- **Git:** пока НЕ инициализирован.

---

## 2. Ключевые решения (зафиксировано)

| Вопрос | Решение |
|---|---|
| Язык / стек | C# / .NET 8 + WPF (MVVM) |
| Целевая ОС | Только Windows |
| Запуск игры | Через утилиту (кнопка «Играть»), плюс опциональный режим наблюдения |
| Триггер бэкапа | Таймер по периоду + проверка изменения файлов (сигнатура) |
| Что бэкапить | Одна папка сохранений на игру; режим выбора: последний файл / один файл / по маске / вся папка |
| Автопоиск игр | Скан библиотек Steam (libraryfolders.vdf + appmanifest) + ручной выбор |
| Выбор exe | Если exe несколько — предлагается выбрать, кандидаты ранжируются |
| Хранение бэкапов | ZIP с таймстампом + ротация по количеству/возрасту |
| Быстрый бэкап | Один файл `quick.zip`, перезаписывается, вне ротации |
| Горячая клавиша | Глобальная, опционально (быстрый бэкап) |
| Страховка при восстановлении | Да, авто-бэкап текущего состояния (PreRestore) |
| Расположение данных | `%AppData%\SaveGuard` |
| Дефолты | Период 10 мин, хранить 5 копий / 7 дней |
| Шифрование | Нет |
| Автозапуск / проверка обновлений | Выключены по умолчанию |

---

## 3. Архитектура

Слоистая, четыре проекта в `SaveGuard.sln`:

```
SaveGuard.sln
├─ src/SaveGuard.App/            # WPF: View, ViewModel, сервисы UI, DI-хост
├─ src/SaveGuard.Core/           # домен: модели + абстракции (без UI)
├─ src/SaveGuard.Infrastructure/ # реализации: JSON, Steam, ZIP, процессы, реестр
├─ tests/SaveGuard.Tests/        # xUnit + FluentAssertions
└─ tools/IconGenerator/          # утилита генерации .ico из логотипа
```

- `Core` не знает про WPF и конкретную ФС — только интерфейсы.
- DI: `Microsoft.Extensions.Hosting`, регистрация в `AddInfrastructure()` и `AddApp()`.
- Логи: Serilog в `%AppData%\SaveGuard\logs` (суточная ротация, 14 файлов).

**Ссылки проектов:** App→Core+Infrastructure, Infrastructure→Core, Tests→Core+Infrastructure.

**TFM:** Core — `net8.0`; App/Infrastructure/Tests — `net8.0-windows`.

---

## 4. Модель данных (Core/Models)

- `GameProfile` — профиль игры: `Id`, `Name`, `GameFolder`, `ExecutablePath`,
  `LaunchArguments`, `SteamAppId`, `SaveFolder`, `SelectionMode`, `FileFilter`,
  `SingleFilePath`, `BackupInterval` (10 мин), `MaxBackups` (5), `MaxAgeDays` (7), `Enabled`.
- `SaveSelectionMode` — enum: `WholeFolder`, `Filter`, `SingleFile`, `LatestFile`
  (дефолт `LatestFile`).
- `BackupEntry` — запись о бэкапе: `Id`, `GameProfileId`, `CreatedUtc`, `ArchivePath`,
  `SizeBytes`, `Reason`, `IsQuick`.
- `BackupReason` — enum: `Auto`, `Manual`, `PreRestore`, `Quick`.
- `AppSettings` — `SchemaVersion`, `BackupRootFolder`, `StartWithWindows`,
  `WatchModeEnabled`, `MinimizeToTray`, `QuickBackupHotkey`, `LogLevel`, `Games`.
- `SaveFileInfo` — файл в бэкапе (путь, относительный путь, размер, время).
- `RestoreResult` — результат восстановления (`Success`, `RestoredFileCount`,
  `PreRestoreBackup`, `LikelyFileLocked`, `Message`).
- `SteamGame` — найденная игра Steam (`AppId`, `Name`, `InstallFolder`).

**Абстракции (Core/Abstractions):** `IAppPaths`, `IConfigStore`, `ISteamLibraryScanner`,
`IExecutableFinder`, `IBackupService`, `IBackupHistoryService`, `IRestoreService`,
`IGameLauncher`, `IBackupScheduler`, `IProcessWatcher`, `IStartupService`.

---

## 5. Реализации (Infrastructure)

- **Config:** `AppPaths` (`%AppData%\SaveGuard`, `GetGameBackupsFolder`), `JsonConfigStore`
  (атомарная запись через temp, camelCase).
- **Steam:** `ValveKeyValues` + `ValveKeyValuesParser` (парсер формата Valve),
  `SteamLibraryScanner` (реестр + `libraryfolders.vdf` + `appmanifest_*.acf`),
  `ExecutableFinder` (поиск/фильтрация/ранжирование exe).
- **Archiving:** `BackupArchiveNaming` (имена `2026-12-08_18-30-00_auto.zip`, `quick.zip`),
  `SaveFileCollector` (сбор файлов по режиму + сигнатура изменений),
  `BackupService` (ZIP, атомарная запись, ротация, быстрый бэкап),
  `BackupHistoryService` (история из папки), `RestoreService` (распаковка во временную
  папку → перенос на место, защита от path traversal, страховочный бэкап).
- **Processes:** `GameLauncher` (запуск + отслеживание по имени процесса с окном
  стабильности 15с и запасом на завершение 60с — для случая Steam Cloud),
  `BackupScheduler` (таймер + сигнатура), `ProcessWatcher` (polling раз в 5с).
- **Startup:** `StartupService` (реестр `HKCU\...\Run`).

## 6. Слой приложения (App)

- **ViewModels:** `MainViewModel` (список игр, история, запуск игры, восстановление,
  настройки), `GameEditorViewModel` (+ фабрика), `AppSettingsViewModel` (+ фабрика).
- **Views:** `MainWindow` (+ code-behind: трей, хоткей, сворачивание),
  `GameEditorWindow`, `AppSettingsWindow`, `LogoView` (векторный логотип).
- **Services:** `DialogService` (диалоги, выбор папок/файлов), `TrayService` (NotifyIcon),
  `HotkeyService` (RegisterHotKey).
- **Конвертеры:** `SizeConverter`, `BooleanToVisibilityConverter`.

---

## 7. Что сделано (по этапам плана)

- ✅ Этап 0 — каркас, проекты, DI, логирование, конфиги.
- ✅ Этап 1 — модели, JSON-хранилище.
- ✅ Этап 2 — Steam-сканер, поиск exe.
- ✅ Этап 3 — движок бэкапов (ZIP, ротация, quick.zip).
- ✅ Этап 4 — запуск игры, планировщик, режим наблюдения.
- ✅ Этап 5 — восстановление (+ страховочный бэкап, + горячая клавиша в Этапе 7).
- ✅ Этап 6 — интерфейс (список игр, мастер, история, предпросмотр, логотип).
- ✅ Этап 7 — трей, автозапуск, горячая клавиша, окно настроек.

### Осталось
- ⬜ **Этап 8 — поставка:** сборка в один exe (`PublishSingleFile`, self-contained),
  финальное тестирование на реальных играх, README.
- Опционально: локализация RU/EN.

---

## 8. Известные нюансы и подводные камни

1. **Steam Cloud / синхронизация.** Запускаемый exe может завершиться во время
   синхронизации, а реальная игра стартует позже под другим PID. Поэтому `GameLauncher`
   отслеживает по **имени процесса**, а не по PID (окно стабильности 15с, запас 60с).
   Игра считается «завершённой» ~через минуту после закрытия — это намеренно.
2. **Factorio и подобные.** В папке лежит вся история сохранений — бэкап «всей папки»
   может быть 1.5+ ГБ. Дефолт режима — **«последний сохранённый файл»**, есть
   предупреждение о большом объёме (>200 МБ).
3. **Восстановление при запущенной игре.** Не блокируется, но предупреждает. Если файлы
   заняты (игра держит их) — `RestoreResult.LikelyFileLocked` → просим закрыть игру.
4. **WinForms в WPF.** Для трея подключён `FrameworkReference Microsoft.WindowsDesktop.App.WindowsForms`
   (НЕ `UseWindowsForms`, иначе конфликт типов `Application`/`UserControl`).
5. **Запуск из VS Code/терминала.** Нельзя одновременно с Visual Studio — дерутся за файлы
   в `bin`. Ошибка `MSB3026/file in use` — закрой запущенное приложение или VS.
6. **Сборка .NET-пакетов.** NuGet по умолчанию тянул `Microsoft.Extensions.*` 11.x, которые
   не поддерживают `net8.0` — версии зафиксированы на 8.0.x в csproj.
7. **Логи в консоли PowerShell** могут выглядеть как «кракозябры» — файл в UTF-8 корректный,
   это лишь кодировка консоли.

---

## 9. Как собрать и запустить

Требования: **.NET 8 SDK** (установлен и 9, таргет-паки 8 есть), workload
«.NET desktop development» для VS.

```powershell
# Сборка
dotnet build SaveGuard.sln

# Тесты
dotnet test SaveGuard.sln

# Запуск
dotnet run --project src/SaveGuard.App
```

Из VS Code: **F5** (настроены `.vscode/launch.json` и `tasks.json`).
Из Visual Studio: `SaveGuard.App` — стартовый проект.

Регенерация иконки:
```powershell
dotnet run --project tools/IconGenerator -- src/SaveGuard.App/saveguard.ico
```

---

## 10. Где хранятся данные приложения

```
%AppData%\SaveGuard\
├─ config.json      # настройки + список игр
├─ logs\            # логи (saveguard-YYYYMMDD.log)
└─ backups\
   └─ <GameId>\
      ├─ 2026-12-08_18-30-00_auto.zip   # обычные (ротация)
      └─ quick.zip                       # быстрый (вне ротации)
```

---

## 11. Файлы-ориентиры

- `PLAN.md` — подробный план разработки (этапы, риски, критерии MVP).
- `README.md` — описание для пользователей.
- `COMMIT_NOTES.md` — готовые тексты коммитов (в `.gitignore`).
- `save-shield-logo.svg` — исходный логотип (дискета со щитом).

---

## 12. Идеи на будущее (обсуждалось, не сделано)

- Поддержка нескольких масок через `;` (сейчас одна маска).
- Уведомления из трея при автобэкапе.
- Локализация RU/EN.
- Проверка обновлений.
