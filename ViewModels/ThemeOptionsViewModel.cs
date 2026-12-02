using System;
using System.Collections.Generic;
using System.IO;
using CityHelper.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CityHelper.ViewModels;

/// <summary>The "System" options page: the color theme (light, dark, or the system's).</summary>
public sealed partial class ThemeOptionsViewModel : OptionsSectionViewModel
{
    public ThemeOptionsViewModel()
    {
        _selectedTheme = AppSettings.Load().Theme;
    }

    public override string Title => "System";

    public IReadOnlyList<string> Themes => ThemeService.Choices;

    [ObservableProperty]
    private string _selectedTheme;

    public override string? Save()
    {
        try
        {
            var settings = AppSettings.Load();
            settings.Theme = ThemeService.Normalize(SelectedTheme);
            settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "Could not write CityHelper.ini:\n" + ex.Message;
        }
        ThemeService.Apply(SelectedTheme);       // every section changes at once
        return null;
    }
}
