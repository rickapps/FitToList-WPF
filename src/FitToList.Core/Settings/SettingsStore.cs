using System.Text.Json;
using System.Text.Json.Serialization;

namespace FitToList.Core.Settings;

/// <summary>Loads and saves <see cref="AppSettings"/> as JSON in %LocalAppData%\FitToList.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public SettingsStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FitToList",
            "settings.json"))
    {
    }

    public SettingsStore(string filePath) => FilePath = filePath;

    public string FilePath { get; }

    /// <summary>Returns saved settings, or defaults if there are none or the file is unreadable.</summary>
    public AppSettings Load()
    {
        if (!File.Exists(FilePath))
        {
            return new AppSettings();
        }

        try
        {
            using var stream = File.OpenRead(FilePath);
            return JsonSerializer.Deserialize<AppSettings>(stream, JsonOptions) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        using var stream = File.Create(FilePath);
        JsonSerializer.Serialize(stream, settings, JsonOptions);
    }
}
