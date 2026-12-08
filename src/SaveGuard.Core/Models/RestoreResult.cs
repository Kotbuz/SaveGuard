namespace SaveGuard.Core.Models;

/// <summary>
/// Результат операции восстановления сохранений из бэкапа.
/// </summary>
public sealed class RestoreResult
{
    /// <summary>Успешно ли выполнено восстановление.</summary>
    public bool Success { get; init; }

    /// <summary>Сколько файлов восстановлено.</summary>
    public int RestoredFileCount { get; init; }

    /// <summary>Запись о страховочном бэкапе текущего состояния (может быть null).</summary>
    public BackupEntry? PreRestoreBackup { get; init; }

    /// <summary>Сообщение для пользователя.</summary>
    public string Message { get; init; } = string.Empty;
}
