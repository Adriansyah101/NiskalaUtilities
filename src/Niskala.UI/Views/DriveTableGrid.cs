using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Niskala.UI.Services;

namespace Niskala.UI.Views;

public sealed partial class DriveTableGrid : Grid
{
    public DriveTableGrid()
    {
        ColumnSpacing = DriveTableLayout.ColumnSpacing;
        Padding = new Thickness(DriveTableLayout.SidePadding, DriveTableLayout.RowPadding, DriveTableLayout.SidePadding, DriveTableLayout.RowPadding);
        foreach (double width in DriveTableLayout.Widths)
        {
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
        }

        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
    }
}
