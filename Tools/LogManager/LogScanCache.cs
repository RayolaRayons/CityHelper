using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CityHelper.Services;

namespace CityHelper.Tools.LogManager;

/// <summary>What a scan found in one log: how many lines Cleanup, Insert Channels and Fix System would change.</summary>
public sealed class LogScanEntry
{
    public long Length { get; set; }
    public long ModifiedUtcTicks { get; set; }

    /// <summary>The channels kept at the time of the scan (the cleanup count depends on them).</summary>
    public string ChannelKey { get; set; } = "";

    public int Cleanup { get; set; }
    public int Insert { get; set; }
    public int Fix { get; set; }
    public DateTime ScannedUtc { get; set; }
}

/// <summary>
/// The scan results of the logs, kept in Cache\LogManager\scan.json beside the settings. A result is used only while the
/// file still has the size and time it had when it was scanned.
/// </summary>
public static class LogScanCache
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private static readonly object Gate = new();
    private static Dictionary<string, LogScanEntry>? _entries;

    public static string FilePath => Path.Combine(IniStore.DataDirectory, "Cache", "LogManager", "scan.json");

    public static string ChannelKey(IReadOnlySet<LogChannel> keep) =>
        string.Join(",", keep.Select(c => (int)c).OrderBy(i => i));

    /// <summary>The saved result for the file, or null if it was never scanned or has changed since.</summary>
    public static LogScanEntry? Get(FileInfo file, string channelKey)
    {
        lock (Gate)
        {
            if (!Entries().TryGetValue(file.FullName, out var e) || e.Length != file.Length ||
                e.ModifiedUtcTicks != file.LastWriteTimeUtc.Ticks)
                return null;
            if (e.ChannelKey == channelKey)
                return e;
            // Scanned with other channels kept: the cleanup count is out of date, the others still hold
            return null;
        }
    }

    public static void Set(IEnumerable<(FileInfo File, LogScanEntry Entry)> results)
    {
        lock (Gate)
        {
            var entries = Entries();
            foreach (var (file, entry) in results)
                entries[file.FullName] = entry;
            Save(entries);
        }
    }

    private static Dictionary<string, LogScanEntry> Entries()
    {
        if (_entries != null)
            return _entries;
        _entries = new Dictionary<string, LogScanEntry>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(FilePath) &&
                JsonSerializer.Deserialize<Dictionary<string, LogScanEntry>>(File.ReadAllText(FilePath)) is { } loaded)
                foreach (var (key, value) in loaded)
                    _entries[key] = value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // an unreadable cache is simply rebuilt by the next scan
        }
        return _entries;
    }

    private static void Save(Dictionary<string, LogScanEntry> entries)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            // Forget files that are gone, so the cache doesn't grow forever
            foreach (var gone in entries.Keys.Where(k => !File.Exists(k)).ToList())
                entries.Remove(gone);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(entries, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // the results are still shown; they are just not kept
        }
    }
}
