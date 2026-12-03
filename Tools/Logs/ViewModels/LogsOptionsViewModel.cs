using CityHelper.Tools.LogManager;
using CityHelper.Tools.LogManager.ViewModels;
using CityHelper.Tools.LogViewer;
using CityHelper.Tools.LogViewer.ViewModels;
using CityHelper.ViewModels;

namespace CityHelper.Tools.Logs.ViewModels;

/// <summary>The "Logs" options page: the viewer's display options and the manager's options, one page.</summary>
public sealed class LogsOptionsViewModel : OptionsSectionViewModel
{
    public LogsOptionsViewModel(LogViewerSettings viewer, LogManagerSettings manager)
    {
        Viewer = new LogViewerOptionsViewModel(viewer);
        Manager = new LogOptionsViewModel(manager);
    }

    public override string Title => "Logs";

    public LogViewerOptionsViewModel Viewer { get; }

    public LogOptionsViewModel Manager { get; }

    /// <summary>Saves both parts; a problem in the first stops there (the options window shows it).</summary>
    public override string? Save() => Viewer.Save() ?? Manager.Save();
}
