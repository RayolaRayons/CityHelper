using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CityHelper.Services.Powers;

/// <summary>A power: its full name as used in game commands and menus (blaster_ranged.archery.blazing_arrow) and the name shown in game.</summary>
public sealed class PowerInfo
{
    public string Name { get; set; } = "";
    public string Display { get; set; } = "";
}

/// <summary>A power set (blaster_ranged.archery / "Archery") and its powers.</summary>
public sealed class PowerSetInfo
{
    public string Key { get; set; } = "";
    public string Display { get; set; } = "";
    public List<PowerInfo> Powers { get; set; } = new();
}

/// <summary>A player archetype and the keys of the power sets it can use, by group (Primary, Secondary, Pool, Epic, Inherent).</summary>
public sealed class PowerArchetypeInfo
{
    public string Name { get; set; } = "";
    public string Display { get; set; } = "";
    public Dictionary<string, List<string>> Groups { get; set; } = new();
}

/// <summary>The cached list: archetypes, their power sets and the powers in them. Pools are shared, so sets are kept once and referenced by key.</summary>
public sealed class PowerData
{
    public string Revision { get; set; } = "";
    public List<PowerSetInfo> Sets { get; set; } = new();
    public List<PowerArchetypeInfo> Archetypes { get; set; } = new();
}

public sealed record PowerDownloadResult(int Powers, string? Error, bool Cancelled = false);

/// <summary>
/// The player power names (archetype > power set > power), for looking a power up when editing menus. Only the names are
/// kept. The list is downloaded from the City of Data site (cod.uberguy.net) and kept in Cache\Powers beside the settings.
/// </summary>
public static class PowerCache
{
    /// <summary>The power set types, in the order the Type filter lists them (the last four come from the built-in table).</summary>
    public static readonly string[] GroupOrder =
        { "Primary", "Secondary", "Pool", "Epic", "Inherent", "Incarnate", "Inspirations", "Prestige", "Temporary Powers" };

    private const string DataUrl = "https://cod.uberguy.net/homecoming";
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    public static string Directory => Path.Combine(IniStore.DataDirectory, "Cache", "Powers");
    public static string FilePath => Path.Combine(Directory, "powers.json");

    private const string ResourceName = "CityHelper.Powers.json";

    /// <summary>
    /// The list to use: the downloaded one if there is one, otherwise the copy built into the program, with the built-in
    /// table of extra powers (<see cref="PowerExtras"/>) merged in.
    /// </summary>
    public static PowerData? Load()
    {
        var data = LoadDownloaded() ?? LoadBundled();
        if (data is not null)
            PowerExtras.Apply(data);
        return data;
    }

