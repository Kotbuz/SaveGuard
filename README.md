# SaveGuard

<p align="center">
  <img src="save-shield-logo.svg" alt="SaveGuard logo" width="180">
</p>

<p align="center">
  <a href="#english">English</a> |
  <a href="#русский">Русский</a>
</p>

---

## English

**SaveGuard** is a Windows application that automatically creates backup copies of game saves.

Some games do not provide built-in backups or keep only a single save file. A corrupt or overwritten save can then mean losing hours of progress. SaveGuard runs alongside your game, copies the configured save files at a safe interval, keeps a restore history, and lets you recover a previous state in a few clicks.

> SaveGuard is a Windows desktop application built with C#, .NET 8, and WPF.

### What you can do

- Discover installed Steam games and launch supported games directly.
- Add games manually when Steam discovery is not available.
- Back up a save folder, a specific file, a file mask such as `*.sav`, or the latest modified save.
- Create backups automatically while the game is running.
- Set the backup interval and retention limits.
- Review backup date, time, size, and reason.
- Restore a save safely, with a pre-restoration backup of the current state.
- Create and restore a quick backup with one click or a global hotkey.
- Watch for a directly launched Steam game, if watch mode is enabled.
- Show Windows notifications for backups, restore operations, game activity, and errors.
- Minimize to the system tray and start with Windows, if enabled.
- Use Russian or English, or follow the Windows system language.
- Choose a light, dark, or system theme.
- Update through Velopack without manually reinstalling the app.

### How it works

1. Add a game from the Steam library or manually.
2. Select the game executable and the folder that contains its saves.
3. Optionally limit the backup to one file or a file mask.
4. Choose the backup interval and retention limits.
5. Launch the game from SaveGuard, or enable watch mode for a game launched elsewhere.
6. SaveGuard creates backups when the save files change and removes expired backups according to your limits.
7. Restore any backup whenever the game is closed.

Before restoration, SaveGuard creates a backup of the current save state. It then replaces the save files with the selected archive.

### Requirements

- Windows 10 or Windows 11, 64-bit
- No separate .NET installation is required for published builds
- .NET 8 SDK is required to build or develop the project

### Installation

