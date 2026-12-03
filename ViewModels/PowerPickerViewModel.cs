using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CityHelper.Services;
using CityHelper.Services.Powers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CityHelper.ViewModels;

/// <summary>An entry of a filter list: a value, or "All ..." (Key is null).</summary>
public sealed record PowerFilterChoice(string? Key, string Display)
{
    public override string ToString() => Display;
}

/// <summary>A power as the picker lists it.</summary>
public sealed class PowerRow
{
    public required string Name { get; init; }
    public required string Display { get; init; }
    public required string SetDisplay { get; init; }
    public required string Group { get; init; }
    public required string ArchetypeText { get; set; }

    /// <summary>"Archery  ·  Primary  ·  Blaster"</summary>
    public string Detail => $"{SetDisplay}  ·  {Group}  ·  {ArchetypeText}";
}

/// <summary>
/// Search the cached player powers by drilling down. The first level is the category: Archetype, or one of the types that
/// belong to no archetype (Pool, Epic, Inherent, Incarnate, Inspirations, Prestige, Temporary Powers). For Archetype the
/// archetype comes next, and once one is chosen Primary or Secondary; then the power set, which is the last level; and a
/// search of the names throughout. Power sets with "_silent" in their internal name are hidden.
/// It is the References > Powers tab (a row's Copy Name) and, with <see cref="IsPicker"/>, the Lookup window of PopMenu Hero
/// (a row's Select).
/// </summary>
public sealed partial class PowerPickerViewModel : ViewModelBase, IStatusSource
{
    private const int MaxRows = 2000;

    /// <summary>The first-level category whose powers belong to an archetype (its Primary and Secondary sets).</summary>
    public const string ArchetypeCategory = "Archetype";

    private sealed record Flat(string AtName, string AtDisplay, string Group, string SetKey, string SetDisplay, string Name, string Display);

    private List<Flat> _flat = new();
    private PowerData? _data;
    private bool _loading;

    public PowerPickerViewModel()
    {
        Load();
    }

    /// <summary>First level: everything, the archetype powers, or one of the types that belong to no archetype.</summary>
    public IReadOnlyList<PowerFilterChoice> Categories { get; } =
        new[] { new PowerFilterChoice(null, "All categories"), new PowerFilterChoice(ArchetypeCategory, "Archetype") }
            .Concat(PowerCache.GroupOrder.Where(g => g is not ("Primary" or "Secondary")).Select(g => new PowerFilterChoice(g, g)))
            .ToList();

    /// <summary>For the Archetype category, after an archetype is chosen.</summary>
    public IReadOnlyList<PowerFilterChoice> Kinds { get; } =
        new[] { new PowerFilterChoice(null, "Primary and Secondary"), new PowerFilterChoice("Primary", "Primary"), new PowerFilterChoice("Secondary", "Secondary") };

    public IReadOnlyList<PowerFilterChoice> Archetypes { get; private set; } = new[] { new PowerFilterChoice(null, "All archetypes") };

    /// <summary>The last level: the power sets that the levels above leave.</summary>
    public IReadOnlyList<PowerFilterChoice> PowerSets { get; private set; } = new[] { new PowerFilterChoice(null, "All power sets") };

