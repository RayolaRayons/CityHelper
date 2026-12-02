using CityHelper.Services;
using CityHelper.Tools.LogManager;
using CityHelper.Tools.LogViewer;
using CityHelper.Tools.Logs.ViewModels;
using Xunit;

namespace CityHelper.Tests;

/// <summary>The Log Viewer and the Log Manager share one options page that saves both parts.</summary>
[Collection("ini")]
public class LogsOptionsTests
{
    [Fact]
    public void One_page_saves_the_viewer_and_the_manager_options_together()
    {
        try
        {
            var viewerBefore = LogViewerSettings.Load().WordWrap;
            var managerBefore = LogManagerSettings.Load().KeepCopies;
            var page = new LogsOptionsViewModel(LogViewerSettings.Load(), LogManagerSettings.Load());

            page.Viewer.WordWrap = !viewerBefore;
            page.Manager.KeepCopies = !managerBefore;
            var error = page.Save();

            Assert.Null(error);
            Assert.Equal(!viewerBefore, LogViewerSettings.Load().WordWrap);
            Assert.Equal(!managerBefore, LogManagerSettings.Load().KeepCopies);
        }
        finally
        {
            IniStore.WriteText("LogViewer", "");
            IniStore.WriteText("LogManager", "");
        }
    }

    [Fact]
    public void The_page_is_titled_for_both_tabs()
    {
        var page = new LogsOptionsViewModel(new LogViewerSettings(), new LogManagerSettings());

        Assert.Equal("Logs", page.Title);
    }
}

/// <summary>The Merge Weekly / Monthly button is always shown; the Merge type in the options decides if it can be used.</summary>
[Collection("ini")]
public class PeriodMergeButtonTests
{
    private static CityHelper.Tools.LogManager.ViewModels.LogManagerViewModel ViewModelWith(string mode)
    {
        var settings = new LogManagerSettings { MergeMode = mode };
        settings.Save();
        return new CityHelper.Tools.LogManager.ViewModels.LogManagerViewModel(new AppState());
    }

    [Fact]
    public void With_no_merge_the_button_is_shown_but_disabled_and_the_tooltip_says_what_to_set()
    {
        try
        {
            var vm = ViewModelWith(LogManagerSettings.MergeNone);

            Assert.False(vm.HasMergeScope);
            Assert.False(vm.MergePeriodCommand.CanExecute(null));
            Assert.Equal("Merge Weekly / Monthly", vm.PeriodMergeText);
            Assert.Contains("Choose Weekly or Monthly", vm.PeriodMergeTip);
        }
        finally { IniStore.WriteText("LogManager", ""); }
    }

    [Theory]
    [InlineData("Weekly", "Merge Weekly")]
    [InlineData("Monthly", "Merge Monthly")]
    public void With_a_weekly_or_monthly_merge_type_the_button_is_enabled_and_named_for_it(string mode, string text)
    {
        try
        {
            var vm = ViewModelWith(mode);

            Assert.True(vm.HasMergeScope);
            Assert.True(vm.MergePeriodCommand.CanExecute(null));
            Assert.Equal(text, vm.PeriodMergeText);
        }
        finally { IniStore.WriteText("LogManager", ""); }
    }
}
