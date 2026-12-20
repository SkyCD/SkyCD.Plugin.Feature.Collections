using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SkyCD.Plugin.Feature.Collections.Views;

public partial class ConfirmWindow : Window
{
    public ConfirmWindow() => InitializeComponent();
    private void Accept(object? sender, RoutedEventArgs e) => Close(true);
    private void Cancel(object? sender, RoutedEventArgs e) => Close(false);
}
