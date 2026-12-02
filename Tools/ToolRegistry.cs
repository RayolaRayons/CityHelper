using System;
using System.Collections.Generic;
using System.Linq;
using CityHelper.Services;

namespace CityHelper.Tools;

/// <summary>The single place where tools are registered. One line per tool.</summary>
public static class ToolRegistry
{
    // The navigation order, a divider between the groups: the everyday tools; the viewers and references; then Config Sync &
    // Backup (Options is added after it by the main view model). A tool that is not named here goes at the end of the last group.
    private static readonly string[][] Groups =
    {
        new[] { "Logs", "PopMenu Hero", "Player Notes", "Character Ordering", "Chat Watcher", "Binds" },
        new[] { "PIGG Viewer", "References" },
        new[] { "Config Sync & Backup" },
    };

    /// <summary>All tools in navigation order, with a divider between the groups.</summary>
    public static IReadOnlyList<ITool> CreateAll(AppState state)
    {
        var all = Register(state).ToList();
        var result = new List<ITool>();
        for (int g = 0; g < Groups.Length; g++)
        {
            if (g > 0)
                result.Add(new SeparatorTool());
            result.AddRange(Groups[g]
                .Select(name => all.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                .OfType<ITool>());
        }
        result.AddRange(all.Where(t => !result.Contains(t)).OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase));
        return result;
    }

    private static ITool[] Register(AppState state) => new ITool[]
    {
        new PopMenuHero.PopMenuHeroTool(state),
        new Bind.BindTool(state),
        new PlayerNotes.PlayerNotesTool(state),
        new CharacterOrdering.CharacterOrderingTool(state),
        new Logs.LogsTool(state),
        new PiggViewer.PiggViewerTool(state),
        new References.ReferencesTool(),
        new ConfigSync.ConfigSyncTool(state),
        new ChatWatcher.ChatWatcherTool(state),
    };
}
