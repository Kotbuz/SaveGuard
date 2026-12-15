using SaveGuard.Core.Abstractions;

namespace SaveGuard.Platform.Windows.Steam;

/// <summary>
/// Ищет исполняемые файлы (.exe) в папке игры и отсеивает служебные.
/// </summary>
public sealed class ExecutableFinder : IExecutableFinder
{
    // Подстроки в имени файла, по которым определяем служебные exe.
    private static readonly string[] ServiceMarkers =
    {
        "vcredist", "vc_redist", "redist", "directx", "dxsetup", "dxwebsetup",
        "dotnet", "netfx", "setup", "install", "uninstall", "unins",
        "crashhandler", "crashreport", "crashpad", "crashreportclient",
        "crashsender", "werfault", "sndrpt", "bugsplat",
        "unitycrashhandler", "ue4prereqsetup", "ue5prereqsetup", "prereq",
        "easyanticheat", "eaclauncher", "beservice", "battleye", "beclient",
        "steamerrorreporter", "activation", "support", "cleanup",
        "launcher_installer", "vcsetup", "oalinst",
    };

    // Подстроки, повышающие «похожесть на игру».
    private static readonly string[] GameMarkers =
    {
        "game", "win64", "win32", "shipping", "client",
    };

    // Служебные папки, содержимое которых не рассматриваем.
    private static readonly string[] ServiceFolders =
    {
        "_CommonRedist", "Redist", "redist", "DirectX", "VCRedist",
        "Support", "Tools", "Engine", "EasyAntiCheat", "BattlEye",
    };

    public IReadOnlyList<string> FindCandidates(string gameFolder, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(gameFolder) || !Directory.Exists(gameFolder))
        {
            return Array.Empty<string>();
        }

        token.ThrowIfCancellationRequested();
        var files = Directory.EnumerateFiles(gameFolder, "*", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = false,
                AttributesToSkip = FileAttributes.ReparsePoint,
            })
            .Where(path =>
            {
                token.ThrowIfCancellationRequested();
                return path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
            })
            .Where(path => !IsInServiceFolder(gameFolder, path))
            .Where(path => !IsServiceExecutable(Path.GetFileName(path)));

        return files
            .OrderByDescending(path => Score(path, gameFolder))
            .ThenBy(path => path.Length)
            .ToList();
    }

    private static bool IsInServiceFolder(string gameFolder, string filePath)
    {
        var relative = Path.GetRelativePath(gameFolder, filePath);
        var segments = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        // Последний сегмент — имя файла, проверяем только папки.
        for (var i = 0; i < segments.Length - 1; i++)
        {
            if (ServiceFolders.Contains(segments[i], StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsServiceExecutable(string fileName)
    {
        return ServiceMarkers.Any(marker =>
            fileName.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static int Score(string filePath, string gameFolder)
    {
        var fileName = Path.GetFileNameWithoutExtension(filePath);
        var relative = Path.GetRelativePath(gameFolder, filePath);
        var depth = relative.Count(c => c == Path.DirectorySeparatorChar);

        var score = 0;

        // Файл лежит неглубоко — вероятнее основной.
        score -= depth * 5;

        // Имя совпадает с названием папки игры — сильный признак.
        var gameFolderName = NormalizeName(Path.GetFileName(gameFolder.TrimEnd(Path.DirectorySeparatorChar)));
        if (!string.IsNullOrEmpty(gameFolderName) &&
            NormalizeName(fileName).Contains(gameFolderName, StringComparison.OrdinalIgnoreCase))
        {
            score += 30;
        }

        // Имя содержит игровые маркеры.
        foreach (var marker in GameMarkers)
        {
            if (fileName.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                score += 5;
            }
        }

        return score;
    }

    /// <summary>
    /// Убирает пробелы, подчёркивания, дефисы и точки, чтобы «Scrap Mechanic»
    /// и «ScrapMechanic» считались совпадающими.
    /// </summary>
    private static string NormalizeName(string value)
    {
        return new string(value
            .Where(c => !char.IsWhiteSpace(c) && c is not ('_' or '-' or '.'))
            .ToArray());
    }
}
