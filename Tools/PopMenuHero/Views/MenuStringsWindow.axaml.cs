using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using CityHelper.Services.MacroImages;
using CityHelper.Tools.PopMenuHero.ViewModels;

namespace CityHelper.Tools.PopMenuHero.Views;

/// <summary>The macro and bind strings that open the menu (/macro, /macro_image and /bind with "popmenu name"), with a copy button each.</summary>
public partial class MenuStringsWindow : Window
{
    public MenuStringsWindow() : this(new MenuStringsViewModel(""))
    {
    }

    public MenuStringsWindow(MenuStringsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private MenuStringsViewModel? Vm => DataContext as MenuStringsViewModel;

    /// <summary>Icon field: pick a macro image and put its texture name in the field (the same picker the Locked Option's icon uses).</summary>
    private async void OnLookupIcon(object? sender, RoutedEventArgs e)
    {
        if (!await MacroImageUi.EnsureAsync(this))
            return;
        var name = await new CityHelper.Views.MacroImageLookupWindow().ShowDialog<string?>(this);
        if (!string.IsNullOrEmpty(name) && Vm is { } vm)
            vm.MacroIcon = name;
    }

    private void OnCopyMacro(object? sender, RoutedEventArgs e) => Copy(Vm?.MacroText, "macro");

    private void OnCopyBind(object? sender, RoutedEventArgs e) => Copy(Vm?.BindText, "bind");

    private async void Copy(string? text, string what)
    {
        if (text is null || Clipboard is not { } clipboard)
            return;
        await clipboard.SetTextAsync(text);
        if (Vm is { } vm)
            vm.StatusText = $"Copied the {what}.";
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
