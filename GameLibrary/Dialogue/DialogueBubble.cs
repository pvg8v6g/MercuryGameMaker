using System.Collections.ObjectModel;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace GameLibrary.Dialogue;

/// <summary>
/// The speech bubbles' sizes (DialogueSystem.md 8.10): one short line, about 300 px wide before it wraps, the name small
/// above it, and a tail pointing down at the speaker's head. The game and the editor's preview both use these.
/// </summary>
public static class DialogueBubbleLayout
{
    #region Constants

    public const double MaxWidth = 300;

    public const double FontSize = 18;

    public const double LineHeight = 25;

    public const double NameHeight = 20;

    public const double PaddingX = 12;

    public const double PaddingY = 8;

    // the tail: how far it reaches below the bubble and how wide it is where it leaves it
    public const double TailHeight = 10;

    public const double TailWidth = 16;

    public const double Radius = 8;

    // the most lines one bubble shows; a longer line carries on in the next bubble
    public const int MaxLines = 3;

    // how far bubbles stay from the screen's edges and from each other
    public const double ScreenMargin = 8;

    public const double Gap = 6;

    // the widest the text can be
    public const double TextWidth = MaxWidth - (PaddingX * 2);

    #endregion

    #region Methods

    /// <summary>The whole bubble's size (the body, not the tail) for text measured at this width and line count.</summary>
    public static Size SizeFor(double textWidth, int lines, bool hasName)
    {
        var width = Math.Min(MaxWidth, Math.Max(textWidth, 40) + (PaddingX * 2));
        var height = (lines * LineHeight) + (PaddingY * 2) + (hasName ? NameHeight : 0);
        return new Size(Math.Ceiling(width), Math.Ceiling(height));
    }

    /// <summary>
    /// Where a bubble goes: centred over the speaker's head, kept on screen, and moved up over any bubble placed before
    /// it that it would cover. The tail moves along the bottom edge to keep pointing at the head. Returns the bubble's
    /// top left and the tail's x inside it.
    /// </summary>
    public static (double X, double Y, double TailX) Place(Point head, Size size, double screenWidth, double screenHeight, IReadOnlyList<Rect> taken)
    {
        var x = head.X - (size.Width / 2);
        var y = head.Y - TailHeight - size.Height;

        x = Math.Clamp(x, ScreenMargin, Math.Max(ScreenMargin, screenWidth - size.Width - ScreenMargin));

        // above any earlier bubble it would cover, as many times as it takes
        for (var tries = 0; tries < taken.Count + 1; tries++)
        {
            Rect rect = new(x, y, size.Width, size.Height);
            var hit = taken.FirstOrDefault(other => Overlaps(rect, other));
            if (hit == default) break;
            y = hit.Y - Gap - size.Height;
        }

        y = Math.Clamp(y, ScreenMargin, Math.Max(ScreenMargin, screenHeight - size.Height - TailHeight - ScreenMargin));

        var tailMin = Radius + (TailWidth / 2);
        var tailX = Math.Clamp(head.X - x, tailMin, Math.Max(tailMin, size.Width - tailMin));
        return (x, y, tailX);
    }

    /// <summary>
    /// The bubble and its tail as one shape, so the edge runs around the outside of both with no line where they meet.
    /// Drawn half the edge's width in, so the edge stays inside the bubble's size.
    /// </summary>
    public static Geometry Shape(double width, double height, double tailX, double edge = 2)
    {
        var inset = edge / 2;
        var left = inset;
        var top = inset;
        var right = width - inset;
        var bottom = height - inset;
        var r = Radius;
        var half = TailWidth / 2;

        PathFigure figure = new() { StartPoint = new Point(left + r, top), IsClosed = true, IsFilled = true };
        figure.Segments.Add(new LineSegment { Point = new Point(right - r, top) });
        figure.Segments.Add(Arc(right, top + r));
        figure.Segments.Add(new LineSegment { Point = new Point(right, bottom - r) });
        figure.Segments.Add(Arc(right - r, bottom));
        figure.Segments.Add(new LineSegment { Point = new Point(tailX + half, bottom) });
        figure.Segments.Add(new LineSegment { Point = new Point(tailX, bottom + TailHeight) });
        figure.Segments.Add(new LineSegment { Point = new Point(tailX - half, bottom) });
        figure.Segments.Add(new LineSegment { Point = new Point(left + r, bottom) });
        figure.Segments.Add(Arc(left, bottom - r));
        figure.Segments.Add(new LineSegment { Point = new Point(left, top + r) });
        figure.Segments.Add(Arc(left + r, top));

        PathGeometry geometry = new();
        geometry.Figures.Add(figure);
        return geometry;

        ArcSegment Arc(double x, double y) => new()
        {
            Point = new Point(x, y),
            Size = new Size(r, r),
            SweepDirection = SweepDirection.Clockwise
        };
    }

    #endregion

    #region Private Methods

    private static bool Overlaps(Rect a, Rect b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;

    #endregion
}

/// <summary>One speech bubble on screen. Changed on the ui thread only.</summary>
public sealed class DialogueBubbleModel : PropertyChangedUpdater
{
    #region Fields

    private double _tailX = -1;

    #endregion

    #region Properties

    public string? Name
    {
        get;
        set
        {
            if (SetField(ref field, value)) OnPropertyChanged(nameof(HasName));
        }
    }

    public bool HasName => !string.IsNullOrEmpty(Name);

    public Brush? NameBrush
    {
        get;
        set => SetField(ref field, value);
    }

    public DialogueTextModel? Text
    {
        get;
        set => SetField(ref field, value);
    }

    public double X
    {
        get;
        private set => SetField(ref field, value);
    }

    public double Y
    {
        get;
        private set => SetField(ref field, value);
    }

    public double Width
    {
        get;
        private set => SetField(ref field, value);
    }

    // the body, without the tail
    public double BodyHeight
    {
        get;
        private set
        {
            if (SetField(ref field, value)) OnPropertyChanged(nameof(Height));
        }
    }

    // the body and the tail
    public double Height => BodyHeight + DialogueBubbleLayout.TailHeight;

    public double Opacity
    {
        get;
        set => SetField(ref field, value);
    } = 1;

    public Geometry? Shape
    {
        get;
        private set => SetField(ref field, value);
    }

    #endregion

    #region Methods

    /// <summary>Puts the bubble at its place, making its shape again only when its size or tail moved.</summary>
    public void Place(double x, double y, double width, double bodyHeight, double tailX)
    {
        X = Math.Round(x);
        Y = Math.Round(y);

        tailX = Math.Round(tailX);
        if (Shape is not null && width == Width && bodyHeight == BodyHeight && tailX == _tailX) return;

        Width = width;
        BodyHeight = bodyHeight;
        _tailX = tailX;
        Shape = DialogueBubbleLayout.Shape(width, bodyHeight, tailX);
    }

    #endregion
}

/// <summary>Every speech bubble showing. Hidden while the dialogue window is open. Changed on the ui thread only.</summary>
public sealed class DialogueBubblesModel : PropertyChangedUpdater
{
    public ObservableCollection<DialogueBubbleModel> Bubbles { get; } = [];

    public bool IsVisible
    {
        get;
        set => SetField(ref field, value);
    } = true;
}
