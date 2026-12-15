using System.Collections.ObjectModel;
using SaveGuard.Core.Models;

namespace SaveGuard.Desktop.Preview;

// No paths from this session are passed to the operating system.
public sealed record SampleFile(string Name, string Length, string Modified);

public sealed record SampleBackup(DateTime Created, BackupReason Reason, int Size)
{
    public IReadOnlyList<BackupArchiveFile> Files { get; } =
    [
        new() { RelativePath = "profile/settings.dat", SizeBytes = 262144, LastWriteUtc = Created.AddHours(-2).ToUniversalTime() },
        new() { RelativePath = "saves/slot_01.sav", SizeBytes = (Size - 1L) * 1024 * 1024, LastWriteUtc = Created.ToUniversalTime() },
        new() { RelativePath = $"saves/slot_{2 + Size % 2:00}.sav", SizeBytes = 786432, LastWriteUtc = Created.AddMinutes(-2).ToUniversalTime() }
    ];

    public string Timestamp => Created.ToString("dd.MM.yyyy HH:mm:ss");
    public string Type => Strings.Get(Reason.ToString());
    public string Length => $"{Size} {Strings.Get("MB")}";
    public string File => Reason == BackupReason.Quick ? "quick.zip" :
        $"{Created:yyyy-MM-dd_HH-mm-ss}_{Reason.ToString().ToLowerInvariant()}.zip";
}

internal sealed class PreviewSession
{
    public static GameProfile[] Library() =>
    [
        Sample("Stardew Valley", "413150", "StardewValley"),
        Sample("Baldur’s Gate 3", "1086940", "BaldursGate3"),
        Sample("The Witcher 3: Wild Hunt — Complete Edition", "292030", "Witcher3"),
        Sample("Hollow Knight", "367520", "HollowKnight"),
        Sample("Factorio", "427520", "Factorio")
    ];

    private static GameProfile Sample(string name, string appId, string folder) => new()
    {
        Name = name, GameFolder = $@"D:\SteamLibrary\steamapps\common\{folder}",
        ExecutablePath = $@"D:\SteamLibrary\steamapps\common\{folder}\{folder}.exe",
        SaveFolder = $@"C:\Users\Player\Saved Games\{folder}",
        SteamAppId = appId, LaunchViaSteam = true,
        SelectionMode = SaveSelectionMode.WholeFolder
    };

    public ObservableCollection<GameProfile> Games { get; } = new(Library());
    private readonly Dictionary<Guid, ObservableCollection<SampleBackup>> _history = new();

    private (GameProfile Game, SampleBackup[] Backups)[]? _export;

    // Editing replaces profiles and snapshots are immutable within the preview.
    public void Export() => _export = Games.Select(game => (game, History(game).ToArray())).ToArray();

    public bool HasExport => _export != null;

    public void Import()
    {
        if (_export == null) return;
        Games.Clear();
        _history.Clear();
        foreach (var (game, backups) in _export)
        {
            _history[game.Id] = new(backups);
            Games.Add(game);
        }
    }

    public PreviewSession()
    {
        var now = DateTime.Now;
        BackupReason[] reasons = [BackupReason.Auto, BackupReason.Manual, BackupReason.Quick,
            BackupReason.Auto, BackupReason.PreRestore, BackupReason.Auto];
        for (var i = 0; i < Games.Count - 1; i++)
        {
            _history[Games[i].Id] = new(reasons.Take(reasons.Length - i).Select((reason, index) =>
                new SampleBackup(now.AddMinutes(-14 - i * 60 - index * 12), reason, 18 + i * 21 - index)));
        }
    }

    public ObservableCollection<SampleBackup> History(GameProfile game)
    {
        if (!_history.TryGetValue(game.Id, out var rows)) _history[game.Id] = rows = new();
        return rows;
    }

    public SampleBackup AddBackup(GameProfile game, BackupReason reason)
    {
        var rows = History(game);
        if (reason == BackupReason.Quick && rows.FirstOrDefault(b => b.Reason == reason) is { } old)
            rows.Remove(old);
        var created = DateTime.Now;
        if (rows.FirstOrDefault() is { } latest && latest.Created >= created.AddSeconds(-1))
            created = latest.Created.AddSeconds(1);
        var backup = new SampleBackup(created, reason, (rows.FirstOrDefault()?.Size ?? 11) + 1);
        rows.Insert(0, backup);
        return backup;
    }

    public void Remove(GameProfile game)
    {
        Games.Remove(game);
        _history.Remove(game.Id);
    }
}
