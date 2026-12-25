namespace FitToList.Core.Imaging;

/// <summary>The edits made to a photo, as they are remembered with its saved copy.</summary>
/// <param name="TurnDegrees">Clockwise quarter turns: 0, 90, 180 or 270.</param>
/// <param name="StraightenDegrees">Fine rotation on top of the quarter turns.</param>
/// <param name="Crop">Drawn on the picture as shown, i.e. after the flips and rotation; null for none.</param>
public sealed record PhotoEdits(
    bool IsMirrored, bool IsFlipped, int TurnDegrees, double StraightenDegrees, RelativeRect? Crop)
{
    public static PhotoEdits None { get; } = new(false, false, 0, 0, null);

    /// <summary>
    /// The order here must match the preview's TransformGroup in ImageEditorView.xaml
    /// (flips first, then rotation) so the saved photo looks exactly like the preview.
    /// The crop comes last because the crop rectangle is drawn over that transformed preview.
    /// </summary>
    public IReadOnlyList<ImageOperation> ToOperations()
    {
        var operations = new List<ImageOperation>();
        if (IsMirrored)
        {
            operations.Add(new FlipHorizontalOperation());
        }

        if (IsFlipped)
        {
            operations.Add(new FlipVerticalOperation());
        }

        if (TurnDegrees + StraightenDegrees is var degrees and not 0)
        {
            operations.Add(new RotateOperation(degrees));
        }

        if (Crop is { } crop)
        {
            operations.Add(new RelativeCropOperation(crop));
        }

        return operations;
    }
}
