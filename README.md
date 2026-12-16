# SaveGuard

<p align="center">
  <img src="src/SaveGuard.App/Resources/Icons/save-shield-logo.svg" alt="SaveGuard logo" width="180">
</p>

<p align="center">
  <a href="#english">English</a> |
  <a href="#русский">Русский</a>
</p>

---

## English

**Linux x64 support is experimental.** See [the Linux guide](packaging/linux/README.md) for setup, test coverage and limitations.

**SaveGuard** is a desktop application for Windows and Linux that automatically creates backup copies of game saves.

Some games do not provide built-in backups or keep only a single save file. A corrupt or overwritten save can then mean losing hours of progress. SaveGuard runs alongside your game, copies the configured save files at a safe interval, keeps a restore history, and lets you recover a previous state in a few clicks.

> SaveGuard is built with C#, .NET 10 and Avalonia.
>
> Current release: **2.0.0**.

### What you can do

- Discover installed Steam games and launch supported games directly.
- Add games manually when Steam discovery is not available.
- Back up a save folder, a specific file, the latest modified save, or files matching
  multiple include and exclude masks.
- Create backups automatically while the game is running.
- Create a final backup when a game exits and reject suspiciously small or invalid archives.
- Set the backup interval and retention limits.
- Choose where backups are stored; existing archives are moved when the location changes.
- Review local backup date and time, size, and reason; inspect or compare ZIP contents.
- Restore a save safely, with a pre-restoration backup of the current state.
- Create or replace the single `quick.zip` slot with one click or a global hotkey.
  SaveGuard does not restore this slot; load it from the game if supported.
- Export and import game profiles together with their backup archives.
- Find likely save folders and review their contents before selecting one.
- Watch for a directly launched Steam game, if watch mode is enabled.
- Show Windows notifications for backups, restore operations, game activity, and errors.
- Minimize to the system tray and start with Windows, if enabled.
- Use Russian or English, or follow the Windows system language.
- Choose a light, dark, or system theme.
- Edit application settings in the main window, with per-game launch and stop controls.
- Update through Velopack without manually reinstalling the app.

### How it works

1. Add a game from the Steam library or manually.
2. Select the game executable and the folder that contains its saves.
3. Optionally limit the backup to one file or configure multiple include and exclude masks.
4. Choose the backup interval and retention limits.
5. Launch the game from SaveGuard, or enable watch mode for a game launched elsewhere.
6. Choose the backup destination in settings. SaveGuard creates and verifies archives
   when save files change, and removes expired backups according to your limits.
7. Restore a backup from the history. If a game is running, SaveGuard asks you to
   confirm before proceeding.

Before restoration, SaveGuard creates a backup of the current save state. It then replaces the save files with the selected archive.

### Requirements

- Windows 10 or Windows 11 x64, or Linux x64 with X11 or XWayland
- No separate .NET installation is required for published builds
- Development requires the .NET 10 SDK. Windows tests also require .NET 8.

### Installation

