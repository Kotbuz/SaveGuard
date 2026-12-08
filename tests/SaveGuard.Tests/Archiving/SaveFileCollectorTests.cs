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
    public void CollectFiles_NoFilter_ReturnsAllFilesRecursively()
    {
        var game = NewGame();
        File.WriteAllText(Path.Combine(_savesFolder, "a.sav"), "a");
        Directory.CreateDirectory(Path.Combine(_savesFolder, "sub"));
        File.WriteAllText(Path.Combine(_savesFolder, "sub", "b.dat"), "b");

        var files = SaveFileCollector.CollectFiles(game);

        files.Should().HaveCount(2);
    }

    [Fact]
    public void CollectFiles_WithFilter_ReturnsOnlyMatches()
    {
        var game = NewGame();
        game.FileFilter = "*.sav";
        File.WriteAllText(Path.Combine(_savesFolder, "a.sav"), "a");
        File.WriteAllText(Path.Combine(_savesFolder, "b.txt"), "b");

        var files = SaveFileCollector.CollectFiles(game);

        files.Should().ContainSingle();
        Path.GetFileName(files[0]).Should().Be("a.sav");
    }

    [Fact]
    public void ComputeSignature_ChangesWhenContentChanges()
    {
        var game = NewGame();
        File.WriteAllText(Path.Combine(_savesFolder, "a.sav"), "one");

        var first = SaveFileCollector.ComputeSignature(game);
        File.WriteAllText(Path.Combine(_savesFolder, "a.sav"), "much longer content");
        var second = SaveFileCollector.ComputeSignature(game);

        first.Should().NotBe(second);
    }

    [Fact]
    public void ComputeSignature_StableWhenNothingChanges()
    {
        var game = NewGame();
        File.WriteAllText(Path.Combine(_savesFolder, "a.sav"), "one");

        var first = SaveFileCollector.ComputeSignature(game);
        var second = SaveFileCollector.ComputeSignature(game);

        first.Should().Be(second);
    }

    [Fact]
    public void ComputeSignature_EmptyFolder_ReturnsEmptyMarker()
    {
        var game = NewGame();

        SaveFileCollector.ComputeSignature(game).Should().Be("empty");
    }

    [Fact]
    public void CollectFiles_MissingFolder_ReturnsEmpty()
    {
        var game = NewGame();
        game.SaveFolder = Path.Combine(_tempRoot, "does-not-exist");

        SaveFileCollector.CollectFiles(game).Should().BeEmpty();
    }

    private GameProfile NewGame() => new()
    {
        Name = "Test Game",
        SaveFolder = _savesFolder,
    };

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
