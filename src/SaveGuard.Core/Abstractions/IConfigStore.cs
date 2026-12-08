using SaveGuard.Core.Models;

namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Хранилище настроек приложения (чтение/запись config.json).
/// </summary>
public interface IConfigStore
{
    /// <summary>
    /// Загружает настройки из файла. Если файл отсутствует или повреждён,
    /// возвращает настройки по умолчанию.
    /// </summary>
    AppSettings Load();

    /// <summary>Сохраняет настройки в файл.</summary>
    void Save(AppSettings settings);
}