Download one of the release packages from [GitHub Releases](https://github.com/Kotbuz/SaveGuard/releases):

- **`SaveGuard-win-Setup.exe`** - recommended installer. It creates Start menu and desktop shortcuts and can update the app automatically.
- **`SaveGuard-win-Portable.zip`** - extract the archive and run `SaveGuard.App.exe`.

The installer does not require administrator privileges.

### Data and privacy

SaveGuard stores its local data in:

```text
%AppData%\SaveGuard\
├─ config.json
├─ logs\
└─ backups\
   └─ <Game>\
      ├─ 2026-12-08_18-30-00.zip
      └─ quick.zip
```

Configuration, logs, and backups remain on the computer. SaveGuard does not upload your save files or personal data. Internet access is only used for optional update checks.

### Development

Run the application:

```powers
dotnet run --project .\src\SaveGuard.App\
```

Build a self-contained single-file executable:

```powers
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

Build the installer and portable package:

```powers
powershell -ExecutionPolicy Bypass -File tools\pack-release.ps1 -Version 1.0.0
```

The release script publishes the app, packages it with Velopack, and writes output to `artifacts\releases\`.

Publish a GitHub release by pushing a version tag:

```powers
git tag v1.0.0
git push origin v1.0.0
```

The GitHub Actions workflow in `.github/workflows/release.yml` builds and publishes the installer, portable archive, and update package.

### Tests

```powers
dotnet test SaveGuard.sln
```

### Project structure

```text
src/
├─ SaveGuard.App/          # WPF views and MVVM view models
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

**SaveGuard** — приложение для Windows, которое автоматически создаёт резервные копии сохранений игр.

Некоторые игры не умеют делать резервные копии самостоятельно или хранят только одно сохранение. Повреждённый или случайно перезаписанный файл может стоить часам игрового прогресса. SaveGuard работает вместе с игрой, копирует выбранные сохранения по заданному интервалу, хранит историю копий и позволяет вернуть прежнее состояние в несколько кликов.

> SaveGuard — настольное приложение для Windows, написанное на C#, .NET 8 и WPF.

### Возможности

- Поиск установленных игр в библиотеке Steam и запуск поддерживаемых игр.
- Ручное добавление игры, если она не найдена в Steam.
- Резервное копирование всей папки сохранений, одного файла, маски вида `*.sav` или последнего изменённого файла.
- Автоматические копии во время работы игры.
- Настраиваемые интервал копирования и лимиты хранения.
- Просмотр даты, времени, размера и причины создания копии.
- Безопасное восстановление с предварительной копией текущего состояния.
- Быстрое сохранение и восстановление одной кнопкой или глобальной горячей клавишей.
- Опциональное отслеживание игры, запущенной не из SaveGuard.
- Системные уведомления Windows о копиях, восстановлении, запуске игры и ошибках.
- Сворачивание в трей и автозапуск с Windows по желанию.
- Русский или английский интерфейс, а также режим языка системы.
- Светлая, тёмная или системная тема оформления.
- Автоматическое обновление через Velopack.

### Как это работает

1. Добавьте игру из библиотеки Steam или вручную.
2. Выберите исполняемый файл игры и папку с сохранениями.
3. При необходимости ограничьте копирование одним файлом или маской.
4. Задайте интервал копирования и лимиты хранения.
5. Запустите игру через SaveGuard или включите режим наблюдения для запуска из другого приложения.
6. SaveGuard создаёт копии при изменении сохранений и удаляет старые копии по вашим лимитам.
7. Восстановите нужную копию, пока игра закрыта.

Перед восстановлением SaveGuard создаёт копию текущего состояния сохранений, затем заменяет файлы содержимым выбранного архива.

### Требования

- Windows 10 или Windows 11, 64-битная версия
- Для готовой сборки отдельная установка .NET не нужна
- Для сборки и разработки нужен .NET 8 SDK

### Установка

Скачайте пакет со страницы [GitHub Releases](https://github.com/Kotbuz/SaveGuard/releases):

- **`SaveGuard-win-Setup.exe`** — рекомендуемый установщик. Создаёт ярлыки в меню «Пуск» и на рабочем столе, поддерживает автоматические обновления.
- **`SaveGuard-win-Portable.zip`** — распакуйте архив и запустите `SaveGuard.App.exe`.

Установщик не требует прав администратора.

### Данные и конфиденциальность

SaveGuard хранит данные локально в папке:

```text
%AppData%\SaveGuard\
├─ config.json
├─ logs\
└─ backups\
   └─ <Игра>\
      ├─ 2026-12-08_18-30-00.zip
      └─ quick.zip
```

Настройки, журналы и резервные копии остаются на компьютере. SaveGuard не загружает ваши сохранения или личные данные в интернет. Доступ к интернету нужен только для необязательной проверки обновлений.

### Разработка

Запуск приложения:

```powers
dotnet run --project .\src\SaveGuard.App\
```

Сборка отдельного самодостаточного exe-файла:

```powers
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

Сборка установщика и портативного пакета:

```powers
powershell -ExecutionPolicy Bypass -File tools\pack-release.ps1 -Version 1.0.0
```

Скрипт публикует приложение, упаковывает его через Velopack и сохраняет результаты в `artifacts\releases\`.

Публикация релиза на GitHub через тег версии:

```powers
git tag v1.0.0
git push origin v1.0.0
```

GitHub Actions из `.github/workflows/release.yml` соберёт и опубликует установщик, портативный архив и пакет обновления.

### Тесты

```powers
dotnet test SaveGuard.sln
```

### Структура проекта

```text
src/
├─ SaveGuard.App/          # Окна WPF и ViewModel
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
