using FitToList.Core.Settings;

namespace FitToList.Core.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"fittolist-{Guid.NewGuid():N}");

    public SettingsStoreTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private SettingsStore Store() => new(Path.Combine(_folder, "settings.json"));

    [Fact]
    public void NoFile_GivesDefaults()
    {
        var settings = Store().Load();

        Assert.Equal((1600, 1200, ImageQuality.Websites), (settings.MaxWidth, settings.MaxHeight, settings.ImageQuality));
    }

    [Fact]
    public void SavedSettings_ComeBack()
    {
        var settings = new AppSettings { ImageQuality = ImageQuality.FineDetails, MaxWidth = 1000, ShowTip = false };
        Store().Save(settings);

        Assert.Equal(settings, Store().Load());
    }

    /// <summary>Before 2026-12-26 there were three choices, stored as Purpose and BatchPurpose.</summary>
    [Fact]
    public void OlderFile_KeepsTheOtherSettings()
    {
        File.WriteAllText(
            Path.Combine(_folder, "settings.json"),
            """{ "SourceFolder": "C:\\Photos", "Purpose": "Email", "BatchPurpose": "Email", "MaxWidth": 1200, "MaxHeight": 600 }""");

        var settings = Store().Load();

        Assert.Equal(("C:\\Photos", 1200, 600), (settings.SourceFolder, settings.MaxWidth, settings.MaxHeight));
        Assert.Equal(ImageQuality.Websites, settings.ImageQuality);
    }
}
