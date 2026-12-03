using Avalonia.Controls;
using CityHelper.ViewModels;

namespace CityHelper.Views;

/// <summary>Pick a player power from the cached list; closes with its name (blaster_ranged.archery.blazing_arrow), or null if dismissed.</summary>
public partial class PowerPickerWindow : Window
{
    public PowerPickerWindow()
    {
        InitializeComponent();
        DataContext = new PowerPickerViewModel { IsPicker = true };
        Picker.PowerSelected += name => Close(name);

        // The first time there is no list yet: fetch it right away
        Opened += async (_, _) =>
        {
            if (DataContext is PowerPickerViewModel { HasData: false } vm)
                await vm.DownloadFirstTimeAsync();
        };
    }
}
