using Avalonia.Controls;
using Avalonia.Interactivity;
using CityHelper.Services.Badges;
using CityHelper.Tools.BadgeLookup.ViewModels;

namespace CityHelper.Views;

/// <summary>Pick a badge from the cached badge list; closes with its internal name, or null if dismissed.</summary>
public partial class BadgePickerWindow : Window
{
    public BadgePickerWindow()
    {
        InitializeComponent();
        // The list is passed in (not the parameterless view model) so the window doesn't hook the cache's Updated event
        DataContext = new BadgeLookupViewModel(BadgeCache.Load());
    }

    private void OnAdd(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is BadgeRow { InternalName.Length: > 0 } row)
            Close(row.InternalName);
    }
}
