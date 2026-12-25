using FitToList.Core.Imaging;

namespace FitToList.Core.Tests;

public sealed class PhotoEditsTests
{
    [Fact]
    public void NoEdits_GiveNoOperations() =>
        Assert.Empty(new PhotoEdits(false, false, 0, 0, null).ToOperations());

    [Fact]
    public void Operations_AreFlipsThenRotationThenCrop()
    {
        var crop = new RelativeRect(0.1, 0.2, 0.3, 0.4);

        Assert.Equal(
            [
                new FlipHorizontalOperation(),
                new FlipVerticalOperation(),
                new RotateOperation(92.5),
                new RelativeCropOperation(crop),
            ],
            new PhotoEdits(true, true, 90, 2.5, crop).ToOperations());
    }
}
