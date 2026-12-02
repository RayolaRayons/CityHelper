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

/// <summary>Search the cached player powers by archetype, power set type (primary, secondary, pool, epic, inherent), power set and name.</summary>
public sealed partial class PowerPickerViewModel : ViewModelBase
{
    private const int MaxRows = 2000;

    private sealed record Flat(string AtName, string AtDisplay, string Group, string SetKey, string SetDisplay, string Name, string Display);

    private List<Flat> _flat = new();
    private PowerData? _data;
    private bool _loading;

    public PowerPickerViewModel()
    {
        Load();
    }

    public IReadOnlyList<PowerFilterChoice> Archetypes { get; private set; } = new[] { new PowerFilterChoice(null, "All archetypes") };
    public IReadOnlyList<PowerFilterChoice> Types { get; private set; } = new[] { new PowerFilterChoice(null, "All types") };
    public IReadOnlyList<PowerFilterChoice> PowerSets { get; private set; } = new[] { new PowerFilterChoice(null, "All power sets") };
    public IReadOnlyList<PowerRow> Rows { get; private set; } = Array.Empty<PowerRow>();

    [ObservableProperty] private PowerFilterChoice? _selectedArchetype;
    [ObservableProperty] private PowerFilterChoice? _selectedType;
    [ObservableProperty] private PowerFilterChoice? _selectedPowerSet;
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private string _countText = "";
    [ObservableProperty] private string _statusText = "";

    public bool HasData => _data is not null;

    partial void OnSelectedArchetypeChanged(PowerFilterChoice? value) { RebuildPowerSets(); ApplyFilter(); }
    partial void OnSelectedTypeChanged(PowerFilterChoice? value) { RebuildPowerSets(); ApplyFilter(); }
    partial void OnSelectedPowerSetChanged(PowerFilterChoice? value) => ApplyFilter();
    partial void OnSearchChanged(string value) => ApplyFilter();

    private void Load()
    {
        _data = PowerCache.Load();
        OnPropertyChanged(nameof(HasData));

        _flat = new List<Flat>();
        if (_data is not null)
        {
            var sets = _data.Sets.ToDictionary(s => s.Key);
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
        Types = new[] { new PowerFilterChoice(null, "All types") }
            .Concat(PowerCache.GroupOrder.Select(g => new PowerFilterChoice(g, g))).ToList();
        OnPropertyChanged(nameof(Archetypes));
        OnPropertyChanged(nameof(Types));
        SelectedArchetype = Archetypes[0];
        SelectedType = Types[0];
        _loading = false;

        RebuildPowerSets();
        ApplyFilter();
        if (_data is null)
            StatusText = "No power list yet. Update it under Options > Update.";
    }

    /// <summary>The power sets of the chosen archetype and type.</summary>
    private void RebuildPowerSets()
    {
        if (_loading)
            return;
        var keep = SelectedPowerSet?.Key;
        var sets = _flat.Where(f => MatchesAt(f) && MatchesType(f))
                        .Select(f => (f.SetKey, f.SetDisplay)).Distinct()
                        .OrderBy(s => s.SetDisplay, StringComparer.OrdinalIgnoreCase)
                        .Select(s => new PowerFilterChoice(s.SetKey, s.SetDisplay));
        PowerSets = new[] { new PowerFilterChoice(null, "All power sets") }.Concat(sets).ToList();
        OnPropertyChanged(nameof(PowerSets));
        _loading = true;
        SelectedPowerSet = PowerSets.FirstOrDefault(s => s.Key == keep) ?? PowerSets[0];
        _loading = false;
    }

    private bool MatchesAt(Flat f) => SelectedArchetype?.Key is not { } at || f.AtName == at;
    private bool MatchesType(Flat f) => SelectedType?.Key is not { } type || f.Group == type;

    private void ApplyFilter()
    {
        if (_loading)
            return;
        var text = Search.Trim();
        var set = SelectedPowerSet?.Key;

        var matches = _flat.Where(f => MatchesAt(f) && MatchesType(f) && (set is null || f.SetKey == set)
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
