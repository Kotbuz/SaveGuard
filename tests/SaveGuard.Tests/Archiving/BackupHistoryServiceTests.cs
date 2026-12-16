using Microsoft.Extensions.Logging.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Archiving;
using SaveGuard.Infrastructure.Config;

namespace SaveGuard.Tests.Archiving;

public class BackupHistoryServiceTests : IDisposable
{
    private readonly AppPaths _paths = new(Directory.CreateTempSubdirectory("SaveGuard-History-").FullName);
    private readonly GameProfile _game = new() { Name = "Game" };
    private BackupHistoryService History => new(_paths, NullLogger<BackupHistoryService>.Instance);

    [Fact]
    public void ReadsCurrentMetadataAndOrdersValidEntries()
    {
        Assert.Empty(History.GetHistory(_game));
        var folder = Directory.CreateDirectory(_paths.GetGameBackupsFolder(_game.Id)).FullName;
        var created = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var name = BackupArchiveNaming.BuildArchiveFileName(created, BackupReason.Manual);
        var quick = Path.Combine(folder, "quick.zip");
        File.WriteAllBytes(Path.Combine(folder, name), [1, 2]);
        File.WriteAllBytes(Path.Combine(folder, "unrelated.zip"), [3]);
        File.WriteAllBytes(quick, [4, 5, 6]);
        File.SetLastWriteTimeUtc(quick, created.AddHours(1));

        var rows = History.GetHistory(_game);
        Assert.Equal(2, rows.Count);
        Assert.True(rows[0].IsQuick);
        Assert.Equal(3, rows[0].SizeBytes);
        Assert.Equal(created.AddHours(1), rows[0].CreatedUtc);
        Assert.Equal(BackupReason.Manual, rows[1].Reason);
        Assert.Equal(2, rows[1].SizeBytes);
        File.WriteAllBytes(quick, [7]);
        Assert.Equal(1, History.GetHistory(_game).Single(row => row.IsQuick).SizeBytes);
    }

    [Fact]
    public void CancelledReadDoesNotAccessDirectory()
    {
        _paths.BeforeAccess = () => throw new InvalidOperationException();
        Assert.Throws<OperationCanceledException>(() => History.GetHistory(_game, new CancellationToken(true)));
    }

    public void Dispose() => Directory.Delete(_paths.RootFolder, recursive: true);
}
