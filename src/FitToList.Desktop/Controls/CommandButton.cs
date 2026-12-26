using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FitToList.Desktop.Controls;

/// <summary>A toolbar button: a line icon and a word. Its look is in Resources/Toolbar.xaml.</summary>
public sealed class CommandButton : Button
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(Geometry), typeof(CommandButton));

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(CommandButton));

    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius), typeof(CornerRadius), typeof(CommandButton), new PropertyMetadata(new CornerRadius(6)));

    /// <summary>Drawn as lines on a 24 × 24 grid. Null for a word alone.</summary>
    public Geometry? Icon
    {
        get => (Geometry?)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>Null for an icon alone; then set AutomationProperties.Name.</summary>
    public string? Text
    {
        get => (string?)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public CornerRadius CornerRadius
    {
        get => (CornerRadius)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }
}
