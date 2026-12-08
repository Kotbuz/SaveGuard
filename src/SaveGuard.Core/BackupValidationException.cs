namespace SaveGuard.Core;

/// <summary>
/// Выбрасывается, когда созданный бэкап выглядит некорректным — например, резко
/// меньше обычного (вероятно, сохранение ещё записывается или выбран не тот файл).
/// Такой бэкап не сохраняется.
/// Наследуется от <see cref="InvalidOperationException"/>, чтобы существующая
/// обработка ошибок срабатывала как обычно.
/// </summary>
public sealed class BackupValidationException : InvalidOperationException
{
    public BackupValidationException(string message) : base(message)
    {
    }
}
