using CityHelper.Services;
using CityHelper.Tools.Backup.ViewModels;
using CityHelper.Tools.Scheduler.ViewModels;
using CityHelper.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CityHelper.Tools.ConfigSync.ViewModels;

/// <summary>
/// The Config Sync &amp; Backup tool: the sync pane, the backup pane and the Scheduler (which runs backups, log merges and
/// Config Sync from the Windows Task Scheduler) as three tabs.
/// </summary>
public sealed partial class ConfigSyncBackupViewModel : ViewModelBase
{
    private readonly AppState _state;
    private SchedulerViewModel? _scheduler;

    public ConfigSyncBackupViewModel(AppState state)
    {
        _state = state;
        Sync = new ConfigSyncViewModel(state);
        Backup = new BackupViewModel(state);
    }

    public ConfigSyncViewModel Sync { get; }

    public BackupViewModel Backup { get; }

    /// <summary>Created when its tab is first shown (it reads the Windows Task Scheduler).</summary>
    public SchedulerViewModel Scheduler => _scheduler ??= new SchedulerViewModel(_state);

    /// <summary>0 = Config Sync, 1 = Backup, 2 = Scheduler.</summary>
    [ObservableProperty]
    private int _selectedTab;

    /// <summary>F5 / Refresh: the tab that is showing.</summary>
    [RelayCommand]
    private void Refresh()
    {
        switch (SelectedTab)
        {
            case 0: _ = Sync.RefreshAsync(); break;
            case 1: Backup.Refresh(); break;
            case 2: Scheduler.RefreshCommand.Execute(null); break;
        }
    }

    /// <summary>After the options were saved: a new sync folder or backup location changes what both tabs list.</summary>
    public void RefreshAll()
    {
        _ = Sync.RefreshAsync();
        Backup.Refresh();
    }
}
