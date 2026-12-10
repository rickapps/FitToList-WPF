using FitToList.Core.Settings;

namespace FitToList.Desktop.ViewModels;

/// <summary>An option for a ComboBox: the value and the text shown for it.</summary>
public sealed record Choice<T>(T Value, string Text)
{
    /// <summary>Read by screen readers and UI Automation.</summary>
    public override string ToString() => Text;
}

public static class PurposeChoices
{
    public static IReadOnlyList<Choice<PicturePurpose>> All { get; } =
    [
        new(PicturePurpose.Email, "Emails and text messages"),
        new(PicturePurpose.Web, "Listing sites and other web pages"),
        new(PicturePurpose.Best, "Best quality, to show fine detail"),
    ];

    public static string TextFor(PicturePurpose purpose) => All.First(c => c.Value == purpose).Text;
}
