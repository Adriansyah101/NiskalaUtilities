using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Niskala.UI.ViewModels;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Niskala.UI.Views;

public sealed partial class TargetPickerPage : UserControl
{
    public TargetPickerPage(TargetPickerViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public TargetPickerViewModel ViewModel { get; }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = e.DataView.Contains(StandardDataFormats.StorageItems) ? DataPackageOperation.Link : DataPackageOperation.None;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        IReadOnlyList<IStorageItem> items = await e.DataView.GetStorageItemsAsync();
        await ViewModel.DropAsync([.. items.Select(i => i.Path)]);
    }
}
