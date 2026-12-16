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

    public void SetEnabled(bool enabled) => Apply(enabled, () => { });

    public static void Apply(bool enabled, Action save)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        var previous = key.GetValue(AppName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        var kind = previous == null ? RegistryValueKind.None : key.GetValueKind(AppName);
        if (enabled)
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe) || Path.GetFileName(exe).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Для автозапуска запустите SaveGuard через исполняемый файл.");
            key.SetValue(AppName, $"\"{exe}\"");
        }
        else key.DeleteValue(AppName, throwOnMissingValue: false);

        try { save(); }
        catch
        {
            if (previous == null) key.DeleteValue(AppName, throwOnMissingValue: false);
            else key.SetValue(AppName, previous, kind);
            throw;
        }
    }
}
