using System.IO.Compression;
using FluentAssertions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Archiving;
using Xunit;

namespace SaveGuard.Tests.Archiving;

public sealed class BackupArchiveInspectorTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(
        Path.GetTempPath(), "SaveGuardArchiveInspectorTests", Guid.NewGuid().ToString("N"));
    private readonly BackupArchiveInspector _inspector = new();

    [Fact]
    public void GetFiles_ReturnsPathsAndUncompressedSizes()
    {
        var archivePath = CreateArchive("one.zip", new Dictionary<string, string>
        {
            ["slot/save.dat"] = "save-data",
        });

        var files = _inspector.GetFiles(new BackupEntry { ArchivePath = archivePath });

        files.Should().ContainSingle();
        files[0].RelativePath.Should().Be("slot/save.dat");
        files[0].SizeBytes.Should().Be(9);
    }

    [Fact]
    public void Compare_ReturnsAddedRemovedChangedAndUnchangedFiles()
    {
        var previousPath = CreateArchive("previous.zip", new Dictionary<string, string>
        {
            ["same.sav"] = "same",
            ["changed.sav"] = "old",
            ["removed.sav"] = "gone",
        });
        var currentPath = CreateArchive("current.zip", new Dictionary<string, string>
        {
            ["same.sav"] = "same",
            ["changed.sav"] = "new-value",
            ["added.sav"] = "new",
        });

        var changes = _inspector.Compare(
            new BackupEntry { ArchivePath = previousPath },
            new BackupEntry { ArchivePath = currentPath });

        changes.Should().HaveCount(4);
        changes.Should().Contain(change =>
            change.RelativePath == "same.sav" &&
            change.ChangeType == BackupFileChangeType.Unchanged);
        changes.Should().Contain(change =>
            change.RelativePath == "changed.sav" &&
            change.ChangeType == BackupFileChangeType.SizeChanged);
        changes.Should().Contain(change =>
            change.RelativePath == "removed.sav" &&
            change.ChangeType == BackupFileChangeType.Removed);
        changes.Should().Contain(change =>
            change.RelativePath == "added.sav" &&
            change.ChangeType == BackupFileChangeType.Added);
    }

    [Fact]
    public void Compare_RejectsAmbiguousPathsInMemory()
    {
        BackupArchiveFile[] files =
        [
            new() { RelativePath = "Save/Slot.dat" },
            new() { RelativePath = "save/slot.dat" }
        ];

        Action compare = () => Core.ArchiveComparison.Compare([], files);
        compare.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void Compare_ReversingSelectionSwapsSizesAndChangeDirection()
    {
        BackupArchiveFile[] before = [new() { RelativePath = "slot.dat", SizeBytes = 10 }];
        BackupArchiveFile[] after =
        [
            new() { RelativePath = "slot.dat", SizeBytes = 20 },
            new() { RelativePath = "extra.dat", SizeBytes = 5 }
        ];

        var reversed = Core.ArchiveComparison.Compare(after, before);
        reversed[0].ChangeType.Should().Be(BackupFileChangeType.Removed);
        reversed[0].CurrentSizeBytes.Should().BeNull();
        reversed[1].PreviousSizeBytes.Should().Be(20);
        reversed[1].CurrentSizeBytes.Should().Be(10);
    }

    private string CreateArchive(string name, IReadOnlyDictionary<string, string> files)
    {
        Directory.CreateDirectory(_tempRoot);
        var path = Path.Combine(_tempRoot, name);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (relativePath, contents) in files)
        {
            using var writer = new StreamWriter(archive.CreateEntry(relativePath).Open());
            writer.Write(contents);
        }

        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
