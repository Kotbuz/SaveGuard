namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Ищет исполняемые файлы (.exe) в папке игры и отсеивает служебные.
/// </summary>
public interface IExecutableFinder
{
    /// <summary>
    /// Возвращает список вероятных исполняемых файлов игры (полные пути),
    /// отсортированный по убыванию «похожести на игру».
    /// Служебные файлы (vcredist, unitycrashhandler, redist и т.п.) исключаются.
    /// </summary>
    /// <param name="gameFolder">Папка установки игры.</param>
    IReadOnlyList<string> FindCandidates(string gameFolder, CancellationToken token = default);
}
