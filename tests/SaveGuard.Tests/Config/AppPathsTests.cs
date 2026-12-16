using FluentAssertions;
using SaveGuard.Infrastructure.Config;
using Xunit;

namespace SaveGuard.Tests.Config;

public sealed class AppPathsTests : IDisposable
{
    private readonly string _tempRoot;

    public AppPathsTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "SaveGuardAppPathsTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    [Fact]
    public void Save_MovesExistingArchives()
    {
        var paths = new AppPaths(_tempRoot);
        using var store = new ProfileStore(paths, watchLegacy: false);
        var next = store.Settings.WithGames([]);

        var oldGameFolder = paths.GetGameBackupsFolder(Guid.NewGuid());
        Directory.CreateDirectory(oldGameFolder);
        var oldArchive = Path.Combine(oldGameFolder, "backup.zip");
        File.WriteAllText(oldArchive, "archive");

        var newRoot = Path.Combine(_tempRoot, "new-backups");
        next.BackupRootFolder = newRoot;
        var unrelated = Path.Combine(oldGameFolder, "notes.txt");
        File.WriteAllText(unrelated, "keep");
        store.Save(next);

        var gameId = new DirectoryInfo(oldGameFolder).Name;
        File.Exists(Path.Combine(newRoot, gameId, "backup.zip")).Should().BeTrue();
        File.Exists(oldArchive).Should().BeFalse();
        File.ReadAllText(unrelated).Should().Be("keep");
    }

    [Fact]
    public void Save_RejectsFolderInsideOldRoot()
    {
        var paths = new AppPaths(_tempRoot);
        using var store = new ProfileStore(paths, watchLegacy: false);
        var next = store.Settings.WithGames([]);

        var insideRoot = Path.Combine(paths.BackupsFolder, "nested");
        next.BackupRootFolder = insideRoot;
        Action save = () => store.Save(next);
        save.Should().Throw<InvalidOperationException>();
        paths.BackupsFolder.Should().Be(Path.Combine(_tempRoot, "backups"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
