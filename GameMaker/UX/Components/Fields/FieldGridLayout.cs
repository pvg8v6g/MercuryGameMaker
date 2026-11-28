using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace GameMaker.UX.Components.Fields;

/// <summary>
/// Lays a group's fields out in even columns, as many as fit (each at least <see cref="MinColumnWidth"/>, at most
/// <see cref="MaxColumns"/>), every row as tall as its tallest field. A wider window gets more columns instead of wider
/// boxes, and a field with a hint under it doesn't push its neighbours out of line.
/// </summary>
public partial class FieldGridLayout : NonVirtualizingLayout
{
    public double MinColumnWidth { get; set; } = 200;

    public int MaxColumns { get; set; } = 4;

    public double ColumnSpacing { get; set; } = 16;

    public double RowSpacing { get; set; } = 12;

    protected override Size MeasureOverride(NonVirtualizingLayoutContext context, Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? MinColumnWidth * MaxColumns + ColumnSpacing * (MaxColumns - 1) : availableSize.Width;
        var (columns, columnWidth) = Columns(width);

        var height = 0.0;
        var rowHeight = 0.0;
        for (var i = 0; i < context.Children.Count; i++)
        {
            var child = context.Children[i];
            child.Measure(new Size(columnWidth, double.PositiveInfinity));
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);

            if (i % columns != columns - 1 && i != context.Children.Count - 1) continue;

            height += rowHeight + (height > 0 ? RowSpacing : 0);
            rowHeight = 0;
        }

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(NonVirtualizingLayoutContext context, Size finalSize)
    {
        var (columns, columnWidth) = Columns(finalSize.Width);
        var children = context.Children;

        var y = 0.0;
        for (var start = 0; start < children.Count; start += columns)
        {
            var end = Math.Min(start + columns, children.Count);
            var rowHeight = 0.0;
            for (var i = start; i < end; i++) rowHeight = Math.Max(rowHeight, children[i].DesiredSize.Height);

            for (var i = start; i < end; i++)
            {
                var x = (i - start) * (columnWidth + ColumnSpacing);
                children[i].Arrange(new Rect(x, y, columnWidth, rowHeight));
            }

            y += rowHeight + RowSpacing;
        }

        return finalSize;
    }

    private (int columns, double width) Columns(double width)
    {
        var columns = (int) Math.Floor((width + ColumnSpacing) / (MinColumnWidth + ColumnSpacing));
        columns = Math.Clamp(columns, 1, Math.Max(1, MaxColumns));
        return (columns, Math.Max(0, (width - ColumnSpacing * (columns - 1)) / columns));
    }
}
