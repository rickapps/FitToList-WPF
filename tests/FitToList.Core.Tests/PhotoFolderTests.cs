using FitToList.Core.Files;

namespace FitToList.Core.Tests;

public sealed class PhotoFolderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"fittolist-{Guid.NewGuid():N}");

    public PhotoFolderTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void EnumerateImages_ReturnsSupportedFilesSortedByName()
    {
        foreach (var name in new[] { "b.JPG", "a.heic", "notes.txt", "c.png", "d.jpeg" })
        {
            File.WriteAllText(Path.Combine(_folder, name), "");
        }

        var names = PhotoFolder.EnumerateImages(_folder).Select(Path.GetFileName);

        Assert.Equal(["a.heic", "b.JPG", "c.png", "d.jpeg"], names);
    }

    [Fact]
    public void EnumerateImages_EmptyFolder_ReturnsNothing()
    {
        Assert.Empty(PhotoFolder.EnumerateImages(_folder));
    }
}
