using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Niskala.UI.Services;
using Niskala.UI.ViewModels;

namespace Niskala.UI.Views;

public sealed partial class SettingsPage : UserControl
{
    public SettingsPage(SettingsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        UpdatesViewModel updates = viewModel.Updates;
        var events = new Attachment(
            () =>
            {
                updates.ReviewRequested += FocusApply;
                viewModel.RevealRequested += RevealCard;
                viewModel.TabShown += ShowTab;
                viewModel.StartLive();
            },
            () =>
            {
                updates.ReviewRequested -= FocusApply;
                viewModel.RevealRequested -= RevealCard;
                viewModel.TabShown -= ShowTab;
                viewModel.StopLive();
            });
        Loaded += (_, _) =>
        {
            events.Attach();
            SelectTab();
            viewModel.EnsureLoaded();
            FocusApply();
            RevealCard();
        };
        Unloaded += (_, _) => events.Detach();
    }

    public SettingsViewModel ViewModel { get; }

    private void OnTabChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        int index = sender.SelectedItem is { } item ? sender.Items.IndexOf(item) : -1;
        if (index >= 0 && index != ViewModel.TabIndex)
        {
            ViewModel.TabIndex = index;
        }
    }

    private void ShowTab()
    {
        SelectTab();
        Motion.Enter(ViewModel.Tab switch
        {
            SettingsTab.Power => BatteryCard,
            SettingsTab.Integrations => IntegrationsPanel,
            SettingsTab.Updates => UpdatesPanel,
            _ => GeneralPanel,
        });
    }

    private void SelectTab()
    {
        SelectorBarItem wanted = SettingsTabBar.Items[ViewModel.TabIndex];
        if (SettingsTabBar.SelectedItem != wanted)
        {
            SettingsTabBar.SelectedItem = wanted;
        }
    }

    private void OnPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton { Tag: string tag } chip && int.TryParse(tag, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int index))
        {
            ViewModel.PresetIndex = index;
            chip.IsChecked = Format.Same(ViewModel.PresetIndex, index);
        }
    }

    private void FocusApply()
    {
        if (!ViewModel.Updates.TakeReview())
        {
            return;
        }

        ApplyButton.StartBringIntoView();
        ApplyButton.Focus(FocusState.Keyboard);
    }

    private void RevealCard()
    {
        if (ViewModel.TakeReveal() is not { } card)
        {
            return;
        }

        (FrameworkElement target, Control focus) = card switch
        {
            SettingsCard.Battery => ((FrameworkElement)BatteryCard, (Control)LimitSwitch),
            SettingsCard.Updates => (UpdatesCard, CheckButton),
            _ => (AppearanceCard, ThemeChoice),
        };
        SelectTab();
        target.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0, AnimationDesired = Motion.Enabled });
        focus.Focus(FocusState.Programmatic);
    }
}
