using FitToList.Core.Files;

namespace FitToList.Core.Tests;

public class OutputFileNamesTests
{
    [Theory]
    [InlineData("vase.jpg", "vase.jpg")]
    [InlineData("  vase  ", "vase.jpg")]
    [InlineData("vase.", "vase.jpg")]
    [InlineData("vase v1.2", "vase v1.2.jpg")] // not an extension we can save as
    [InlineData("vase.png", "vase.png")]
    [InlineData("vase.heic", "vase.jpg")]
    public void Complete_AddsAnExtensionWhenNeeded(string typed, string expected) =>
        Assert.Equal(expected, OutputFileNames.Complete(typed, "original.jpg"));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".jpg")]
    [InlineData("..")]
    [InlineData("a/b.jpg")]
    [InlineData(@"..\a.jpg")]
    [InlineData("what?.jpg")]
    public void Complete_RejectsImpossibleNames(string typed) =>
        Assert.Null(OutputFileNames.Complete(typed, "original.jpg"));

    [Fact]
    public void FirstFree_NumbersFromTwo()
    {
        var taken = new HashSet<string> { Path.Combine("out", "a.jpg"), Path.Combine("out", "a (2).jpg") };

        Assert.Equal("a (3).jpg", OutputFileNames.FirstFree("out", "a.jpg", taken.Contains));
        Assert.Equal("b.jpg", OutputFileNames.FirstFree("out", "b.jpg", taken.Contains));
    }

    [Fact]
    public void IsSameFolder_IgnoresCaseAndTrailingSeparator()
    {
        var folder = Path.Combine(Path.GetTempPath(), "Photos");

        Assert.True(OutputFileNames.IsSameFolder(folder, folder.ToUpperInvariant() + Path.DirectorySeparatorChar));
        Assert.False(OutputFileNames.IsSameFolder(folder, Path.Combine(folder, "Processed")));
    }
}
