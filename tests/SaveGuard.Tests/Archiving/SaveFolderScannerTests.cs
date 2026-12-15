using FluentAssertions;
using SaveGuard.Platform.Windows.Archiving;
using Xunit;

namespace SaveGuard.Tests.Archiving;

public sealed class SaveFolderScannerTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(), "SaveGuardSaveFolderScannerTests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void FindCandidates_FindsGameNamedFoldersAndSaveFoldersUnderGameDirectory()
    {
        var documents = Path.Combine(_root, "Documents");
        var gameFolder = Path.Combine(_root, "Installed", "Example Game");
        var namedCandidate = Path.Combine(documents, "My Games", "Example_Game");
        var savesCandidate = Path.Combine(gameFolder, "Data", "Saves");
        Directory.CreateDirectory(namedCandidate);
        Directory.CreateDirectory(savesCandidate);
        Directory.CreateDirectory(Path.Combine(documents, "Not Related"));
        File.WriteAllText(Path.Combine(namedCandidate, "profile.sav"), "save");
        File.WriteAllText(Path.Combine(savesCandidate, "slot.dat"), "save");

        var scanner = new SaveFolderScanner(new[] { documents });

        var candidates = scanner.FindCandidates("Example Game", gameFolder);

        candidates.Should().BeEquivalentTo(namedCandidate, savesCandidate);
    }

    [Fact]
    public void FindCandidates_IgnoresMatchingDirectoriesWithoutFiles()
    {
        var documents = Path.Combine(_root, "Documents");
        var emptyCandidate = Path.Combine(documents, "Example Game");
        Directory.CreateDirectory(emptyCandidate);

        var scanner = new SaveFolderScanner(new[] { documents });

        scanner.FindCandidates("Example Game", string.Empty).Should().BeEmpty();
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
