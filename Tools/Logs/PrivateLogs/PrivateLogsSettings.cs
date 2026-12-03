using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CityHelper.Services;

namespace CityHelper.Tools.Logs.PrivateLogs;

/// <summary>
/// The Private tab's toggles (which parts of each message are shown) and when each folder's private logs were last scanned
/// for characters, in the [PrivateLogs.*] sections of CityHelper.ini.
/// </summary>
public sealed class PrivateLogsSettings
{
    public bool ShowDates { get; set; }
    public bool ShowTimes { get; set; } = true;
    public bool ShowNames { get; set; } = true;

    /// <summary>Tells you sent (the lines that start with --&gt;).</summary>
    public bool ShowSent { get; set; } = true;

    /// <summary>Messages from the other person.</summary>
    public bool ShowReceived { get; set; } = true;

    // The time (UTC) each private logs folder was last scanned for characters
    private readonly Dictionary<string, DateTime> _lastScans = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>When the folder was last scanned for characters (UTC), or null if it never was.</summary>
    public DateTime? LastScanUtc(string directory) => _lastScans.TryGetValue(Key(directory), out var t) ? t : null;

    /// <summary>Records the time a scan of the folder started (anything modified after it is still to be scanned).</summary>
    public void SetLastScan(string directory, DateTime utc) => _lastScans[Key(directory)] = utc.ToUniversalTime();

    private static string Key(string directory) => directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    public static PrivateLogsSettings Load(string? path = null)
    {
        var s = new PrivateLogsSettings();
        var lines = IniStore.ReadLines("PrivateLogs", "privatelogs.ini", path);
        if (lines is null)
            return s;

        var folders = new Dictionary<string, string>();
        var times = new Dictionary<string, DateTime>();
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            int eq = line.IndexOf('=');
            if (line.Length == 0 || line[0] is '#' or ';' or '[' || eq < 0)
                continue;
            var key = line[..eq].Trim().ToLowerInvariant();
            var value = line[(eq + 1)..].Trim();
            bool on = value.Equals("true", StringComparison.OrdinalIgnoreCase);
            switch (key)
            {
                case "show_dates": s.ShowDates = on; break;
                case "show_times": s.ShowTimes = on; break;
                case "show_names": s.ShowNames = on; break;
                case "show_sent": s.ShowSent = on; break;
                case "show_received": s.ShowReceived = on; break;
                default:
                    // scan1_folder / scan1_time: a pair per folder
                    if (key.StartsWith("scan", StringComparison.Ordinal) && key.EndsWith("_folder", StringComparison.Ordinal))
                        folders[key[4..^7]] = value;
                    else if (key.StartsWith("scan", StringComparison.Ordinal) && key.EndsWith("_time", StringComparison.Ordinal)
                             && DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t))
                        times[key[4..^5]] = t;
                    break;
            }
        }
        foreach (var (id, folder) in folders)
            if (times.TryGetValue(id, out var time))
                s.SetLastScan(folder, time);
        return s;
    }

    public void Save(string? path = null)
    {
        var sb = new StringBuilder();
        sb.Append("[Display]\n");
        sb.Append("show_dates = ").Append(B(ShowDates)).Append('\n');
        sb.Append("show_times = ").Append(B(ShowTimes)).Append('\n');
        sb.Append("show_names = ").Append(B(ShowNames)).Append('\n');
        sb.Append("show_sent = ").Append(B(ShowSent)).Append('\n');
        sb.Append("show_received = ").Append(B(ShowReceived)).Append("\n\n");

        sb.Append("[Scans]\n");
        int n = 1;
        foreach (var (folder, time) in _lastScans.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
        {
            sb.Append("scan").Append(n).Append("_folder = ").Append(folder).Append('\n');
            sb.Append("scan").Append(n).Append("_time = ").Append(time.ToString("o", CultureInfo.InvariantCulture)).Append('\n');
            n++;
        }
        IniStore.WriteText("PrivateLogs", sb.ToString(), path);
    }

    private static string B(bool b) => b ? "true" : "false";
}
