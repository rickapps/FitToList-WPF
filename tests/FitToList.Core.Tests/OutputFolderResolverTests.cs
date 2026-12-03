using FitToList.Core.Files;
using FitToList.Core.Settings;

namespace FitToList.Core.Tests;

public class OutputFolderResolverTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "fittolist-tests");
    private static readonly string Desktop = Path.Combine(Root, "Desktop");
    private static readonly string Pictures = Path.Combine(Root, "Pictures");
    private static readonly string Source = Path.Combine(Root, "Photos");

    private static readonly string DesktopOutput = Path.Combine(Desktop, OutputFolderResolver.DefaultFolderName);
    private static readonly string PicturesOutput = Path.Combine(Pictures, OutputFolderResolver.DefaultFolderName);
    private static readonly string ProcessedOutput = Path.Combine(Source, OutputFolderResolver.ProcessedSubfolderName);

    private static OutputFolderResolver CreateResolver(params string[] writableFolders) =>
        new(folder => writableFolders.Contains(folder), Desktop, Pictures);

    [Fact]
    public void Desktop_IsTheDefault()
    {
        var resolver = CreateResolver(DesktopOutput, PicturesOutput);

        Assert.Equal(DesktopOutput, resolver.Resolve(new AppSettings(), Source));
    }

    [Fact]
    public void ProcessedSubfolder_IsUsedWhenWritable()
    {
        var resolver = CreateResolver(ProcessedOutput, DesktopOutput);
        var settings = new AppSettings { OutputFolderKind = OutputFolderKind.ProcessedSubfolder };

        Assert.Equal(ProcessedOutput, resolver.Resolve(settings, Source));
    }

    [Fact]
    public void ReadOnlySource_FallsBackToDesktop()
    {
        // e.g. originals on a CD or a locked memory card
        var resolver = CreateResolver(DesktopOutput);
        var settings = new AppSettings { OutputFolderKind = OutputFolderKind.ProcessedSubfolder };

        Assert.Equal(DesktopOutput, resolver.Resolve(settings, Source));
    }

    [Fact]
    public void UnwritableDesktop_FallsBackToPictures()
    {
        var resolver = CreateResolver(PicturesOutput);
        var settings = new AppSettings { OutputFolderKind = OutputFolderKind.Custom, CustomOutputFolder = @"Z:\nowhere" };

        Assert.Equal(PicturesOutput, resolver.Resolve(settings, Source));
    }

    [Fact]
    public void NothingWritable_Throws()
    {
        var resolver = CreateResolver();

        Assert.Throws<IOException>(() => resolver.Resolve(new AppSettings(), Source));
    }
}
