using System;
using System.Windows.Input;
using CityHelper.Services;
using CityHelper.Tools.LogManager;
using CityHelper.Tools.LogViewer;
using CityHelper.Tools.Logs.ViewModels;
using CityHelper.ViewModels;

namespace CityHelper.Tools.Logs;

/// <summary>
/// The Log Viewer (reads a chat log with channel / character filters) and the Log Manager (merges and trims the logs of the
/// selected installation and account) in one tool, with one options page for both.
/// </summary>
public sealed class LogsTool : ITool
{
    private readonly Lazy<LogsViewModel> _vm;

    public LogsTool(AppState state)
    {
        _vm = new(() => new LogsViewModel(state));
    }

    public string Name => "Logs";

    public ViewModelBase CreateViewModel(AppState state) => _vm.Value;

    // The log actions live in the Log Manager's view; the ribbon carries the standard Refresh (of the tab that is showing)
    public ICommand? RefreshCommand => _vm.Value.RefreshCommand;

    // Settings are read from the file each time they are used; the open panes only need a nudge to pick up the new ones
    public OptionsSectionViewModel? CreateOptionsSection() =>
        new LogsOptionsViewModel(LogViewerSettings.Load(), LogManagerSettings.Load())
        {
            Saved = () =>
            {
                if (_vm.IsValueCreated)
                    _vm.Value.ReloadOptions();
            },
        };
}
