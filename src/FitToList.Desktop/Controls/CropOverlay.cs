using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace FitToList.Desktop.Controls;

/// <summary>
/// The crop rectangle, drawn over the picture (replaces the legacy CCropperView mouse tracking).
/// Lay it out exactly over the displayed picture. Drag to draw a rectangle, drag its edges or corners
/// to resize it, drag inside it to move it; a click outside removes it. A double-click runs
/// <see cref="DoubleClickCommand"/> (crop + save + next).
/// </summary>
/// <remarks>
/// <see cref="Selection"/> is stored as fractions of the picture (0–1), so the rectangle keeps its
/// place when the window is resized and keeps the same size on the next photo of the same size.
/// <see cref="Rect.Empty"/> means no rectangle.
/// </remarks>
public sealed class CropOverlay : FrameworkElement
{
    public static readonly DependencyProperty SelectionProperty = DependencyProperty.Register(
        nameof(Selection),
        typeof(Rect),
        typeof(CropOverlay),
        new FrameworkPropertyMetadata(
            Rect.Empty,
            FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty DoubleClickCommandProperty = DependencyProperty.Register(
        nameof(DoubleClickCommand), typeof(ICommand), typeof(CropOverlay));

    /// <summary>Grab distance around edges and corners, in device-independent pixels.</summary>
    private const double Grip = 6;

    /// <summary>Rectangles smaller than this (on screen) when the mouse is released are dropped.</summary>
    private const double MinSize = 8;

    private static readonly Brush Shade = Freeze(new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)));
    private static readonly Pen OuterPen = Freeze(new Pen(Brushes.Black, 3));
    private static readonly Pen InnerPen = Freeze(new Pen(Brushes.White, 1));
    private static readonly Pen HandlePen = Freeze(new Pen(Brushes.Black, 1));

    private Hit _dragging = Hit.None;
    private Point _dragStart;
    private Rect _startRect;

    public CropOverlay()
    {
        // Hit-testable everywhere, so a click anywhere on the picture reaches us.
        Focusable = false;
        Cursor = Cursors.Cross;
    }

    public Rect Selection
    {
        get => (Rect)GetValue(SelectionProperty);
        set => SetValue(SelectionProperty, value);
    }

    public ICommand? DoubleClickCommand
    {
        get => (ICommand?)GetValue(DoubleClickCommandProperty);
        set => SetValue(DoubleClickCommandProperty, value);
    }

    [Flags]
    private enum Hit
    {
        None = 0,
        Left = 1,
        Top = 2,
        Right = 4,
        Bottom = 8,
        Move = 16,
        Draw = 32,
    }

    /// <summary>The selection in this control's coordinates, or Rect.Empty.</summary>
    private Rect ScreenRect
    {
        get
        {
            var s = Selection;
            return s.IsEmpty || ActualWidth <= 0 || ActualHeight <= 0
                ? Rect.Empty
                : new Rect(s.X * ActualWidth, s.Y * ActualHeight, s.Width * ActualWidth, s.Height * ActualHeight);
        }
    }

    private Rect Bounds => new(0, 0, ActualWidth, ActualHeight);

    protected override void OnRender(DrawingContext dc)
    {
        // Transparent fill makes the whole picture area hit-testable.
        dc.DrawRectangle(Brushes.Transparent, null, Bounds);

        var r = ScreenRect;
        if (r.IsEmpty)
        {
            return;
        }

        // Dim what will be cut away.
        var shade = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(Bounds), new RectangleGeometry(r));
        dc.DrawGeometry(Shade, null, shade);

        dc.DrawRectangle(null, OuterPen, r);
        dc.DrawRectangle(null, InnerPen, r);

