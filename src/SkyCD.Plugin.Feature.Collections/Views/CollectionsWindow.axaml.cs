using Avalonia.Controls;
using Avalonia.Input;

namespace SkyCD.Plugin.Feature.Collections.Views;

public partial class CollectionsWindow : Window
{
    public CollectionsWindow() => InitializeComponent();

    private async void OnMemberDoubleTapped(object? sender, TappedEventArgs args)
    {
        if (DataContext is CollectionsDialogViewModel model)
        {
            await model.NavigateCommand.ExecuteAsync(null);
        }
    }
}
