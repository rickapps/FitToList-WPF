using FitToList.Core.Imaging;
using FitToList.Core.Settings;

namespace FitToList.Core.Tests;

public sealed class CopyDescriptionTests
{
    private static CopyDescription Describe(
        int width, int height, ImageQuality imageQuality = ImageQuality.Websites, CopyEstimate? estimate = null,
        string name = "a.jpg", bool failed = false) =>
        CopyDescription.Describe(name, width, height, imageQuality, 800, 600, estimate, failed);

    private static CopyEstimate File(long kilobytes, bool unchanged = false, bool losesAnimation = false) =>
        new(1, 1, kilobytes * 1024, unchanged, losesAnimation);

    [Fact]
    public void MadeSmaller() => Assert.Equal(
        new CopyDescription(
            "Your copy: 800 × 600 · about 110 KB", "Made smaller to fit 800 × 600 for the web", null, UploadSpeed.Quick),
        Describe(4032, 3024, estimate: File(110)));

    [Fact]
    public void UprightPhoto_ShowsTheLimitUpright() =>
        Assert.Equal("Made smaller to fit 600 × 800 for the web", Describe(3024, 4032).Reason);

    [Fact]
    public void AlreadyFits() =>
        Assert.Equal("Already fits within 800 × 600, so it is kept at this size", Describe(640, 480, estimate: File(70)).Reason);

    [Fact]
    public void BigFineDetails_IsSlow()
    {
        var copy = Describe(4032, 3024, ImageQuality.FineDetails, File(4300));

        Assert.StartsWith("Your copy: 4032 × 3024 · about 4", copy.Size);
        Assert.Equal(("Full size, for fine details: not made smaller", UploadSpeed.Slow), (copy.Reason, copy.Upload));
    }

    [Fact]
    public void ExactCopy_ShowsItsExactSize()
    {
        var copy = Describe(800, 533, estimate: File(96, unchanged: true));

        Assert.Equal("Your copy: 800 × 533 · 96 KB", copy.Size);
        Assert.Equal("Already fits: the copy will be exactly the same as the original", copy.Reason);
    }

    [Fact]
    public void Heic_IsSavedAsJpeg() =>
        Assert.EndsWith(" · Saved as JPEG, which every website accepts", Describe(4032, 3024, name: "a.HEIC").Reason);

    [Fact]
    public void WorkingOut_ThenFailed()
    {
        Assert.Equal("Your copy: 800 × 600 · working out size…", Describe(4032, 3024).Size);
        Assert.Equal("Your copy: 800 × 600", Describe(4032, 3024, failed: true).Size);
        Assert.Equal(UploadSpeed.Unknown, Describe(4032, 3024).Upload);
    }

    [Theory]
    [InlineData(499, 300, true)]
    [InlineData(300, 500, false)]
    public void SmallPicture_IsWarnedAbout(int width, int height, bool warned) =>
        Assert.Equal(warned, Describe(width, height).Warning is not null);

    [Fact]
    public void AnimationLosingFrames_IsWarnedAbout() => Assert.Equal(
        "Only the first frame of this animation will be kept.",
        Describe(640, 480, estimate: File(40, losesAnimation: true), name: "a.gif").Warning);

    [Theory]
    [InlineData(10, "1 KB")]
    [InlineData(110 * 1024, "110 KB")]
    [InlineData(1024 * 1024 - 1, "1.0 MB")]
    public void FileSizes(long length, string expected) =>
        Assert.Equal(expected.Replace(".", System.Globalization.NumberFormatInfo.CurrentInfo.NumberDecimalSeparator),
            CopyDescription.FileSize(length));
}
