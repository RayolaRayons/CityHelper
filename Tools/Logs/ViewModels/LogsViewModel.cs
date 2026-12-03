using CityHelper.Services;
using CityHelper.Tools.LogManager.ViewModels;
using CityHelper.Tools.LogViewer.ViewModels;
using CityHelper.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CityHelper.Tools.Logs.ViewModels;

/// <summary>The Logs tool: the Log Viewer, the Log Manager and the Private chat logs as three tabs.</summary>
public sealed partial class LogsViewModel : ViewModelBase, IStatusSource
{
    private readonly AppState _state;
    private LogManagerViewModel? _manager;
    private PrivateLogsViewModel? _private;

    public LogsViewModel(AppState state)
    {
        _state = state;
        Viewer = new LogViewerViewModel(state);
        // The viewer's status line is the tool's while its tab is showing
        Viewer.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IStatusSource.StatusBarText))
                OnPropertyChanged(nameof(StatusBarText));
        };
    }

    public LogViewerViewModel Viewer { get; }

    /// <summary>Created when its tab is first shown, so its folder scan and background work wait until it is wanted.</summary>
    public LogManagerViewModel Manager => _manager ??= new LogManagerViewModel(_state);

    /// <summary>Created when its tab is first shown (it reads the private logs folder).</summary>
    public PrivateLogsViewModel Private => _private ??= new PrivateLogsViewModel(_state);

    /// <summary>0 = Log Viewer, 1 = Log Manager, 2 = Private.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusBarText))]
    private int _selectedTab;

    /// <summary>Shown at the right of the main status bar: the viewer's line while its tab is showing.</summary>
    public string StatusBarText => SelectedTab == 0 ? Viewer.StatusBarText : "";

    /// <summary>F5 / Refresh: the tab that is showing.</summary>
    [RelayCommand]
    private void Refresh()
    {
        switch (SelectedTab)
        {
            case 0: Viewer.RefreshCommand.Execute(null); break;
            case 1: Manager.RefreshCommand.Execute(null); break;
            case 2: Private.RefreshCommand.Execute(null); break;
        }
    }

    /// <summary>After the options were saved: the viewer reloads its display settings, the manager its merge button.</summary>
    public void ReloadOptions()
    {
        Viewer.ReloadOptions();
        _manager?.RefreshOptions();
    }
}
