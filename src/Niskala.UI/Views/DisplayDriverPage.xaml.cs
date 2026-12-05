using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Niskala.Repair.Drivers;
using Niskala.UI.ViewModels;

namespace Niskala.UI.Views;

public sealed partial class DisplayDriverPage : UserControl
{
    private static readonly OptionTab[] TabOrder = [OptionTab.General, OptionTab.Nvidia, OptionTab.Amd, OptionTab.Intel, OptionTab.Qualcomm];

    public DisplayDriverPage(DisplayDriverViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DriverLog.Loaded += (_, _) => viewModel.Lines.CollectionChanged += OnLineAdded;
        DriverLog.Unloaded += (_, _) => viewModel.Lines.CollectionChanged -= OnLineAdded;
    }

    public DisplayDriverViewModel ViewModel { get; }

    private void OnLineAdded(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (ViewModel.Lines.Count > 0)
        {
            DriverLog.ScrollIntoView(ViewModel.Lines[^1]);
        }
    }

    private void OnBannerClosed(InfoBar sender, InfoBarClosedEventArgs args) => ViewModel.Banner.Clear();

    private void OnVendor(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: VendorRow row })
        {
            ViewModel.Select(row.Choice);
        }
    }

    private void OnTabChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        int index = sender.Items.IndexOf(sender.SelectedItem);
        if (index >= 0)
        {
            ViewModel.Tab = TabOrder[index];
            Motion.Enter(OptionBody);
        }
    }

    private void OnSafeMode(object sender, RoutedEventArgs e) =>
        Confirm.Ask(SafeModeButton, ViewModel.S.SafeModeConfirm, ViewModel.S.SafeModeRestart, () => ViewModel.RestartToSafeModeCommand.Execute(null));

    private void OnCleanRestart(object sender, RoutedEventArgs e) => Ask(CleanRestartButton, CleanMode.CleanAndRestart);

    private void OnCleanNoRestart(object sender, RoutedEventArgs e) => Ask(CleanNoRestartButton, CleanMode.CleanWithoutRestart);

    private void OnCleanShutdown(object sender, RoutedEventArgs e) => Ask(CleanShutdownButton, CleanMode.CleanAndShutdown);

    private void OnShaderOnly(object sender, RoutedEventArgs e) => Ask(ShaderOnlyButton, CleanMode.ShaderCacheOnly);

    private void Ask(FrameworkElement anchor, CleanMode mode) =>
        Confirm.Ask(anchor, ViewModel.S.ModeConfirm(mode, ViewModel.ChoiceName), ViewModel.S.ModeAction(mode), () => _ = ViewModel.RunAsync(mode));
}
