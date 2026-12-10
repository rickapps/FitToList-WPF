using FitToList.Core.Files;
using FitToList.Core.Settings;

namespace FitToList.Core.Tests;

public sealed class OutputFolderResolverTests : IDisposable
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), $"fittolist-{Guid.NewGuid():N}");
    private static readonly string Desktop = Path.Combine(Root, "Desktop");
    private static readonly string Source = Path.Combine(Root, "Photos");
    private static readonly string DesktopOutput = Path.Combine(Desktop, OutputFolderResolver.DefaultFolderName);

    private readonly OutputFolderResolver _resolver = new(desktopFolder: Desktop);

    public OutputFolderResolverTests() => Directory.CreateDirectory(Root);

    public void Dispose() => Directory.Delete(Root, recursive: true);

    [Fact]
    public void Desktop_IsTheDefault() =>
        Assert.Equal(DesktopOutput, _resolver.Preferred(new AppSettings(), Source));

    [Fact]
    public void ProcessedSubfolder_IsInsideTheSource() =>
        Assert.Equal(
            Path.Combine(Source, OutputFolderResolver.ProcessedSubfolderName),
            _resolver.Preferred(new AppSettings { OutputFolderKind = OutputFolderKind.ProcessedSubfolder }, Source));

    [Theory]
    [InlineData("/pictures", "/pictures")]
    [InlineData(" ", null)] // nothing chosen yet: the desktop folder
    public void Custom_IsTheChosenFolder(string custom, string? expected) =>
        Assert.Equal(
            expected ?? DesktopOutput,
            _resolver.Preferred(
                new AppSettings { OutputFolderKind = OutputFolderKind.Custom, CustomOutputFolder = custom }, Source));

    [Fact]
    public void Preferred_DoesNotCreateTheFolder()
    {
        _resolver.Preferred(new AppSettings(), Source);

        Assert.False(Directory.Exists(DesktopOutput));
    }

    [Fact]
    public void CanSaveTo_CreatesTheFolderAndLeavesNothingInIt()
    {
        Assert.True(_resolver.CanSaveTo(DesktopOutput));
        Assert.Empty(Directory.EnumerateFileSystemEntries(DesktopOutput));
    }

    [Fact]
    public void CanSaveTo_IsFalseWhenTheFolderCannotBeCreated()
    {
        var file = Path.Combine(Root, "file");
        File.WriteAllText(file, "");

        Assert.False(_resolver.CanSaveTo(Path.Combine(file, "folder")));
    }
}