    /// <summary>The list downloaded into the cache as it was downloaded (without the built-in table), or null if there is none (or it can't be read).</summary>
    public static PowerData? LoadDownloaded()
    {
        try
        {
            return File.Exists(FilePath) ? Read(File.ReadAllText(FilePath)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The copy built into the program (Assets\Powers.json) as it is (without the built-in table), or null if it is missing.</summary>
    public static PowerData? LoadBundled()
    {
        using var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
        if (stream is null)
            return null;
        using var reader = new StreamReader(stream);
        return Read(reader.ReadToEnd());
    }

    private static PowerData? Read(string json)
    {
        try
        {
            var data = JsonSerializer.Deserialize<PowerData>(json, Json);
            return data is { Archetypes.Count: > 0 } ? data : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string Describe()
    {
        var data = Load();
        if (data is null)
            return "No power list available.";
        var text = $"{data.Sets.Sum(s => s.Powers.Count):N0} powers in {data.Sets.Count:N0} power sets";
        return File.Exists(FilePath)
            ? $"{text} (updated {File.GetLastWriteTime(FilePath):yyyy-MM-dd HH:mm})."
            : $"{text} (the copy built into the program).";
    }

    /// <summary>Downloads the archetypes, power sets and power names from City of Data and keeps them as the list to use.</summary>
    public static async Task<PowerDownloadResult> DownloadAsync(IProgress<(string Message, int Done, int Total)>? progress = null, CancellationToken cancel = default)
    {
        try
        {
            using var http = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(60) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("CityHelper");

            async Task<JsonElement> Get(string path)
            {
                using var doc = JsonDocument.Parse(await http.GetStringAsync($"{DataUrl}/{path}", cancel));
                return doc.RootElement.Clone();
            }

            progress?.Report(("Downloading the archetype list", 0, 0));
            var index = await Get("archetypes/index.json");
            var revision = index.TryGetProperty("revision", out var rev) ? rev.GetString() ?? "" : "";
            var atNames = index.GetProperty("player_archetypes").EnumerateArray().Select(e => e.GetString()!).ToList();

            // Each archetype names its primary, secondary and pool categories
            var archetypes = new List<PowerArchetypeInfo>();
            var categoryOf = new List<(PowerArchetypeInfo At, string Group, string Category)>();
            int atDone = 0;
            foreach (var name in atNames)
            {
                progress?.Report(($"Downloading archetype {name}", ++atDone, atNames.Count));
                var at = await Get($"archetypes/{name}.json");
                var info = new PowerArchetypeInfo { Name = name, Display = at.GetProperty("display_name").GetString() ?? name };
                archetypes.Add(info);
                foreach (var (group, property) in new[] { ("Primary", "primary_category"), ("Secondary", "secondary_category"), ("Pool", "power_pool_category") })
                    if (at.TryGetProperty(property, out var cat) && cat.GetString() is { Length: > 0 } category)
                        categoryOf.Add((info, group, category.ToLowerInvariant()));
            }

            // Each category lists its power sets (skipping the ones with requirements, as the site does)
            var setKeys = new Dictionary<string, List<string>>();   // category -> set keys
            var setDisplay = new Dictionary<string, string>();
            var categories = categoryOf.Select(c => c.Category).Distinct().ToList();
            int catDone = 0;
            foreach (var category in categories)
            {
                progress?.Report(($"Downloading power category {category}", ++catDone, categories.Count));
                var cat = await Get($"powers/{category}/index.json");
                var skip = cat.TryGetProperty("powersets_with_requirements", out var req) && req.ValueKind == JsonValueKind.Array
                    ? req.EnumerateArray().Select(e => e.GetString()?.ToLowerInvariant()).ToHashSet()
                    : new HashSet<string?>();
                var keys = new List<string>();
                var names = cat.GetProperty("powerset_names").EnumerateArray().Select(e => e.GetString()!.ToLowerInvariant()).ToList();
                var displays = cat.GetProperty("powerset_display_names").EnumerateArray().Select(e => e.GetString() ?? "").ToList();
                for (int i = 0; i < names.Count; i++)
                {
                    if (skip.Contains(names[i]))
                        continue;
                    keys.Add(names[i]);
                    setDisplay[names[i]] = i < displays.Count ? displays[i] : names[i];
                }
                setKeys[category] = keys;
            }
            foreach (var (at, group, category) in categoryOf)
                at.Groups[group] = new List<string>(setKeys[category]);

            // The powers of every power set, a few requests at a time
            var sets = new Dictionary<string, PowerSetInfo>();
            var all = setKeys.Values.SelectMany(k => k).Distinct().ToList();
            int done = 0;
            using var gate = new SemaphoreSlim(8);
            await Task.WhenAll(all.Select(async key =>
            {
                await gate.WaitAsync(cancel);
                try
                {
                    var set = await Get($"powers/{key.Replace('.', '/')}/index.json");
                    var info = new PowerSetInfo { Key = key, Display = setDisplay[key] };
                    var powerNames = set.GetProperty("power_names").EnumerateArray().Select(e => e.GetString()!.ToLowerInvariant()).ToList();
                    var powerDisplays = set.GetProperty("power_display_names").EnumerateArray().Select(e => e.GetString() ?? "").ToList();
                    for (int i = 0; i < powerNames.Count; i++)
                        info.Powers.Add(new PowerInfo { Name = powerNames[i], Display = i < powerDisplays.Count ? powerDisplays[i] : powerNames[i] });
                    lock (sets) sets[key] = info;
                    progress?.Report(($"Downloading power set {key}", Interlocked.Increment(ref done), all.Count));
                }
                finally
                {
                    gate.Release();
                }
            }));

            // Epic and inherent powers are not in the categories: they come from one list of every power by archetype
            progress?.Report(("Downloading the epic and inherent powers", 0, 0));
            var byAt = await Get("powers_by_at.json");
            foreach (var at in archetypes)
            {
                if (!byAt.TryGetProperty(at.Name, out var list))
                    continue;
                foreach (var entry in list.EnumerateArray())
                {
                    var display = entry[0].GetString() ?? "";          // "Epic.Dark Mastery.Murky Cloud"
                    var full = (entry[1].GetString() ?? "").ToLowerInvariant();
                    var group = full.StartsWith("epic.") ? "Epic" : full.StartsWith("inherent.") ? "Inherent" : null;
                    var parts = display.Split('.');
                    if (group is null || parts.Length < 3)
                        continue;
                    var key = string.Join('.', full.Split('.').Take(2));
                    lock (sets)
                    {
                        if (!sets.TryGetValue(key, out var set))
                            sets[key] = set = new PowerSetInfo { Key = key, Display = parts[1] };
                        if (!set.Powers.Any(p => p.Name == full))
                            set.Powers.Add(new PowerInfo { Name = full, Display = parts[2] });
                    }
                    if (!at.Groups.TryGetValue(group, out var keys))
                        at.Groups[group] = keys = new List<string>();
                    if (!keys.Contains(key))
                        keys.Add(key);
                }
            }

            var data = new PowerData
            {
                Revision = revision,
                Archetypes = archetypes.OrderBy(a => a.Display, StringComparer.OrdinalIgnoreCase).ToList(),
                Sets = sets.Values.OrderBy(s => s.Key, StringComparer.Ordinal).ToList(),
            };
            if (data.Sets.Count == 0)
                return new PowerDownloadResult(0, "The download had no powers.");

            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(data, Json));
            return new PowerDownloadResult(data.Sets.Sum(s => s.Powers.Count), null);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            return new PowerDownloadResult(0, null, Cancelled: true);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException
                                      or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return new PowerDownloadResult(0, ex.Message);
        }
    }
}
