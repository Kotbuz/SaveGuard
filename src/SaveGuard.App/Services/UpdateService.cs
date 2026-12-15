using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Sources;

namespace SaveGuard.App.Services;

/// <summary>
/// Проверка и установка обновлений через Velopack (источник — GitHub Releases).
/// </summary>
public sealed class UpdateService : IUpdateService
{
    // Репозиторий, откуда берутся релизы с обновлениями.
    private const string RepositoryUrl = "https://github.com/Kotbuz/SaveGuard";

    private readonly ILogger<UpdateService> _logger;

    private UpdateManager? _manager;
    private Velopack.UpdateInfo? _pending;

    public UpdateService(ILogger<UpdateService> logger)
    {
        _logger = logger;
    }

    public string CurrentVersion
    {
        get
        {
            try
            {
                return _manager?.CurrentVersion?.ToString()
                    ?? typeof(UpdateService).Assembly.GetName().Version?.ToString(3)
                    ?? "0.0.0";
            }
            catch
            {
                return "0.0.0";
            }
        }
    }

    public bool IsInstalled
    {
        get
        {
            try
            {
                return GetManager().IsInstalled;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Не удалось определить статус установки");
                return false;
            }
        }
    }

    public async Task<AppUpdateInfo?> CheckForUpdatesAsync()
    {
        try
        {
            var manager = GetManager();
            var update = await manager.CheckForUpdatesAsync();
            if (update is null)
            {
                _logger.LogInformation("Обновлений не найдено (текущая версия {Version})", CurrentVersion);
                _pending = null;
                return null;
            }

            var version = update.TargetFullRelease.Version.ToString();
            _logger.LogInformation("Найдено обновление: {Version}", version);
            _pending = update;
            return new AppUpdateInfo(version);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось проверить обновления");
            return null;
        }
    }

    public async Task DownloadAndApplyAsync()
    {
        if (_pending is null)
        {
            await CheckForUpdatesAsync();
        }

        if (_pending is null)
        {
            throw new InvalidOperationException("Обновление не найдено. Проверьте обновления ещё раз.");
        }

        var manager = GetManager();
        await manager.DownloadUpdatesAsync(_pending);
        manager.ApplyUpdatesAndRestart(_pending);
    }

    private UpdateManager GetManager()
    {
        // Кэшируем менеджер, чтобы результат CheckForUpdatesAsync сохранялся
        // для последующего применения.
        return _manager ??= new UpdateManager(new GithubSource(RepositoryUrl, accessToken: null, prerelease: false));
    }
}
