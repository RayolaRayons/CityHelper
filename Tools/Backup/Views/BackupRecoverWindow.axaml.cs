using Avalonia.Controls;
using Avalonia.Interactivity;
using CityHelper.Tools.Backup.ViewModels;

namespace CityHelper.Tools.Backup.Views;

/// <summary>Lists the items of a backup; closes with the keys of the ticked ones (null if cancelled).</summary>
public partial class BackupRecoverWindow : Window
{
    public BackupRecoverWindow()
    {
        InitializeComponent();
    }

    public BackupRecoverWindow(BackupInfo info) : this()
    {
        DataContext = new BackupRecoverViewModel(info);
    }

    private BackupRecoverViewModel? Vm => DataContext as BackupRecoverViewModel;

    private void OnSelectAll(object? sender, RoutedEventArgs e) => Vm?.SetAll(true);

    private void OnSelectNone(object? sender, RoutedEventArgs e) => Vm?.SetAll(false);

    private void OnRecover(object? sender, RoutedEventArgs e) => Close(Vm?.SelectedKeys());

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
