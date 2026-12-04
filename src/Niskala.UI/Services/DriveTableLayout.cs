using Microsoft.UI.Xaml;

namespace Niskala.UI.Services;

public static class DriveTableLayout
{
    public const double ColumnSpacing = 12;
    public const double SidePadding = 12;
    public const double RowPadding = 6;
    public const int CheckColumn = 0;
    public const int CapacityColumn = 11;
    public const int AssessmentColumn = 8;
    public const double GroupGap = 12;

    private static readonly double[] Columns = [28, 156, 140, 116, 80, 92, 92, 92, 136, 56, 64, 156];

    public static Thickness LeadInset => new(GroupGap, 0, 0, 0);

    public static IReadOnlyList<double> Widths => Columns;

    public static int Count => Columns.Length;

    public static double Width => Columns.Sum() + (ColumnSpacing * (Columns.Length - 1)) + (2 * SidePadding);

    public static double Start(int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, Columns.Length);
        return SidePadding + Columns.Take(column).Sum() + (ColumnSpacing * column);
    }
}
