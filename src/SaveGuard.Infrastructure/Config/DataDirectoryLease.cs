using System.Diagnostics;
using SaveGuard.Core.Abstractions;

namespace SaveGuard.Infrastructure.Config;

/// <summary>One cooperating writer per configuration directory, including across WPF and Avalonia.</summary>
public sealed class DataDirectoryLease : IDisposable
{
    private readonly FileStream _stream;
    private readonly bool _watchLegacy;
    private volatile bool _conflict;

    public DataDirectoryLease(IAppPaths paths, bool watchLegacy)
    {
        _watchLegacy = watchLegacy;
        Directory.CreateDirectory(paths.RootFolder);
        try
        {
            _stream = new FileStream(Path.Combine(paths.RootFolder, ".writer.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex)
        {
            throw new IOException("Папка данных SaveGuard занята. Закройте другой экземпляр, в том числе в трее.", ex);
        }
        try { Verify(); }
        catch { _stream.Dispose(); throw; }
    }

    public void Verify()
    {
        ObjectDisposedException.ThrowIf(_stream.SafeFileHandle.IsClosed, this);
        if (!_watchLegacy) return;
        // The published WPF 1.1.2 predates the lock. Never resume with stale settings.
        var processes = Process.GetProcessesByName("SaveGuard.App");
        try
        {
            if (processes.Any(p => p.Id != Environment.ProcessId)) _conflict = true;
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
        if (_conflict)
            throw new InvalidOperationException("Обнаружена версия WPF. Закройте обе версии SaveGuard и запустите только одну.");
    }

    public void Dispose() => _stream.Dispose();
}
