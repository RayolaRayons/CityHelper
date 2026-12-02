using CityHelper.Services;
using CityHelper.Tools;
using Xunit;

namespace CityHelper.Tests;

/// <summary>The navigation list: three groups with dividers, and each merged tool appears once.</summary>
[Collection("ini")]
public class ToolRegistryTests
{
    [Fact]
    public void Tools_are_listed_in_three_groups_with_dividers_between()
    {
        var tools = ToolRegistry.CreateAll(new AppState());

        var expected = new[]
        {
            "Logs", "PopMenu Hero", "Player Notes", "Character Ordering", "Chat Watcher", "Binds",
            "",
            "PIGG Viewer", "References",
            "",
            "Config Sync & Backup",
        };
        Assert.Equal(expected, tools.Select(t => t.Name));
        Assert.Equal(new[] { 6, 9 }, tools.Select((t, i) => (t, i)).Where(x => x.t.IsSeparator).Select(x => x.i));
    }

    [Fact]
    public void The_merged_tools_replace_the_separate_ones()
    {
        var names = ToolRegistry.CreateAll(new AppState()).Select(t => t.Name).ToList();

        foreach (var gone in new[] { "Log Viewer", "Log Manager", "Command Lookup", "Badge Lookup", "Icon Lookup", "Scheduler", "Backup", "Config Sync" })
            Assert.DoesNotContain(gone, names);
    }
}