        // Corner handles.
        foreach (var corner in new[] { r.TopLeft, r.TopRight, r.BottomLeft, r.BottomRight })
        {
            var handle = new Rect(corner.X - 3, corner.Y - 3, 6, 6);
            dc.DrawRectangle(Brushes.White, HandlePen, handle);
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        e.Handled = true;

        if (e.ClickCount == 2)
        {
            // The first click of a double-click outside the rectangle has already removed it,
            // so this saves the whole picture, as in the original app.
            EndDrag();
            if (DoubleClickCommand is { } command && command.CanExecute(null))
            {
                command.Execute(null);
            }

            return;
        }

        var point = Clamp(e.GetPosition(this));
        _dragging = HitTest(point);
        _dragStart = point;
        _startRect = ScreenRect;

        if (_dragging == Hit.Draw)
        {
            _startRect = new Rect(point, point);
            SetScreenRect(Rect.Empty);
        }

        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var point = Clamp(e.GetPosition(this));

        if (_dragging == Hit.None)
        {
            Cursor = CursorFor(HitTest(point));
            return;
        }

        if (_dragging == Hit.Draw)
        {
            SetScreenRect(new Rect(_dragStart, point));
            return;
        }

        var r = _startRect;
        double dx = point.X - _dragStart.X, dy = point.Y - _dragStart.Y;

        if (_dragging == Hit.Move)
        {
            // Slide, but keep the whole rectangle on the picture.
            double x = Math.Clamp(r.X + dx, 0, Math.Max(0, ActualWidth - r.Width));
            double y = Math.Clamp(r.Y + dy, 0, Math.Max(0, ActualHeight - r.Height));
            SetScreenRect(new Rect(x, y, r.Width, r.Height));
            return;
        }

        double left = r.Left, top = r.Top, right = r.Right, bottom = r.Bottom;
        if (_dragging.HasFlag(Hit.Left)) left = point.X;
        if (_dragging.HasFlag(Hit.Right)) right = point.X;
        if (_dragging.HasFlag(Hit.Top)) top = point.Y;
        if (_dragging.HasFlag(Hit.Bottom)) bottom = point.Y;

        // Dragging an edge past the opposite one just flips the rectangle over.
        SetScreenRect(new Rect(new Point(left, top), new Point(right, bottom)));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragging == Hit.None)
        {
            return;
        }

        // A click (or a tiny drag) outside the rectangle removes it.
        var r = ScreenRect;
        if (!r.IsEmpty && (r.Width < MinSize || r.Height < MinSize))
        {
            SetScreenRect(Rect.Empty);
        }

        EndDrag();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _dragging = Hit.None;
    }

    private void EndDrag()
    {
        _dragging = Hit.None;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }
    }

    private Hit HitTest(Point p)
    {
        var r = ScreenRect;
        if (r.IsEmpty)
        {
            return Hit.Draw;
        }

        var grab = r;
        grab.Inflate(Grip, Grip);
        if (!grab.Contains(p))
        {
            return Hit.Draw;
        }

        var hit = Hit.None;
        if (Math.Abs(p.X - r.Left) <= Grip) hit |= Hit.Left;
        else if (Math.Abs(p.X - r.Right) <= Grip) hit |= Hit.Right;
        if (Math.Abs(p.Y - r.Top) <= Grip) hit |= Hit.Top;
        else if (Math.Abs(p.Y - r.Bottom) <= Grip) hit |= Hit.Bottom;

        return hit == Hit.None ? Hit.Move : hit;
    }

    private static Cursor CursorFor(Hit hit) => hit switch
    {
        Hit.Move => Cursors.SizeAll,
        Hit.Left or Hit.Right => Cursors.SizeWE,
        Hit.Top or Hit.Bottom => Cursors.SizeNS,
        Hit.Left | Hit.Top or Hit.Right | Hit.Bottom => Cursors.SizeNWSE,
        Hit.Right | Hit.Top or Hit.Left | Hit.Bottom => Cursors.SizeNESW,
        _ => Cursors.Cross,
    };

    private Point Clamp(Point p) => new(Math.Clamp(p.X, 0, ActualWidth), Math.Clamp(p.Y, 0, ActualHeight));

    private void SetScreenRect(Rect r)
    {
        Selection = r.IsEmpty || ActualWidth <= 0 || ActualHeight <= 0
            ? Rect.Empty
            : new Rect(r.X / ActualWidth, r.Y / ActualHeight, r.Width / ActualWidth, r.Height / ActualHeight);
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
