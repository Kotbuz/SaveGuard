using FluentAssertions;
using SaveGuard.Platform.Windows.Steam;
using Xunit;

namespace SaveGuard.Tests.Steam;

public sealed class SteamLibraryScannerTests : IDisposable
{
    private readonly string _tempRoot;

    public SteamLibraryScannerTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "SaveGuardSteamTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    [Fact]
    public void FindLibraryFolders_ReadsPathsFromVdf()
    {
        // Arrange: создаём структуру Steam\steamapps\libraryfolders.vdf.
        var steamApps = Path.Combine(_tempRoot, "steamapps");
        Directory.CreateDirectory(steamApps);
        File.WriteAllText(
            Path.Combine(steamApps, "libraryfolders.vdf"),
            """
            "libraryfolders"
            {
                "0"
                {
                    "path"  "C:\\Steam"
                }
                "1"
                {
                    "path"  "D:\\SteamLibrary"
                }
            }
            """);

        // Act
        var libraries = SteamLibraryScanner.FindLibraryFolders(_tempRoot);

        // Assert
        libraries.Should().Contain("D:\\SteamLibrary");
        libraries.Should().Contain(_tempRoot); // корневая библиотека всегда включена
    }

    [Fact]
    public void ReadGamesFromLibrary_ParsesManifest()
    {
        // Arrange: библиотека с одним установленным appmanifest.
        var common = Path.Combine(_tempRoot, "steamapps", "common");
        Directory.CreateDirectory(common);
        File.WriteAllText(
            Path.Combine(_tempRoot, "steamapps", "appmanifest_440.acf"),
            """
            "AppState"
            {
                "appid"        "440"
                "name"         "Team Fortress 2"
                "installdir"   "Team Fortress 2"
            }
            """);

        // Act
        var games = SteamLibraryScanner.ReadGamesFromLibrary(_tempRoot);

        // Assert
        games.Should().HaveCount(1);
        var game = games[0];
        game.AppId.Should().Be("440");
        game.Name.Should().Be("Team Fortress 2");
        game.InstallFolder.Should().Be(Path.Combine(common, "Team Fortress 2"));
    }

    [Fact]
    public void ReadGamesFromLibrary_MissingSteamApps_ReturnsEmpty()
    {
        var games = SteamLibraryScanner.ReadGamesFromLibrary(_tempRoot);

        games.Should().BeEmpty();
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
