using FluentAssertions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Archiving;
using Xunit;

namespace SaveGuard.Tests.Archiving;

public sealed class SaveFileCollectorTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _savesFolder;

    public SaveFileCollectorTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "SaveGuardCollectorTests", Guid.NewGuid().ToString("N"));
        _savesFolder = Path.Combine(_tempRoot, "saves");
        Directory.CreateDirectory(_savesFolder);
    }

    [Fact]
    public void CollectFiles_WholeFolder_ReturnsAllFilesRecursively()
    {
        var game = NewGame(SaveSelectionMode.WholeFolder);
        File.WriteAllText(Path.Combine(_savesFolder, "a.sav"), "a");
        Directory.CreateDirectory(Path.Combine(_savesFolder, "sub"));
        File.WriteAllText(Path.Combine(_savesFolder, "sub", "b.dat"), "b");

        var files = SaveFileCollector.CollectFiles(game);

        files.Should().HaveCount(2);
    }

    [Fact]
    public void CollectFiles_FilterMode_ReturnsOnlyMatches()
    {
        var game = NewGame(SaveSelectionMode.Filter);
        game.FileFilter = "*.sav";
        File.WriteAllText(Path.Combine(_savesFolder, "a.sav"), "a");
        File.WriteAllText(Path.Combine(_savesFolder, "b.txt"), "b");

        var files = SaveFileCollector.CollectFiles(game);

        files.Should().ContainSingle();
        Path.GetFileName(files[0]).Should().Be("a.sav");
    }

    [Fact]
    public void CollectFiles_FilterMode_SupportsMultipleIncludeAndExcludeMasks()
    {
        var game = NewGame(SaveSelectionMode.Filter);
        game.FileFilter = " *.sav ; *.dat ";
        game.FileExcludeFilter = "autosave*; TEMP*";
        Directory.CreateDirectory(Path.Combine(_savesFolder, "nested"));
        File.WriteAllText(Path.Combine(_savesFolder, "slot.sav"), "save");
        File.WriteAllText(Path.Combine(_savesFolder, "settings.dat"), "settings");
        File.WriteAllText(Path.Combine(_savesFolder, "autosave.sav"), "autosave");
        File.WriteAllText(Path.Combine(_savesFolder, "nested", "temp-old.dat"), "temp");
        File.WriteAllText(Path.Combine(_savesFolder, "notes.txt"), "notes");

        var files = SaveFileCollector.CollectFiles(game)
            .Select(Path.GetFileName)
            .ToArray();

        files.Should().BeEquivalentTo("slot.sav", "settings.dat");
    }

    [Fact]
    public void CollectFiles_SingleFileMode_ReturnsOnlyThatFile()
    {
        var game = NewGame(SaveSelectionMode.SingleFile);
        game.SingleFilePath = "slot1.sav";
        File.WriteAllText(Path.Combine(_savesFolder, "slot1.sav"), "a");
        File.WriteAllText(Path.Combine(_savesFolder, "slot2.sav"), "b");

        var files = SaveFileCollector.CollectFiles(game);

        files.Should().ContainSingle();
        Path.GetFileName(files[0]).Should().Be("slot1.sav");
    }

    [Fact]
    public void CollectFiles_LatestFileMode_ReturnsMostRecentlyModified()
    {
        var game = NewGame(SaveSelectionMode.LatestFile);
        var older = Path.Combine(_savesFolder, "old.sav");
        var newer = Path.Combine(_savesFolder, "new.sav");
        File.WriteAllText(older, "old");
        File.WriteAllText(newer, "new");
        File.SetLastWriteTimeUtc(older, DateTime.UtcNow.AddHours(-2));
        File.SetLastWriteTimeUtc(newer, DateTime.UtcNow);

        var files = SaveFileCollector.CollectFiles(game);

        files.Should().ContainSingle();
        Path.GetFileName(files[0]).Should().Be("new.sav");
    }

    [Fact]
    public void ComputeSignature_ChangesWhenContentChanges()
    {
        var game = NewGame(SaveSelectionMode.WholeFolder);
        File.WriteAllText(Path.Combine(_savesFolder, "a.sav"), "one");

        var first = SaveFileCollector.ComputeSignature(game);
        File.WriteAllText(Path.Combine(_savesFolder, "a.sav"), "much longer content");
        var second = SaveFileCollector.ComputeSignature(game);

        first.Should().NotBe(second);
    }

    [Fact]
    public void ComputeSignature_StableWhenNothingChanges()
    {
        var game = NewGame(SaveSelectionMode.WholeFolder);
        File.WriteAllText(Path.Combine(_savesFolder, "a.sav"), "one");

        var first = SaveFileCollector.ComputeSignature(game);
        var second = SaveFileCollector.ComputeSignature(game);

        first.Should().Be(second);
    }

    [Fact]
    public void ComputeSignature_EmptyFolder_ReturnsEmptyMarker()
    {
        var game = NewGame(SaveSelectionMode.WholeFolder);

        SaveFileCollector.ComputeSignature(game).Should().Be("empty");
    }

    [Fact]
    public void CollectFiles_MissingFolder_ReturnsEmpty()
    {
        var game = NewGame(SaveSelectionMode.WholeFolder);
        game.SaveFolder = Path.Combine(_tempRoot, "does-not-exist");

        SaveFileCollector.CollectFiles(game).Should().BeEmpty();
    }

    private GameProfile NewGame(SaveSelectionMode mode) => new()
    {
        Name = "Test Game",
        SaveFolder = _savesFolder,
        SelectionMode = mode,
    };

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
