using System;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using CityHelper.ViewModels;

namespace CityHelper.Views;

/// <summary>
/// The player power search. In the picker window a row's Select button raises <see cref="PowerSelected"/> with the power's
/// name; in References a row's Copy Name button copies the name shown in the game, and Copy System Name the full name.
/// </summary>
public partial class PowerPickerView : UserControl
{
    public PowerPickerView()
    {
        InitializeComponent();
    }

    /// <summary>Raised with the full name (blaster_ranged.archery.blazing_arrow) when Select is pressed.</summary>
    public event Action<string>? PowerSelected;

    private void OnSelect(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is PowerRow row)
            PowerSelected?.Invoke(row.Name);
    }

    /// <summary>Copy Name: the name as it is shown in the game, e.g. "Blazing Arrow".</summary>
    private void OnCopyName(object? sender, RoutedEventArgs e) => Copy(sender, row => row.Display);

    /// <summary>Copy System Name: the full name the game uses, e.g. "blaster_ranged.archery.blazing_arrow".</summary>
    private void OnCopySystemName(object? sender, RoutedEventArgs e) => Copy(sender, row => row.Name);

    private async void Copy(object? sender, Func<PowerRow, string> text)
    {
        if ((sender as Control)?.DataContext is not PowerRow row || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
            return;
        var copied = text(row);
        await clipboard.SetTextAsync(copied);
        if (DataContext is PowerPickerViewModel vm)
            vm.StatusText = "Copied " + copied;
    }
}
