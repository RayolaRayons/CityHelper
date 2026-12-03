using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace CityHelper.Services.Powers;

/// <summary>One power of the built-in table (Assets\powers_table.csv): its type, power set, and names.</summary>
public sealed record PowerExtra(string Group, string SetKey, string SetDisplay, string Name, string Display);

/// <summary>
/// The built-in table of powers that the City of Data download does not list per archetype: the Incarnate, Inspirations,
/// Prestige and Temporary Powers sets, and the powers of the Epic, Inherent and Pool sets that the archetype pages leave
/// out. It is merged into the power list when the list is loaded, so a downloaded list (Options > Update) keeps it.
/// The columns are category, powerset, powerset_display_name, power_name (category.powerset.power), power_display_name.
/// </summary>
public static class PowerExtras
{
    private const string ResourceName = "CityHelper.PowersTable.csv";
    private static List<PowerExtra>? _all;

    /// <summary>The built-in table, read once.</summary>
    public static IReadOnlyList<PowerExtra> All => _all ??= Parse(ReadResource());

    /// <summary>The power set type shown in the Type filter for a category of the table ("Temporary_Powers" is "Temporary Powers").</summary>
    public static string GroupOf(string category) => category.Trim().Replace('_', ' ');

    /// <summary>Reads the table's text. A row with too few columns, or a power name without a set, is left out.</summary>
    public static List<PowerExtra> Parse(string csv)
    {
        var extras = new List<PowerExtra>();
        bool header = true;
        foreach (var fields in Rows(csv))
        {
            if (header)
            {
                header = false;
                continue;
            }
            if (fields.Count < 5 || fields[3].Trim().Split('.').Length < 3)
                continue;

            var name = fields[3].Trim().ToLowerInvariant();
            var setKey = string.Join('.', name.Split('.').Take(2));
            var setDisplay = fields[2].Trim().Length > 0 ? fields[2].Trim() : fields[1].Trim();
            extras.Add(new PowerExtra(GroupOf(fields[0]), setKey, setDisplay, name, fields[4].Trim()));
        }
        return extras;
    }

    /// <summary>Adds the built-in table to a power list.</summary>
    public static void Apply(PowerData data) => Apply(data, All);

    /// <summary>
    /// Adds the extras to the list. A set that is already there only gets the powers it is missing. A set that is new is
    /// given to every archetype under its type: these sets (Incarnate, Inspirations, Prestige, Temporary Powers...) are
    /// not tied to one archetype, the way the pools are not.
    /// </summary>
    public static void Apply(PowerData data, IEnumerable<PowerExtra> extras)
    {
        var sets = data.Sets.ToDictionary(s => s.Key, StringComparer.OrdinalIgnoreCase);
        var known = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var created = new List<(string Key, string Group)>();

        foreach (var x in extras)
        {
            if (!sets.TryGetValue(x.SetKey, out var set))
            {
                set = new PowerSetInfo { Key = x.SetKey, Display = x.SetDisplay };
                data.Sets.Add(set);
                sets[x.SetKey] = set;
                created.Add((x.SetKey, x.Group));
            }
            if (!known.TryGetValue(x.SetKey, out var names))
                known[x.SetKey] = names = set.Powers.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (names.Add(x.Name))
                set.Powers.Add(new PowerInfo { Name = x.Name, Display = x.Display });
        }

        foreach (var (key, group) in created)
            foreach (var archetype in data.Archetypes)
            {
                if (!archetype.Groups.TryGetValue(group, out var keys))
                    archetype.Groups[group] = keys = new List<string>();
                if (!keys.Contains(key))
                    keys.Add(key);
            }
    }

    private static string ReadResource()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
        if (stream is null)
            return "";
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>The rows of a CSV text, each as its fields. Quoted fields (with commas, "" for a quote, or line breaks) work.</summary>
    private static IEnumerable<List<string>> Rows(string text)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        bool quoted = false, any = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else field.Append(c);
                continue;
            }
            switch (c)
            {
                case '"': quoted = true; any = true; break;
                case ',': fields.Add(field.ToString()); field.Clear(); any = true; break;
                case '\r': break;
                case '\n':
                    if (any || field.Length > 0)
                    {
                        fields.Add(field.ToString());
                        yield return fields;
                    }
                    fields = new List<string>();
                    field.Clear();
                    any = false;
                    break;
                default: field.Append(c); any = true; break;
            }
        }
        if (any || field.Length > 0)
        {
            fields.Add(field.ToString());
            yield return fields;
        }
    }
}
