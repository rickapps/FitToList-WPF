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

    public static readonly DependencyProperty CanDropTextProperty = DependencyProperty.Register(
        nameof(CanDropText), typeof(bool), typeof(CommandButton));

    /// <summary>Whether the word is left out when the <see cref="CommandBar"/> is short of room. Its tooltip must then say it.</summary>
    public bool CanDropText
    {
        get => (bool)GetValue(CanDropTextProperty);
        set => SetValue(CanDropTextProperty, value);
    }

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

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        // The template has just shown or hidden the word. The tool bar moves buttons to and from its menu while it
        // is measuring, so everything around the word has to be measured again at once, or it uses the old width.
        if (CanDropText && (e.Property == CommandBar.IsCompactProperty || e.Property == ToolBar.IsOverflowItemProperty))
        {
            for (var element = GetTemplateChild("Label") as UIElement; element is not null;
                 element = element == this ? null : VisualTreeHelper.GetParent(element) as UIElement)
            {
                element.InvalidateMeasure();
            }
        }
    }
}
