using System.Diagnostics;
using Microsoft.Win32;
using SaveGuard.Core.Abstractions;

namespace SaveGuard.Platform.Windows.Startup;

/// <summary>
/// Управляет автозапуском через ветку реестра HKCU\...\Run.
/// </summary>
public sealed class StartupService : IStartupService
{
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "SaveGuard";

    public bool IsEnabled
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
                return key?.GetValue(AppName) is string value && !string.IsNullOrWhiteSpace(value);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);

        if (enabled)
        {
            var exePath = GetExecutablePath();
            if (string.IsNullOrEmpty(exePath))
            {
                throw new InvalidOperationException("Не удалось определить путь к приложению.");
            }

            key.SetValue(AppName, $"\"{exePath}\"");
        }
        else
        {
            if (key.GetValue(AppName) is not null)
            {
                key.DeleteValue(AppName, throwOnMissingValue: false);
            }
        }
    }

    private static string? GetExecutablePath()
    {
        // В опубликованном single-file приложении — путь к текущему exe.
        var exePath = Environment.ProcessPath;

        // В режиме разработки (dotnet run) ProcessPath — это dotnet.exe,
        // поэтому используем основной модуль сборки, если он .exe.
        if (!string.IsNullOrEmpty(exePath) &&
            exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
            !exePath.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase))
        {
            return exePath;
        }

        try
        {
            var mainModule = Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrEmpty(mainModule) &&
                mainModule.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                !mainModule.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                return mainModule;
            }
        }
        catch (Exception)
        {
            // Игнорируем.
        }

        return exePath;
    }
}
