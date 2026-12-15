using FluentAssertions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Config;
using Xunit;

namespace SaveGuard.Tests.Config;

public sealed class JsonConfigStoreTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly AppPaths _paths;
    private readonly JsonConfigStore _store;

    public JsonConfigStoreTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "SaveGuardTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);

        // Подменяем %AppData% через отдельную корневую папку теста.
        _paths = new AppPaths(_tempRoot);
        _store = new JsonConfigStore(_paths);
    }

    [Fact]
    public void Load_WhenFileMissing_ReturnsDefaults()
    {
        var settings = _store.Load();

        settings.SchemaVersion.Should().Be(1);
        settings.BackupRootFolder.Should().Be(_paths.BackupsFolder);
        settings.Games.Should().BeEmpty();
    }

    [Fact]
    public void WindowPlacementSurvivesRestartOnSecondaryMonitor()
    {
        var placement = new WindowPlacement(-1500, 130, 1200, 760, true);
        _store.Save(new AppSettings { MainWindow = placement });
        new JsonConfigStore(_paths).Load().MainWindow.Should().Be(placement);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsValues()
    {
        var original = new AppSettings
        {
            LogLevel = "Debug",
            WatchModeEnabled = true,
            StartInTray = true,
            Games =
            {
                new GameProfile
                {
                    Name = "Test Game",
                    SaveFolder = @"C:\Saves\TestGame",
                    BackupInterval = TimeSpan.FromMinutes(15),
                    MaxBackups = 3,
                },
            },
        };

        _store.Save(original);
        var loaded = _store.Load();

        loaded.LogLevel.Should().Be("Debug");
        loaded.WatchModeEnabled.Should().BeTrue();
        loaded.StartInTray.Should().BeTrue();
        loaded.Games.Should().HaveCount(1);
        loaded.Games[0].Name.Should().Be("Test Game");
        loaded.Games[0].BackupInterval.Should().Be(TimeSpan.FromMinutes(15));
        loaded.Games[0].MaxBackups.Should().Be(3);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
