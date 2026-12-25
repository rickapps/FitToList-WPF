using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace FitToList.Desktop.Controls;

/// <summary>
/// The crop rectangle, drawn over the picture (replaces the legacy CCropperView mouse tracking).
/// Lay it out exactly over the displayed picture. Drag to draw a rectangle, drag its edges or corners
/// to resize it, drag inside it to move it; a click outside removes it. A double-click runs
/// <see cref="DoubleClickCommand"/> (save).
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

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(CropOverlay),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Grab distance around edges and corners, in device-independent pixels.</summary>
    private const double Grip = 6;

    /// <summary>Rectangles smaller than this (on screen) when the mouse is released are dropped.</summary>
    private const double MinSize = 8;

    private static readonly Brush Shade = Freeze(new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)));
    private static readonly Brush LabelBack = Freeze(new SolidColorBrush(Color.FromArgb(0xD9, 0x1A, 0x1A, 0x1A)));
    private static readonly Typeface LabelFont = new("Segoe UI");

    // Each white line has a dark one under it, so that it shows on white backgrounds too.
    private static readonly Pen FramePen = Freeze(new Pen(Brushes.White, 1.5));
    private static readonly Pen FrameEdgePen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0)), 3.5));
    private static readonly Pen GridPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x80, 255, 255, 255)), 1));
    private static readonly Pen GridEdgePen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x30, 0, 0, 0)), 2));
    private static readonly Pen HandlePen = Freeze(new Pen(Brushes.White, 4));
    private static readonly Pen HandleEdgePen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0)), 6));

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

    /// <summary>Text on the frame, e.g. its size. Null for none.</summary>
    public string? Label
    {
        get => (string?)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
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

        // Thirds, to help place the item.
        var grid = Lines(
            (new(r.X + r.Width / 3, r.Top), new(r.X + r.Width / 3, r.Bottom)),
            (new(r.X + r.Width * 2 / 3, r.Top), new(r.X + r.Width * 2 / 3, r.Bottom)),
            (new(r.Left, r.Y + r.Height / 3), new(r.Right, r.Y + r.Height / 3)),
            (new(r.Left, r.Y + r.Height * 2 / 3), new(r.Right, r.Y + r.Height * 2 / 3)));
        dc.DrawGeometry(null, GridEdgePen, grid);
        dc.DrawGeometry(null, GridPen, grid);

        dc.DrawRectangle(null, FrameEdgePen, r);
        dc.DrawRectangle(null, FramePen, r);

        var handles = Handles(r);
        dc.DrawGeometry(null, HandleEdgePen, handles);
        dc.DrawGeometry(null, HandlePen, handles);

        if (Label is { Length: > 0 } label)
        {
            DrawLabel(dc, label, r);
        }
    }

    /// <summary>Thick corners and a bar in the middle of each side.</summary>
    private static Geometry Handles(Rect r)
    {
        double corner = Math.Min(16, Math.Min(r.Width, r.Height) / 4);
        double across = Math.Min(10, r.Width / 8), down = Math.Min(10, r.Height / 8);
        double x = r.X + r.Width / 2, y = r.Y + r.Height / 2;
        return Lines(
            (r.TopLeft, new(r.Left + corner, r.Top)), (r.TopLeft, new(r.Left, r.Top + corner)),
            (r.TopRight, new(r.Right - corner, r.Top)), (r.TopRight, new(r.Right, r.Top + corner)),
            (r.BottomLeft, new(r.Left + corner, r.Bottom)), (r.BottomLeft, new(r.Left, r.Bottom - corner)),
            (r.BottomRight, new(r.Right - corner, r.Bottom)), (r.BottomRight, new(r.Right, r.Bottom - corner)),
            (new(x - across, r.Top), new(x + across, r.Top)), (new(x - across, r.Bottom), new(x + across, r.Bottom)),
            (new(r.Left, y - down), new(r.Left, y + down)), (new(r.Right, y - down), new(r.Right, y + down)));
    }

    private static StreamGeometry Lines(params (Point From, Point To)[] lines)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            foreach (var (from, to) in lines)
            {
                context.BeginFigure(from, isFilled: false, isClosed: false);
                context.LineTo(to, isStroked: true, isSmoothJoin: false);
            }
        }

        return Freeze(geometry);
    }

    /// <summary>Above the frame's top left corner, or just inside it if there is no room above.</summary>
    private void DrawLabel(DrawingContext dc, string label, Rect r)
    {
        var text = new FormattedText(
            label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LabelFont, 13, Brushes.White,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        var size = new Size(text.Width + 20, text.Height + 8);
        double x = Math.Clamp(r.Left, 0, Math.Max(0, ActualWidth - size.Width));
        double y = r.Top - size.Height - 8;
        if (y < 0)
        {
            y = r.Top + 8;
            x = Math.Min(x + 8, Math.Max(0, ActualWidth - size.Width));
        }

        dc.DrawRoundedRectangle(LabelBack, null, new Rect(new Point(x, y), size), 5, 5);
        dc.DrawText(text, new Point(x + 10, y + 4));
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
