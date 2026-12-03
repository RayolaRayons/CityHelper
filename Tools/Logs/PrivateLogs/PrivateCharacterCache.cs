using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CityHelper.Services;

namespace CityHelper.Tools.Logs.PrivateLogs;

/// <summary>The character names found in one private log, and the size and time the file had when it was read.</summary>
public sealed class PrivateFileNames
{
    public long Length { get; set; }
    public long ModifiedUtcTicks { get; set; }
    public List<string> Names { get; set; } = new();
}

/// <summary>A character and the account (the private log file) it was seen in.</summary>
public sealed record CharacterMatch(string Character, string Account)
{
    public string Display => $"{Character}  →  {Account}";
}

/// <summary>
/// Which characters each private log holds, kept in Cache\PrivateLogs\characters.json beside the settings, so a character
/// can be found without reading thousands of files. An entry counts only while its file has the size and time it had when
/// it was read.
/// </summary>
public sealed class PrivateCharacterCache
{
    private static PrivateCharacterCache? _default;
    private static readonly JsonSerializerOptions Json = new();

    private readonly string _filePath;
    private readonly object _gate = new();
    private Dictionary<string, PrivateFileNames>? _entries;

    public PrivateCharacterCache(string filePath) => _filePath = filePath;

    public static PrivateCharacterCache Default =>
        _default ??= new PrivateCharacterCache(Path.Combine(IniStore.DataDirectory, "Cache", "PrivateLogs", "characters.json"));

    public string FilePath => _filePath;

    /// <summary>The saved names of the file, or null if it was never read or has changed since.</summary>
    public IReadOnlyList<string>? NamesOf(FileInfo file)
    {
        lock (_gate)
            return Entries().TryGetValue(file.FullName, out var e) && e.Length == file.Length && e.ModifiedUtcTicks == file.LastWriteTimeUtc.Ticks
                ? e.Names : null;
    }

    /// <summary>
    /// Keeps the results, and forgets the files of <paramref name="directory"/> that are no longer in
    /// <paramref name="present"/> (so the cache doesn't keep people whose files are gone).
    /// </summary>
    public void Set(string directory, IEnumerable<(FileInfo File, IReadOnlyList<string> Names)> results, IReadOnlyCollection<string> present)
    {
        lock (_gate)
        {
            var entries = Entries();
            foreach (var (file, names) in results)
                entries[file.FullName] = new PrivateFileNames { Length = file.Length, ModifiedUtcTicks = file.LastWriteTimeUtc.Ticks, Names = names.ToList() };

            var keep = new HashSet<string>(present, StringComparer.OrdinalIgnoreCase);
            foreach (var gone in entries.Keys.Where(k => InDirectory(directory, k) && !keep.Contains(k)).ToList())
                entries.Remove(gone);
            Save(entries);
        }
    }

    /// <summary>Keeps the names of one log (read when it was opened), so a log that changed since the last scan is up to date.</summary>
    public void Update(FileInfo file, IReadOnlyList<string> names)
    {
        lock (_gate)
        {
            var entries = Entries();
            entries[file.FullName] = new PrivateFileNames { Length = file.Length, ModifiedUtcTicks = file.LastWriteTimeUtc.Ticks, Names = names.ToList() };
            Save(entries);
        }
    }

    /// <summary>How many private logs of the folder are in the cache, and how many different characters they hold.</summary>
    public (int Files, int Characters) Summary(string directory)
    {
        lock (_gate)
        {
            var mine = Entries().Where(kv => InDirectory(directory, kv.Key)).ToList();
            return (mine.Count, mine.SelectMany(kv => kv.Value.Names).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
    }

    /// <summary>The characters whose name contains the text, with the account they were seen in; the best matches first.</summary>
    public List<CharacterMatch> Find(string directory, string text, int max = 300)
    {
        text = text.Trim();
        if (text.Length == 0)
            return new List<CharacterMatch>();
        lock (_gate)
        {
            var found = new List<CharacterMatch>();
            foreach (var (path, entry) in Entries().Where(kv => InDirectory(directory, kv.Key)))
            {
                var account = Path.GetFileNameWithoutExtension(path);
                foreach (var name in entry.Names.Where(n => n.Contains(text, StringComparison.OrdinalIgnoreCase)))
                    found.Add(new CharacterMatch(name, account));
            }
            return found
                .Distinct()
                .OrderBy(m => m.Character.Equals(text, StringComparison.OrdinalIgnoreCase) ? 0 : m.Character.StartsWith(text, StringComparison.OrdinalIgnoreCase) ? 1 : 2)
                .ThenBy(m => m.Character, StringComparer.OrdinalIgnoreCase)
                .ThenBy(m => m.Account, StringComparer.OrdinalIgnoreCase)
                .Take(max).ToList();
        }
    }

    private static bool InDirectory(string directory, string path) =>
        string.Equals(Path.GetDirectoryName(path), directory.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);

    private Dictionary<string, PrivateFileNames> Entries()
    {
        if (_entries != null)
            return _entries;
        _entries = new Dictionary<string, PrivateFileNames>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(_filePath) && JsonSerializer.Deserialize<Dictionary<string, PrivateFileNames>>(File.ReadAllText(_filePath)) is { } loaded)
                foreach (var (key, value) in loaded)
                    _entries[key] = value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // an unreadable cache is simply rebuilt by the next scan
        }
        return _entries;
    }

    private void Save(Dictionary<string, PrivateFileNames> entries)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(entries, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // the results are still used this time; they are just not kept
        }
    }
}
