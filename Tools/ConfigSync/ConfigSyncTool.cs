using System;
using System.Windows.Input;
using CityHelper.Services;
using CityHelper.Tools.ConfigSync.ViewModels;
using CityHelper.ViewModels;

namespace CityHelper.Tools.ConfigSync;

/// <summary>
/// Config Sync (compares the local game config files with a sync folder, per environment) and Backup (zipped snapshots of
/// the same items, with recovery) in one tool, with one options page for both.
/// </summary>
public sealed class ConfigSyncTool : ITool
{
    private readonly AppState _state;
    private readonly Lazy<ConfigSyncBackupViewModel> _vm;

    public ConfigSyncTool(AppState state)
    {
        _state = state;
        _vm = new(() => new ConfigSyncBackupViewModel(state));
    }

    public string Name => "Config Sync & Backup";

    public ViewModelBase CreateViewModel(AppState state) => _vm.Value;

    public ICommand? RefreshCommand => _vm.Value.RefreshCommand;

    public OptionsSectionViewModel? CreateOptionsSection()
    {
        var options = ConfigSyncViewModel.CreateOptions(_state);
        // The panes read the new settings after a save, if the tool has been shown
        options.Saved = () =>
        {
            if (_vm.IsValueCreated)
                _vm.Value.RefreshAll();
        };
        return options;
    }
}
