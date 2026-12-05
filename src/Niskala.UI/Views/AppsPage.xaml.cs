using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Niskala.UI.Services;
using Niskala.UI.ViewModels;

namespace Niskala.UI.Views;

public sealed partial class AppsPage : UserControl
{
    private const double NarrowPane = 460;
    private const double WidePane = 1040;
    private const double PaneGap = 72;

    public AppsPage(AppsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        SizeChanged += (_, _) => SizePane();
        var events = new Attachment(
            () => viewModel.Inspector.PropertyChanged += OnInspectorChanged,
            () => viewModel.Inspector.PropertyChanged -= OnInspectorChanged);
        Loaded += (_, _) =>
        {
            events.Attach();
            SizePane();
        };
        Unloaded += (_, _) => events.Detach();
    }

    public AppsViewModel ViewModel { get; }

    private void OnInspectorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(InspectorViewModel.IsWide))
        {
            SizePane();
        }
    }

    private void OnPaneClosing(SplitView sender, SplitViewPaneClosingEventArgs args)
    {
        if (ViewModel.Inspector.Gate.Request(FlowExit.Backdrop) == FlowExitResult.Refuse)
        {
            args.Cancel = true;
        }
    }

    private void SizePane()
    {
        double room = Math.Max(NarrowPane, ActualWidth - PaneGap);
        Split.OpenPaneLength = Math.Min(ViewModel.Inspector.IsWide ? WidePane : NarrowPane, room);
    }

    private void OnChipClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && Enum.TryParse(tag, out AppFilter filter))
        {
            ViewModel.SelectFilter(filter);
        }
    }

    private async void OnExportClick(object sender, RoutedEventArgs e)
    {
        if (Pickers.AppList(ViewModel.S.ExportFileName) is { } file)
        {
            await ViewModel.ExportAsync(file.Path);
        }
    }

    private static AppItem? ItemOf(object sender) => (sender as FrameworkElement)?.DataContext as AppItem;

    private void OnMenuUninstall(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item)
        {
            ViewModel.Open(item.App, FlowKind.Uninstall);
        }
    }

    private void OnMenuForce(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item)
        {
            ViewModel.Open(item.App, FlowKind.Force);
        }
    }

    private void OnMenuModify(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item)
        {
            ViewModel.Modify(item);
        }
    }

    private void OnMenuFolder(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item)
        {
            ViewModel.OpenInstallFolder(item);
        }
    }

    private void OnMenuRegistry(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item)
        {
            ViewModel.OpenRegistry(item);
        }
    }

    private void OnSortClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && Enum.TryParse(tag, out AppSort sort))
        {
            ViewModel.Sort = sort;
        }
    }

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is not AppItem item)
        {
            return;
        }

        if (args.InRecycleQueue)
        {
            ViewModel.Recycled(item);
        }
        else
        {
            ViewModel.Realized(item);
        }
    }
}
