using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace GameMaker.UX.Components.Fields;

/// <summary>
/// Lays a group's fields out in even columns, as many as fit (each at least <see cref="MinColumnWidth"/>, at most
/// <see cref="MaxColumns"/>), every row as tall as its tallest field. A wider window gets more columns instead of wider
/// boxes, and a field with a hint under it doesn't push its neighbours out of line.
/// </summary>
/// <remarks>
/// A virtualizing layout that realizes every item, asking the repeater for each one by index. A non-virtualizing
/// layout reads the repeater's children directly, and those can hold an element the repeater is taking away while a
/// group's fields change (picking another record), which crashes ("child not found in its Children collection").
/// </remarks>
public partial class FieldGridLayout : VirtualizingLayout
{
    public double MinColumnWidth { get; set; } = 200;

    public int MaxColumns { get; set; } = 4;

    public double ColumnSpacing { get; set; } = 16;

    public double RowSpacing { get; set; } = 12;

    protected override Size MeasureOverride(VirtualizingLayoutContext context, Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? MinColumnWidth * MaxColumns + ColumnSpacing * (MaxColumns - 1) : availableSize.Width;
        var (columns, columnWidth) = Columns(width);

        var height = 0.0;
        var rowHeight = 0.0;
        var count = context.ItemCount;
        for (var i = 0; i < count; i++)
        {
            var child = context.GetOrCreateElementAt(i);
            child.Measure(new Size(columnWidth, double.PositiveInfinity));
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);

            if (i % columns != columns - 1 && i != count - 1) continue;

            height += rowHeight + (height > 0 ? RowSpacing : 0);
            rowHeight = 0;
        }

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(VirtualizingLayoutContext context, Size finalSize)
    {
        var (columns, columnWidth) = Columns(finalSize.Width);
        var count = context.ItemCount;

        var y = 0.0;
        for (var start = 0; start < count; start += columns)
        {
            var end = Math.Min(start + columns, count);
            var rowHeight = 0.0;
            for (var i = start; i < end; i++) rowHeight = Math.Max(rowHeight, context.GetOrCreateElementAt(i).DesiredSize.Height);

            for (var i = start; i < end; i++)
            {
                var x = (i - start) * (columnWidth + ColumnSpacing);
                context.GetOrCreateElementAt(i).Arrange(new Rect(x, y, columnWidth, rowHeight));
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
