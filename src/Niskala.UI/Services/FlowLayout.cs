namespace Niskala.UI.Services;

public readonly record struct FlowSlot(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;
}

public readonly record struct FlowResult(IReadOnlyList<FlowSlot> Slots, double Width, double Height);

public static class FlowLayout
{
    public static FlowResult Wrap(IReadOnlyList<(double Width, double Height)> sizes, double available, double horizontalSpacing, double verticalSpacing)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        double limit = double.IsFinite(available) && available > 0 ? available : double.PositiveInfinity;
        var slots = new FlowSlot[sizes.Count];
        double x = 0;
        double y = 0;
        double lineHeight = 0;
        double widest = 0;
        int lineStart = 0;
        for (int i = 0; i < sizes.Count; i++)
        {
            double width = Math.Min(Math.Max(0, sizes[i].Width), limit);
            double height = Math.Max(0, sizes[i].Height);
            if (width <= 0 && height <= 0)
            {
                slots[i] = new FlowSlot(x, y, 0, 0);
                continue;
            }

            if (i > lineStart && x > 0 && x + width > limit)
            {
                Stretch(slots, lineStart, i, lineHeight);
                y += lineHeight + verticalSpacing;
                x = 0;
                lineHeight = 0;
                lineStart = i;
            }

            slots[i] = new FlowSlot(x, y, width, height);
            x += width + horizontalSpacing;
            widest = Math.Max(widest, x - horizontalSpacing);
            lineHeight = Math.Max(lineHeight, height);
        }

        Stretch(slots, lineStart, sizes.Count, lineHeight);
        return new FlowResult(slots, widest, sizes.Count == 0 ? 0 : y + lineHeight);
    }

    public static double ColumnWidth(double available, int columns, double spacing)
    {
        int count = Math.Max(1, columns);
        return double.IsFinite(available) && available > 0 ? Math.Max(0, (available - (spacing * (count - 1))) / count) : double.PositiveInfinity;
    }

    public static FlowResult Columns(IReadOnlyList<double> heights, int columns, double columnWidth, double columnSpacing, double rowSpacing)
    {
        ArgumentNullException.ThrowIfNull(heights);
        int count = Math.Max(1, columns);
        int perColumn = Math.Max(1, (int)Math.Ceiling(heights.Count / (double)count));
        var slots = new FlowSlot[heights.Count];
        double tallest = 0;
        int used = 0;
        for (int column = 0; column < count; column++)
        {
            double x = column * (columnWidth + columnSpacing);
            double y = 0;
            int first = column * perColumn;
            int last = Math.Min(heights.Count, first + perColumn);
            for (int i = first; i < last; i++)
            {
                double height = Math.Max(0, heights[i]);
                if (i > first && height > 0)
                {
                    y += rowSpacing;
                }

                slots[i] = new FlowSlot(x, y, columnWidth, height);
                y += height;
            }

            if (last > first)
            {
                used = column + 1;
            }

            tallest = Math.Max(tallest, y);
        }

        double width = used == 0 ? 0 : (used * columnWidth) + ((used - 1) * columnSpacing);
        return new FlowResult(slots, width, tallest);
    }

    private static void Stretch(FlowSlot[] slots, int from, int to, double height)
    {
        for (int i = from; i < to; i++)
        {
            if (slots[i].Width > 0 || slots[i].Height > 0)
            {
                slots[i] = slots[i] with { Height = height };
            }
        }
    }
}
