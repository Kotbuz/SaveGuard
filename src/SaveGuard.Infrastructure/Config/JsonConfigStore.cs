using System.Text.Json;
using System.Text.Json.Serialization;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.Infrastructure.Config;

/// <summary>
/// JSON-хранилище настроек приложения.
/// </summary>
public sealed class JsonConfigStore : IConfigStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IAppPaths _paths;

    public JsonConfigStore(IAppPaths paths)
    {
        _paths = paths;
    }

    public AppSettings Load()
    {
        if (!File.Exists(_paths.ConfigFilePath))
        {
            return CreateDefault();
        }

        try
        {
            var json = File.ReadAllText(_paths.ConfigFilePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
            return settings ?? CreateDefault();
        }
        catch (JsonException)
        {
            // Повреждённый конфиг — возвращаем значения по умолчанию.
            // TODO: при необходимости сохранить повреждённый файл как config.bad.json.
            return CreateDefault();
        }
    }

    internal AppSettings LoadStrict()
    {
        try
        {
            using var stream = File.OpenRead(_paths.ConfigFilePath);
            return JsonSerializer.Deserialize<AppSettings>(stream, SerializerOptions)
                ?? throw new JsonException("config.json");
        }
        catch (FileNotFoundException) { return CreateDefault(); }
    }

    public void Save(AppSettings settings)
    {
        _paths.EnsureCreated();
        WriteConfig(settings);
    }

    internal void WriteConfig(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, SerializerOptions);
        var tempPath = _paths.ConfigFilePath + ".tmp";

        // Атомарная запись: сначала во временный файл, затем замена.
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _paths.ConfigFilePath, overwrite: true);
    }

    private AppSettings CreateDefault() => new()
    {
        BackupRootFolder = _paths.BackupsFolder,
    };
}