Download one of the release packages from [GitHub Releases](https://github.com/Kotbuz/SaveGuard/releases):

- **`SaveGuard-win-Setup.exe`** - recommended installer. It creates Start menu and desktop shortcuts and can update the app automatically.
- **`SaveGuard-win-Portable.zip`** - extract the archive and run `SaveGuard.App.exe`.

- **`SaveGuard-linux-x86_64.AppImage`** — experimental Linux build. [Launch instructions](packaging/linux/README.md). Keep the window open for automatic backups.

The Windows installer does not require administrator privileges.

### Data and privacy

Linux uses `$XDG_DATA_HOME/SaveGuard` or `~/.local/share/SaveGuard`. Windows stores data in the following folder.

```text
%AppData%\SaveGuard\
├─ config.json
├─ logs\
└─ backups\
   └─ <Game>\
      ├─ 2026-12-08_18-30-00_+0700_auto.zip
      └─ quick.zip
```

Configuration, logs, and backups remain on the computer. SaveGuard does not upload your
save files or personal data. Internet access is only used for optional update checks.
The backup folder can be changed in the app settings; configuration and logs remain
under `%AppData%\SaveGuard\`.

### Development

Exit SaveGuard 1.1.2 from the tray first. Avalonia uses the same profiles and archives.
Select `SaveGuard.Avalonia` as the startup project in your IDE.
See [MIGRATION.md](MIGRATION.md) for the migration plan and test scope.

Run the application:

```powers
dotnet run --project .\src\SaveGuard.Avalonia\
```

Build a self-contained single-file executable:

```powers
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

Build the installer and portable package:

```powers
powershell -ExecutionPolicy Bypass -File tools\pack-release.ps1 -Version 2.0.0
```

The release script publishes the app, packages it with Velopack, and writes output to `artifacts\releases\`.

Publish a GitHub release by pushing a version tag:

```powers
git tag v2.0.0
git push origin v2.0.0
```

The GitHub Actions workflow in `.github/workflows/release.yml` builds and publishes the installer, portable archive, Windows update package and Linux AppImage.

### Tests

```powers
dotnet test SaveGuard.sln
```

### Project structure

```text
src/
├─ SaveGuard.Avalonia/     # Shared interface
├─ SaveGuard.Platform.Windows/
├─ SaveGuard.Platform.Linux/
├─ SaveGuard.App/          # Legacy WPF client
├─ SaveGuard.Core/         # Models and application interfaces
└─ SaveGuard.Infrastructure/
                           # Steam discovery, configuration, archiving, and OS integration
tests/
└─ SaveGuard.Tests/        # Unit tests
tools/
└─ pack-release.ps1        # Installer and update package builder
```

---

## Русский

**Поддержка Linux x64 экспериментальная.** Запуск AppImage, сборка и ограничения описаны в [инструкции для Linux](packaging/linux/README.md).

**SaveGuard** — приложение для Windows и Linux, которое автоматически создаёт резервные копии сохранений игр.

Некоторые игры не умеют делать резервные копии самостоятельно или хранят только одно сохранение. Повреждённый или случайно перезаписанный файл может стоить часам игрового прогресса. SaveGuard работает вместе с игрой, копирует выбранные сохранения по заданному интервалу, хранит историю копий и позволяет вернуть прежнее состояние в несколько кликов.

> SaveGuard — настольное приложение на C#, .NET 10 и Avalonia.
>
> Текущий релиз: **2.0.0**.

### Возможности

- Поиск установленных игр в библиотеке Steam и запуск поддерживаемых игр.
- Ручное добавление игры, если она не найдена в Steam.
- Резервное копирование всей папки, одного файла, последнего изменённого файла или
  файлов по нескольким маскам включения и исключения.
- Автоматические копии во время работы игры.
- Финальный бэкап после завершения игры; отклонение подозрительно маленьких и
  нечитаемых архивов.
- Настраиваемый интервал копирования и лимиты хранения.
- Выбор папки для бэкапов; при смене существующие архивы переносятся.
- Просмотр локальных даты и времени, размера и причины бэкапа; просмотр и сравнение содержимого ZIP.
- Безопасное восстановление с предварительной копией текущего состояния.
- Быстрое сохранение в единственный слот `quick.zip` кнопкой или глобальной горячей
  клавишей. SaveGuard не восстанавливает этот слот; загрузить его можно из игры,
  если она поддерживает такой способ.
- Экспорт и импорт профилей игр вместе с архивами бэкапов.
- Поиск вероятных папок сохранений с предпросмотром перед выбором.
- Опциональное отслеживание игры, запущенной не из SaveGuard.
- Системные уведомления Windows о копиях, восстановлении, запуске игры и ошибках.
- Сворачивание в трей и автозапуск с Windows по желанию.
- Русский или английский интерфейс, а также режим языка системы.
- Светлая, тёмная или системная тема оформления.
- Встроенные настройки в главном окне и отдельные кнопки запуска/остановки в строке каждой игры.
- Автоматическое обновление через Velopack.

### Как это работает

1. Добавьте игру из библиотеки Steam или вручную.
2. Выберите исполняемый файл игры и папку с сохранениями.
3. При необходимости ограничьте копирование одним файлом или настройте маски включения и исключения.
4. Задайте интервал копирования и лимиты хранения.
5. Запустите игру через SaveGuard или включите режим наблюдения для запуска из другого приложения.
6. При необходимости выберите папку для бэкапов. SaveGuard создаёт и проверяет архивы
   при изменении сохранений, затем удаляет старые копии по вашим лимитам.
7. Восстановите нужную копию из истории. Если игра запущена, SaveGuard попросит
   подтвердить действие.

Перед восстановлением SaveGuard создаёт копию текущего состояния сохранений, затем заменяет файлы содержимым выбранного архива.

### Требования

- Windows 10 или Windows 11 x64, либо Linux x64 с X11 или XWayland
- Для готовой сборки отдельная установка .NET не нужна
- Для сборки нужен .NET 10 SDK. Для тестов Windows также требуется .NET 8.

### Установка

Скачайте пакет со страницы [GitHub Releases](https://github.com/Kotbuz/SaveGuard/releases):

- **`SaveGuard-win-Setup.exe`** — рекомендуемый установщик. Создаёт ярлыки в меню «Пуск» и на рабочем столе, поддерживает автоматические обновления.
- **`SaveGuard-win-Portable.zip`** — распакуйте архив и запустите `SaveGuard.App.exe`.

- **`SaveGuard-linux-x86_64.AppImage`** — экспериментальная сборка для Linux. [Как запустить](packaging/linux/README.md). Для автобэкапов оставляйте окно открытым.

Установщик Windows не требует прав администратора.

### Данные и конфиденциальность

SaveGuard хранит данные локально в папке:

```text
%AppData%\SaveGuard\
├─ config.json
├─ logs\
└─ backups\
   └─ <Игра>\
      ├─ 2026-12-08_18-30-00_+0700_auto.zip
      └─ quick.zip
```

Настройки, журналы и резервные копии остаются на компьютере. SaveGuard не загружает
ваши сохранения или личные данные в интернет. Доступ к интернету нужен только для
необязательной проверки обновлений. Папку бэкапов можно изменить в настройках;
при смене расположения существующие архивы переносятся.

### Разработка

Сначала завершите SaveGuard 1.1.2 через трей. Avalonia использует те же профили и архивы.
Выберите в IDE запускаемый проект `SaveGuard.Avalonia`.
План переноса и границы тестирования описаны в [MIGRATION.md](MIGRATION.md).

Запуск приложения:

```powers
dotnet run --project .\src\SaveGuard.Avalonia\
```

Сборка отдельного самодостаточного exe-файла:

```powers
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

Сборка установщика и портативного пакета:

```powers
powershell -ExecutionPolicy Bypass -File tools\pack-release.ps1 -Version 2.0.0
```

Скрипт публикует приложение, упаковывает его через Velopack и сохраняет результаты в `artifacts\releases\`.

Публикация релиза на GitHub через тег версии:

```powers
git tag v2.0.0
git push origin v2.0.0
```

GitHub Actions из `.github/workflows/release.yml` соберёт и опубликует установщик, портативный архив, пакет обновления Windows и AppImage для Linux.

### Тесты

```powers
dotnet test SaveGuard.sln
```

### Структура проекта

```text
src/
├─ SaveGuard.Avalonia/     # Общий интерфейс
├─ SaveGuard.Platform.Windows/
├─ SaveGuard.Platform.Linux/
├─ SaveGuard.App/          # Предыдущий клиент WPF
├─ SaveGuard.Core/         # Модели и интерфейсы приложения
└─ SaveGuard.Infrastructure/
                           # Steam, конфигурация, архивы и интеграция с ОС
tests/
└─ SaveGuard.Tests/        # Модульные тесты
tools/
└─ pack-release.ps1        # Сборка установщика и пакета обновления
```

---

## Feedback / Обратная связь

Please report bugs and feature ideas in [GitHub Issues](https://github.com/Kotbuz/SaveGuard/issues).

Сообщайте об ошибках и предлагайте идеи в [GitHub Issues](https://github.com/Kotbuz/SaveGuard/issues).
