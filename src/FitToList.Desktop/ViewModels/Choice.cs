namespace FitToList.Desktop.ViewModels;

/// <summary>An option for a ComboBox: the value and the text shown for it.</summary>
public sealed record Choice<T>(T Value, string Text)
{
    /// <summary>Read by screen readers and UI Automation.</summary>
    public override string ToString() => Text;
}
