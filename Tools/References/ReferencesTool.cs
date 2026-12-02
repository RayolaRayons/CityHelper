using System;
using System.Windows.Input;
using CityHelper.Services;
using CityHelper.Tools.References.ViewModels;
using CityHelper.ViewModels;

namespace CityHelper.Tools.References;

/// <summary>
/// The lookups in one tool: slash commands and emotes (Commands), badges (Badges) and the macro image icons (Icons),
/// each a tab.
/// </summary>
public sealed class ReferencesTool : ITool
{
    private readonly Lazy<ReferencesViewModel> _vm = new(() => new ReferencesViewModel());

    public string Name => "References";

    public ViewModelBase CreateViewModel(AppState state) => _vm.Value;

    public ICommand? RefreshCommand => _vm.Value.RefreshCommand;
}
