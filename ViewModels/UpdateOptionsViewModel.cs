using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using CityHelper.Services;
using CityHelper.Services.Badges;
using CityHelper.Services.Emotes;
using CityHelper.Services.MacroImages;
using CityHelper.Services.Powers;
using CityHelper.Services.SlashCommands;
using CityHelper.Views;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CityHelper.ViewModels;

/// <summary>What is in a list: the copy built into the program, and the copy downloaded since (null = none).</summary>
public readonly record struct UpdateInfo(int? BuiltIn, int? Downloaded, DateTime? Date);

/// <summary>One row of the Update grid: a cached list, its counts, and the action that updates it.</summary>
public sealed partial class UpdateRowViewModel : ObservableObject
{
    private readonly Func<UpdateInfo> _info;
    private readonly Func<Window, Task> _sync;

    public UpdateRowViewModel(string type, string description, Func<UpdateInfo> info, Func<Window, Task> sync)
    {
        Type = type;
        Description = description;
        _info = info;
        _sync = sync;
        Refresh();
    }

    public string Type { get; }

    /// <summary>Where the list comes from and what updating does.</summary>
    public string Description { get; }

    /// <summary>Tooltip of the update button.</summary>
    public string ButtonTip => $"Update {Type}: {Description}";

    [ObservableProperty] private string _builtInText = "";
    [ObservableProperty] private string _downloadedText = "";
    [ObservableProperty] private string _dateText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSync))]
    private bool _isBusy;

    public bool CanSync => !IsBusy;

    public void Refresh()
    {
        var info = _info();
        BuiltInText = info.BuiltIn is { } b ? b.ToString("N0") : "-";
        DownloadedText = info.Downloaded is { } d ? d.ToString("N0") : "-";
        DateText = info.Date is { } date ? date.ToString("yyyy-MM-dd HH:mm") : "-";
    }

    public async Task SyncAsync(Window owner)
    {
        IsBusy = true;
        AppStatus.Report($"Updating {Type}...");        // the long ones replace it with what they are on and how many
        try
        {
            await _sync(owner);
        }
        finally
        {
            AppStatus.Clear();
            IsBusy = false;
            Refresh();
        }
    }
}

/// <summary>The "Update" options page: the lists CityHelper caches (macro images, slash commands, emotes, badges, powers) and an update button for each.</summary>
public sealed class UpdateOptionsViewModel : OptionsSectionViewModel
{
    public UpdateOptionsViewModel()
    {
        Rows = new List<UpdateRowViewModel>
        {
            new("Macro Images",
                "The icon pictures and texture names from the Homecoming wiki's Macro image page, for PopMenu Hero's icon lookup. Update reads the page and downloads the pictures that are missing.",
                MacroImageInfo, MacroImageUi.SyncAsync),
            new("Slash Commands",
                "The command list from the wiki's List of Slash Commands and each command's page. Update reads them all again, one at a time (several minutes).",
                SlashCommandInfo, SlashCommandUi.ReparseAsync),
            new("Emotes",
                "The emotes from the wiki's Emotes page. Update reads the page again (a single page).",
                EmoteInfo, EmoteCache.ReparseWithDialogsAsync),
            new("Badges",
                "The badge list (badges-all.json) from hcvault.cityofheroes.dev. Update downloads it (one request).",
                BadgeInfo, SyncBadgesAsync),
            new("Powers",
                "The player archetypes, power sets and power names from City of Data (cod.uberguy.net), for the power lookup (References > Powers, and the Lookup buttons in PopMenu Hero). A copy is built into the program; Update downloads the current one (a few hundred small requests). A built-in table adds the Incarnate, Inspirations, Prestige, Temporary Powers and extra Epic / Inherent powers, whichever copy is used.",
                PowerInfoOf, SyncPowersAsync),
        };
    }

    public override string Title => "Update";

    public IReadOnlyList<UpdateRowViewModel> Rows { get; }

    // Nothing here is a setting: each update acts at once
    public override string? Save() => null;

    private static DateTime? FileDate(string path) => File.Exists(path) ? File.GetLastWriteTime(path) : null;

    private static UpdateInfo MacroImageInfo()
    {
        var builtIn = MacroImageCache.LoadBuiltIn();
        var cached = MacroImageCache.Load();
        // A cache that is just the unpacked built-in copy has the same date: only a later update counts as downloaded
        bool downloaded = cached is not null && (builtIn is null || cached.Updated != builtIn.Updated);
        return new UpdateInfo(builtIn?.Entries.Count, downloaded ? cached!.Entries.Count : null, downloaded ? cached!.Updated : null);
    }

    private static UpdateInfo SlashCommandInfo() =>
        new(SlashCommandCache.LoadBundled().Count,
            File.Exists(SlashCommandCache.FilePath) ? SlashCommandCache.Load().Count : null,
            FileDate(SlashCommandCache.FilePath));

    private static UpdateInfo EmoteInfo() =>
        new(EmoteCache.LoadBundled().Count,
            File.Exists(EmoteCache.FilePath) ? EmoteCache.Load().Count : null,
            FileDate(EmoteCache.FilePath));

    private static UpdateInfo BadgeInfo() =>
        new(BadgeCache.LoadBundled().Count,
            File.Exists(BadgeCache.FilePath) ? BadgeCache.Load().Count : null,
            FileDate(BadgeCache.FilePath));

    private static UpdateInfo PowerInfoOf()
    {
        var downloaded = PowerCache.LoadDownloaded();
        return new UpdateInfo(PowerCache.LoadBundled()?.Sets.Sum(s => s.Powers.Count),
                              downloaded?.Sets.Sum(s => s.Powers.Count),
                              downloaded is null ? null : FileDate(PowerCache.FilePath));
    }

    private static async Task SyncBadgesAsync(Window owner)
    {
        var result = await BadgeCache.DownloadAsync();
        await new MessageBox("Badges", result.Error is null
            ? $"Badges updated: {result.Badges:N0} badges."
            : "The badges could not be updated:\n" + result.Error).ShowDialog(owner);
    }

    private static async Task SyncPowersAsync(Window owner)
    {
        var result = await ProgressWindow.RunAsync(owner, "Powers", (progress, cancel) => PowerCache.DownloadAsync(progress, cancel));
        await new MessageBox("Powers", result.Cancelled ? "Stopped; the power list was not changed."
            : result.Error is not null ? "The powers could not be updated:\n" + result.Error
            : $"Powers updated: {result.Powers:N0} powers.").ShowDialog(owner);
    }
}
