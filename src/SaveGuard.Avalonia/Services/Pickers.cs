using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SaveGuard.Desktop.Services;

internal static class Pickers
{
    private static FilePickerFileType Zip => new("ZIP") { Patterns = ["*.zip"] };

    public static async Task<string?> Folder(Window owner, string title)
    {
        var items = await owner.StorageProvider.OpenFolderPickerAsync(new() { Title = Strings.Get(title) });
        using var item = items.FirstOrDefault();
        return item?.TryGetLocalPath();
    }

    public static async Task<string?> Open(Window owner, string title, string? folder = null, bool zip = false)
    {
        var provider = owner.StorageProvider;
        using var start = string.IsNullOrEmpty(folder) || !Path.IsPathFullyQualified(folder)
            ? null : await provider.TryGetFolderFromPathAsync(new Uri(folder));
        var items = await provider.OpenFilePickerAsync(new()
        {
            Title = Strings.Get(title), SuggestedStartLocation = start,
            FileTypeFilter = zip ? [Zip] : null
        });
        using var item = items.FirstOrDefault();
        return item?.TryGetLocalPath();
    }

    public static async Task<string?> Export(Window owner)
    {
        using var file = await owner.StorageProvider.SaveFilePickerAsync(new()
        {
            Title = Strings.Get("ExportProfilesTitle"), FileTypeChoices = [Zip],
            DefaultExtension = "zip", SuggestedFileName = $"SaveGuard-{DateTime.Now:yyyy-MM-dd}.zip",
            ShowOverwritePrompt = true
        });
        return file?.TryGetLocalPath();
    }
}