    public IReadOnlyList<PowerRow> Rows { get; private set; } = Array.Empty<PowerRow>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowArchetype), nameof(ShowKind), nameof(ShowPowerSets))]
    private PowerFilterChoice? _selectedCategory;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowKind), nameof(ShowPowerSets))]
    private PowerFilterChoice? _selectedArchetype;

    [ObservableProperty] private PowerFilterChoice? _selectedKind;
    [ObservableProperty] private PowerFilterChoice? _selectedPowerSet;
    [ObservableProperty] private string _search = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusBarText))]
    private string _countText = "";

    [ObservableProperty] private string _statusText = "";

    // Each level is shown only when the one above it has been decided
    private bool IsArchetypeCategory => SelectedCategory?.Key == ArchetypeCategory;

    /// <summary>The archetype filter: only for the Archetype category.</summary>
    public bool ShowArchetype => IsArchetypeCategory;

    /// <summary>The Primary / Secondary filter: only once an archetype is chosen.</summary>
    public bool ShowKind => IsArchetypeCategory && SelectedArchetype?.Key is not null;

    /// <summary>The power set filter: once a category is chosen (and, for Archetype, an archetype).</summary>
    public bool ShowPowerSets => SelectedCategory?.Key is { } category && (category != ArchetypeCategory || SelectedArchetype?.Key is not null);

    public bool HasData => _data is not null;

    /// <summary>True in PopMenu Hero's Lookup window, where a row is selected to fill a field; otherwise a row's name is copied.</summary>
    public bool IsPicker { get; init; }

    public bool IsLookup => !IsPicker;

    public string HelpText => IsPicker
        ? "Select puts the power's name (for example blaster_ranged.archery.blazing_arrow) into the field."
        : "Copy Name copies the name as it is shown in the game (Blazing Arrow). Copy System Name copies the full name the game uses (blaster_ranged.archery.blazing_arrow), as used in Power Ready and Power Owned.";

    /// <summary>Shown at the right of the main status bar while this lookup is on screen.</summary>
    public string StatusBarText => CountText;

    /// <summary>F5 / Refresh: reads the power list again (after an update in Options).</summary>
    [RelayCommand]
    private void Refresh() => Load();

    // A choice at one level clears the levels below it, so they never show a choice that no longer applies
    partial void OnSelectedCategoryChanged(PowerFilterChoice? value) { if (!_loading) { ClearBelow(archetype: true); Refilter(); } }
    partial void OnSelectedArchetypeChanged(PowerFilterChoice? value) { if (!_loading) { ClearBelow(archetype: false); Refilter(); } }
    partial void OnSelectedKindChanged(PowerFilterChoice? value) { if (!_loading) { ClearBelow(archetype: false, kind: false); Refilter(); } }
    partial void OnSelectedPowerSetChanged(PowerFilterChoice? value) => ApplyFilter();
    partial void OnSearchChanged(string value) => ApplyFilter();

    private void ClearBelow(bool archetype, bool kind = true)
    {
        _loading = true;
        if (archetype)
            SelectedArchetype = Archetypes[0];
        if (kind)
            SelectedKind = Kinds[0];
        SelectedPowerSet = null;
        _loading = false;
    }

    private void Refilter()
    {
        RebuildPowerSets();
        ApplyFilter();
    }

    /// <summary>A set that is not meant to be picked (the silent copies of the Incarnate powers).</summary>
    private static bool IsSilent(string key, string display) =>
        key.Contains("_silent", StringComparison.OrdinalIgnoreCase) || display.Contains("_silent", StringComparison.OrdinalIgnoreCase);

    private void Load()
    {
        _data = PowerCache.Load();
        OnPropertyChanged(nameof(HasData));

        _flat = new List<Flat>();
        if (_data is not null)
        {
            var sets = _data.Sets.Where(s => !IsSilent(s.Key, s.Display)).ToDictionary(s => s.Key);
            foreach (var at in _data.Archetypes)
                foreach (var group in PowerCache.GroupOrder)
                    if (at.Groups.TryGetValue(group, out var keys))
                        foreach (var key in keys)
                            if (sets.TryGetValue(key, out var set))
                                foreach (var power in set.Powers)
                                    _flat.Add(new Flat(at.Name, at.Display, group, key, set.Display, power.Name, power.Display));
        }

        _loading = true;
        Archetypes = new[] { new PowerFilterChoice(null, "All archetypes") }
            .Concat((_data?.Archetypes ?? new()).Select(a => new PowerFilterChoice(a.Name, a.Display))).ToList();
        OnPropertyChanged(nameof(Archetypes));
        SelectedCategory = Categories[0];
        SelectedArchetype = Archetypes[0];
        SelectedKind = Kinds[0];
        SelectedPowerSet = null;
        _loading = false;

        Refilter();
        if (_data is null)
            StatusText = "No power list yet. Update it under Options > Update.";
    }

    /// <summary>Whether a power is in the category, archetype and Primary / Secondary that are chosen.</summary>
    private bool Matches(Flat f)
    {
        var category = SelectedCategory?.Key;
        if (category is null)
            return true;
        if (category != ArchetypeCategory)
            return f.Group == category;

        if (f.Group is not ("Primary" or "Secondary"))
            return false;
        if (SelectedArchetype?.Key is { } archetype && f.AtName != archetype)
            return false;
        return SelectedKind?.Key is not { } kind || f.Group == kind;
    }

    /// <summary>
    /// The power sets the chosen levels leave. Sets with the same name (Earth Mastery as earth_mastery and as stone_mastery,
    /// the many Mace Masteries) are one entry; it is chosen by its name and shows the powers of all of them.
    /// </summary>
    private void RebuildPowerSets()
    {
        var choices = _flat.Where(Matches).Select(f => f.SetDisplay).Distinct(StringComparer.OrdinalIgnoreCase)
                           .OrderBy(d => d, StringComparer.OrdinalIgnoreCase)
                           .Select(d => new PowerFilterChoice(d, d));

        PowerSets = new[] { new PowerFilterChoice(null, "All power sets") }.Concat(choices).ToList();
        OnPropertyChanged(nameof(PowerSets));
        _loading = true;
        SelectedPowerSet = PowerSets[0];
        _loading = false;
    }

    private void ApplyFilter()
    {
        if (_loading)
            return;
        var text = Search.Trim();
        var set = SelectedPowerSet?.Key;

        var matches = _flat.Where(f => Matches(f) && (set is null || string.Equals(f.SetDisplay, set, StringComparison.OrdinalIgnoreCase))
                                       && (text.Length == 0
                                           || f.Display.Contains(text, StringComparison.OrdinalIgnoreCase)
                                           || f.SetDisplay.Contains(text, StringComparison.OrdinalIgnoreCase)
                                           || f.Name.Contains(text, StringComparison.OrdinalIgnoreCase)));

        // Pools and the like are the same for every archetype: one row per power, listing the archetypes that have it
        var rows = matches.GroupBy(f => (f.Name, f.Group)).Select(g =>
        {
            var first = g.First();
            var ats = g.Select(x => x.AtDisplay).Distinct().ToList();
            return new PowerRow
            {
                Name = first.Name, Display = first.Display, SetDisplay = first.SetDisplay, Group = first.Group,
                ArchetypeText = ats.Count == (_data?.Archetypes.Count ?? 0) && ats.Count > 1 ? "All archetypes" : string.Join(", ", ats),
            };
        });
        if (text.Length > 0)
            rows = rows.OrderBy(r => r.Display.StartsWith(text, StringComparison.OrdinalIgnoreCase) ? 0 : r.Display.Contains(text, StringComparison.OrdinalIgnoreCase) ? 1 : 2)
                       .ThenBy(r => r.Display, StringComparer.OrdinalIgnoreCase);
        else
            rows = rows.OrderBy(r => r.SetDisplay, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Group);

        var all = rows.ToList();
        Rows = all.Take(MaxRows).ToList();
        OnPropertyChanged(nameof(Rows));
        CountText = all.Count > MaxRows ? $"First {MaxRows:N0} of {all.Count:N0} powers - narrow the search" : $"{all.Count:N0} powers";
    }

    /// <summary>Downloads the power list from City of Data when there is none yet (updating it later is under Options > Update).</summary>
    public async Task DownloadFirstTimeAsync()
    {
        // Said in the status bar (what is being downloaded and how many of how many) as well as here
        StatusText = "Downloading the power list...";
        var result = await PowerCache.DownloadAsync(new Progress<(string Message, int Done, int Total)>(p =>
        {
            StatusText = p.Total > 0 ? $"{p.Message} ({p.Done:N0} of {p.Total:N0})" : p.Message;
            AppStatus.Report("Powers", p.Message, p.Done, p.Total);
        }));
        AppStatus.Clear();
        if (result.Error is not null)
        {
            StatusText = "The power list could not be updated: " + result.Error;
            return;
        }
        Load();
        StatusText = $"Powers updated: {result.Powers:N0} powers.";
    }
}
