using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Niskala.Tracker.Logs;
using Niskala.UI.ViewModels;

namespace Niskala.UI.Views;

public sealed partial class TrackerPage : UserControl
{
    public TrackerPage(TrackerViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public TrackerViewModel ViewModel { get; }

    private void OnFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton { Tag: string tag } chip && Enum.TryParse(tag, out ChangeFilter filter))
        {
            ViewModel.SetFilter(filter);
            chip.IsChecked = ViewModel.Filter == filter;
        }
    }
}
