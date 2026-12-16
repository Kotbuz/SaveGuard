using SaveGuard.Core.Models;

namespace SaveGuard.Desktop.Services;

public sealed record FilePreview(string Name, string Length, string Modified);

public sealed record BackupRow(BackupEntry Entry)
{
    public string Timestamp => Entry.CreatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");
    public string Type => Strings.Get(Entry.Reason.ToString());
    public string Length => Format(Entry.SizeBytes);
    public string File => Path.GetFileName(Entry.ArchivePath);
    public string Label => $"{Timestamp} · {Type}";

    private static readonly string[] EnglishUnits = ["B", "KB", "MB", "GB", "TB"];
    private static readonly string[] RussianUnits = ["Б", "КБ", "МБ", "ГБ", "ТБ"];

    public static string Format(long bytes)
    {
        string[] units = Strings.English ? EnglishUnits : RussianUnits;
        double value = bytes;
        int i = 0;
        while (value >= 1024 && i < units.Length - 1) { value /= 1024; i++; }
        return $"{value:0.##} {units[i]}";
    }
}
