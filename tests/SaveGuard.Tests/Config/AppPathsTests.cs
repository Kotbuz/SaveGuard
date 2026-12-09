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
    public void SetBackupsFolder_MovesExistingArchives()
    {
        var paths = new AppPaths(_tempRoot);
        paths.EnsureCreated();

        var oldGameFolder = paths.GetGameBackupsFolder(Guid.NewGuid());
        Directory.CreateDirectory(oldGameFolder);
        var oldArchive = Path.Combine(oldGameFolder, "backup.zip");
        File.WriteAllText(oldArchive, "archive");

        var newRoot = Path.Combine(_tempRoot, "new-backups");
        paths.SetBackupsFolder(newRoot).Should().BeTrue();

        var gameId = new DirectoryInfo(oldGameFolder).Name;
        File.Exists(Path.Combine(newRoot, gameId, "backup.zip")).Should().BeTrue();
        Directory.Exists(oldGameFolder).Should().BeFalse();
    }

    [Fact]
    public void SetBackupsFolder_RejectsFolderInsideOldRoot()
    {
        var paths = new AppPaths(_tempRoot);
        paths.EnsureCreated();

        var insideRoot = Path.Combine(paths.BackupsFolder, "nested");
        paths.SetBackupsFolder(insideRoot).Should().BeFalse();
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
