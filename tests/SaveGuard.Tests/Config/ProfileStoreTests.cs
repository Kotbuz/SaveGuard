using System.IO.Compression;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Archiving;
using SaveGuard.Infrastructure.Config;
using Xunit;

namespace SaveGuard.Tests.Config;

public sealed class ProfileStoreTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("SaveGuard-").FullName;
    private AppPaths Paths => new(Path.Combine(_root, "data"));
    private readonly GameProfile _game = new() { Name = "Game" };

    [Fact]
    public void Open_PreservesInitialConfigAndExcludesSecondWriter()
    {
        var paths = Paths;
        var custom = Path.Combine(_root, "other");
        new JsonConfigStore(paths).Save(new AppSettings { BackupRootFolder = custom });
        var initial = File.ReadAllBytes(paths.ConfigFilePath);
        var original = Path.Combine(paths.BackupsFolder, "unrelated.txt");
        File.WriteAllText(original, "untouched");
        using (var store = new ProfileStore(Paths, false))
        {
            Assert.Equal(custom, store.Paths.BackupsFolder);
            Assert.Throws<IOException>(() => new ProfileStore(Paths, false));
            store.Save(store.Settings.WithGames([_game]));
        }

        using var reopened = new ProfileStore(Paths, false);
        Assert.Equal(_game.Id, Assert.Single(reopened.Settings.Games).Id);
        Assert.Equal(initial, File.ReadAllBytes(Path.Combine(paths.RootFolder, "config.pre-avalonia.json")));
        Assert.Equal("untouched", File.ReadAllText(original));
    }

    [Fact]
    public void Open_InvalidJsonDoesNotOverwriteProfileOrLeakLock()
    {
        Paths.EnsureCreated();
        File.WriteAllText(Paths.ConfigFilePath, "{");
        Assert.ThrowsAny<JsonException>(() => new ProfileStore(Paths, false));
        Assert.Equal("{", File.ReadAllText(Paths.ConfigFilePath));
        using var lease = new DataDirectoryLease(Paths, false);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangeFolder_MovesOnlyArchivesAndRollsBackOnWriteFailure(bool fail)
    {
        using var store = new ProfileStore(Paths, false);
        var folder = Directory.CreateDirectory(store.Paths.GetGameBackupsFolder(_game.Id)).FullName;
        var source = Path.Combine(folder, "quick.zip");
        File.WriteAllText(source, "original");
        File.WriteAllText(Path.Combine(folder, "other.txt"), "keep");
        var next = store.Settings.WithGames([_game]);
        next.BackupRootFolder = Path.Combine(_root, "target");
        var target = Path.Combine(next.BackupRootFolder, _game.Id.ToString("N"), "quick.zip");
        if (fail)
        {
            Directory.CreateDirectory(Paths.ConfigFilePath + ".tmp");
            Assert.ThrowsAny<UnauthorizedAccessException>(() => store.Save(next));
        }
        else store.Save(next);

        Assert.Equal("original", File.ReadAllText(fail ? source : target));
        Assert.False(File.Exists(fail ? target : source));
        Assert.True(File.Exists(Path.Combine(folder, "other.txt")));
        Assert.Equal(fail ? Paths.BackupsFolder : next.BackupRootFolder, store.Paths.BackupsFolder);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Import_ReplacesExistingArchiveOnlyIfProfileIsSaved(bool fail)
    {
        using var store = new ProfileStore(Paths, false);
        var folder = Directory.CreateDirectory(store.Paths.GetGameBackupsFolder(_game.Id)).FullName;
        var zip = Path.Combine(folder, "quick.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(archive.CreateEntry("save.dat").Open()))
            writer.Write("incoming");
        var incoming = File.ReadAllBytes(zip);
        var package = Path.Combine(_root, "export.zip");
        new BackupTransferService(store.Paths, NullLogger<BackupTransferService>.Instance).Export(package, [_game]);
        byte[] previous = [1, 2, 3];
        File.WriteAllBytes(zip, previous);
        void Import() => store.Import(package, store.Settings.WithGames([_game]),
            new Dictionary<Guid, Guid> { [_game.Id] = _game.Id });
        if (fail)
        {
            Directory.CreateDirectory(Paths.ConfigFilePath + ".tmp");
            Assert.ThrowsAny<UnauthorizedAccessException>(Import);
        }
        else Import();
        Assert.Equal(fail ? previous : incoming, File.ReadAllBytes(zip));
        Assert.Equal(!fail, File.Exists(Paths.ConfigFilePath));
    }

    [Fact]
    public void SavePlacement_DoesNotAccessOfflineBackupLocation()
    {
        var path = Path.Combine(_root, "unavailable");
        Paths.EnsureCreated();
        File.WriteAllText(path, "not a directory");
        new JsonConfigStore(Paths).Save(new AppSettings { BackupRootFolder = path, Games = [_game] });
        var placement = new WindowPlacement(20, 50, 900, 600, true);
        using (var store = new ProfileStore(Paths, false))
            store.SavePlacement(placement);

        using var reopened = new ProfileStore(Paths, false);
        Assert.Equal(placement, reopened.Settings.MainWindow);
        Assert.Equal(path, reopened.Settings.BackupRootFolder);
        Assert.Equal(_game.Id, Assert.Single(reopened.Settings.Games).Id);
        Assert.Equal("not a directory", File.ReadAllText(path));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
