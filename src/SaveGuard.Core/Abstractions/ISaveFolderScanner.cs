namespace SaveGuard.Core.Abstractions;

/// <summary>Находит вероятные папки сохранений без изменения профиля.</summary>
public interface ISaveFolderScanner
{
    /// <summary>Возвращает найденные кандидаты по имени игры и папке установки.</summary>
    IReadOnlyList<string> FindCandidates(string gameName, string gameFolder, string? steamAppId = null);
}
