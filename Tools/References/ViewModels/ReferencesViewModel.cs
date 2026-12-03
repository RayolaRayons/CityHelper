using CityHelper.Services;
using CityHelper.Tools.BadgeLookup.ViewModels;
using CityHelper.Tools.CommandLookup.ViewModels;
using CityHelper.Tools.IconLookup.ViewModels;
using CityHelper.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CityHelper.Tools.References.ViewModels;

/// <summary>The References tool: the command, badge, icon and power lookups as four tabs.</summary>
public sealed partial class ReferencesViewModel : ViewModelBase, IStatusSource
{
    // Each lookup is created when its tab is first shown, so the lists of the other two are not read until they are wanted
    private CommandLookupViewModel? _commands;
    private BadgeLookupViewModel? _badges;
    private IconLookupViewModel? _icons;
    private PowerPickerViewModel? _powers;

    public CommandLookupViewModel Commands => _commands ??= Track(new CommandLookupViewModel());

    public BadgeLookupViewModel Badges => _badges ??= Track(new BadgeLookupViewModel());

    public IconLookupViewModel Icons => _icons ??= Track(new IconLookupViewModel());

    /// <summary>The player power search (the same one PopMenu Hero opens from its Lookup buttons).</summary>
    public PowerPickerViewModel Powers => _powers ??= Track(new PowerPickerViewModel());

    /// <summary>Each lookup has a count line for the status bar; the tool shows the one of the tab that is showing.</summary>
    private T Track<T>(T lookup) where T : ViewModelBase, IStatusSource
    {
        lookup.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IStatusSource.StatusBarText))
                OnPropertyChanged(nameof(StatusBarText));
        };
        return lookup;
    }

    /// <summary>0 = Commands, 1 = Badges, 2 = Icons, 3 = Powers.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusBarText))]
    private int _selectedTab;

    public string StatusBarText => SelectedTab switch
    {
        0 => _commands?.StatusBarText ?? "",
        1 => _badges?.StatusBarText ?? "",
        2 => _icons?.StatusBarText ?? "",
        3 => _powers?.StatusBarText ?? "",
        _ => "",
    };

    /// <summary>F5 / Refresh: reads the caches of the tab that is showing again (after an update in Options).</summary>
    [RelayCommand]
    private void Refresh()
    {
        switch (SelectedTab)
        {
            case 0: Commands.RefreshCommand.Execute(null); break;
            case 1: Badges.RefreshCommand.Execute(null); break;
            case 2: Icons.RefreshCommand.Execute(null); break;
            case 3: Powers.RefreshCommand.Execute(null); break;
        }
    }
}
