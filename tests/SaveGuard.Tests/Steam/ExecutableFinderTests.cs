using FluentAssertions;
using SaveGuard.Platform.Windows.Steam;
using Xunit;

namespace SaveGuard.Tests.Steam;

public sealed class ExecutableFinderTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly ExecutableFinder _finder = new();

    public ExecutableFinderTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "SaveGuardExeTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    [Fact]
    public void FindCandidates_ExcludesServiceExecutables()
    {
        // Arrange
        var gameFolder = Path.Combine(_tempRoot, "MyGame");
        Directory.CreateDirectory(gameFolder);
        Touch(Path.Combine(gameFolder, "MyGame.exe"));
        Touch(Path.Combine(gameFolder, "vcredist_x64.exe"));
        Touch(Path.Combine(gameFolder, "UnityCrashHandler64.exe"));

        // Act
        var candidates = _finder.FindCandidates(gameFolder);

        // Assert
        candidates.Should().ContainSingle();
        Path.GetFileName(candidates[0]).Should().Be("MyGame.exe");
    }

    [Fact]
    public void FindCandidates_ExcludesFilesInServiceFolders()
    {
        // Arrange
        var gameFolder = Path.Combine(_tempRoot, "MyGame");
        var redist = Path.Combine(gameFolder, "_CommonRedist", "DirectX");
        Directory.CreateDirectory(redist);
        Touch(Path.Combine(gameFolder, "MyGame.exe"));
        Touch(Path.Combine(redist, "DXSETUP.exe"));

        // Act
        var candidates = _finder.FindCandidates(gameFolder);

        // Assert
        candidates.Should().ContainSingle();
        Path.GetFileName(candidates[0]).Should().Be("MyGame.exe");
    }

    [Fact]
    public void FindCandidates_RanksShallowAndNamedMatchFirst()
    {
        // Arrange
        var gameFolder = Path.Combine(_tempRoot, "SuperGame");
        var nested = Path.Combine(gameFolder, "bin", "x64", "release");
        Directory.CreateDirectory(nested);
        Touch(Path.Combine(nested, "helper.exe"));
        Touch(Path.Combine(gameFolder, "SuperGame.exe"));

        // Act
        var candidates = _finder.FindCandidates(gameFolder);

        // Assert
        candidates.Should().HaveCount(2);
        Path.GetFileName(candidates[0]).Should().Be("SuperGame.exe");
    }

    [Fact]
    public void FindCandidates_MissingFolder_ReturnsEmpty()
    {
        var candidates = _finder.FindCandidates(Path.Combine(_tempRoot, "DoesNotExist"));

        candidates.Should().BeEmpty();
    }

    [Fact]
    public void FindCandidates_ExcludesBugSplatReporter()
    {
        // Arrange — Scrap Mechanic: краш-репортер BugSplat (BsSndRpt64.exe)
        // лежит рядом с игрой и раньше попадал в кандидаты.
        var gameFolder = Path.Combine(_tempRoot, "Scrap Mechanic");
        Directory.CreateDirectory(gameFolder);
        Touch(Path.Combine(gameFolder, "ScrapMechanic.exe"));
        Touch(Path.Combine(gameFolder, "BsSndRpt64.exe"));

        // Act
        var candidates = _finder.FindCandidates(gameFolder);

        // Assert
        candidates.Should().ContainSingle();
        Path.GetFileName(candidates[0]).Should().Be("ScrapMechanic.exe");
    }

    [Fact]
    public void FindCandidates_RanksGameExeFirstWhenFolderNameHasSpaces()
    {
        // Arrange — имя папки с пробелом, exe без пробела; плюс мусорный exe
        // с алфавитно «меньшим» именем, который раньше оказывался первым.
        var gameFolder = Path.Combine(_tempRoot, "Scrap Mechanic");
        Directory.CreateDirectory(gameFolder);
        Touch(Path.Combine(gameFolder, "ScrapMechanic.exe"));
        Touch(Path.Combine(gameFolder, "AAAHelper.exe"));

        // Act
        var candidates = _finder.FindCandidates(gameFolder);

        // Assert
        Path.GetFileName(candidates[0]).Should().Be("ScrapMechanic.exe");
    }

    private static void Touch(string path) => File.WriteAllText(path, string.Empty);

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
