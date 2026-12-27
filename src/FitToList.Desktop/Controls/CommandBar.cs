using System.Windows;
using System.Windows.Controls;

namespace FitToList.Desktop.Controls;

/// <summary>
/// Holds the toolbar. When it is too narrow for every button and its word, the less-used buttons
/// (<see cref="CommandButton.CanDropText"/>) show only their icons. If that isn't enough, the tool bar inside moves
/// what doesn't fit to its menu.
/// </summary>
public sealed class CommandBar : DockPanel
{
    /// <summary>Set on the bar, and inherited by the buttons in it.</summary>
    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.RegisterAttached(
        "IsCompact", typeof(bool), typeof(CommandBar),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetIsCompact(DependencyObject element) => (bool)element.GetValue(IsCompactProperty);

    public static void SetIsCompact(DependencyObject element, bool value) => element.SetValue(IsCompactProperty, value);

    /// <summary>The width with every word showing. The words never change, so it is measured once.</summary>
    private double? _fullWidth;

    protected override Size MeasureOverride(Size constraint)
    {
        _fullWidth ??= base.MeasureOverride(new Size(double.PositiveInfinity, constraint.Height)).Width;
        SetIsCompact(this, constraint.Width < _fullWidth);
        return base.MeasureOverride(constraint);
    }
}
