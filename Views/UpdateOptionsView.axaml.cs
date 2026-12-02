using Avalonia.Controls;
using Avalonia.Interactivity;
using CityHelper.ViewModels;

namespace CityHelper.Views;

public partial class UpdateOptionsView : UserControl
{
    public UpdateOptionsView()
    {
        InitializeComponent();
    }

    private async void OnSync(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Window owner && (sender as Control)?.DataContext is UpdateRowViewModel row)
            await row.SyncAsync(owner);
    }
}
