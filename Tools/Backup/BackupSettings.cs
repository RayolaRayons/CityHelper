using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CityHelper.Services;
using CityHelper.Tools.ConfigSync;

namespace CityHelper.Tools.Backup;

/// <summary>
/// Backup options in the [Backup.*] sections of CityHelper.ini: where backups go. Which items a backup contains is chosen
/// per installation, beside the Config Sync items (<see cref="EnvironmentSettings.BackupItems"/>).
/// </summary>
public sealed class BackupSettings
{
    /// <summary>Blank means the default location (Config Sync's sync folder, in a folder called Backup).</summary>
    public string Location { get; set; } = "";

    /// <summary>Config Sync's folder for the default environment with "Backup" added; without one, Backup beside the settings file.</summary>
    public static string DefaultLocation(AppState state)
    {
        var sync = LoadSync(state);
        var folder = sync.Find(sync.DefaultEnvironment)?.BackupFolder;
        return string.IsNullOrWhiteSpace(folder)
            ? Path.Combine(IniStore.DataDirectory, "Backup")
            : Path.Combine(folder.Trim(), "Backup");
    }

    public string EffectiveLocation(AppState state) =>
        string.IsNullOrWhiteSpace(Location) ? DefaultLocation(state) : Location.Trim();

    private static ConfigSyncSettings LoadSync(AppState state) =>
        ConfigSyncSettings.Load(state.Installations.Select(i => i.Name).ToList(),
                                state.Installations.FirstOrDefault(i => i.IsDefault)?.Name);

    public static BackupSettings Load()
    {
        var s = new BackupSettings();
        var lines = IniStore.ReadLines("Backup", "");
        if (lines != null)
        {
            string section = "";
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] is '#' or ';')
                    continue;
                if (line[0] == '[' && line[^1] == ']')
                {
                    section = line[1..^1];
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq < 0)
                    continue;
                if (section.Equals("Options", StringComparison.OrdinalIgnoreCase) && line[..eq].Trim().Equals("location", StringComparison.OrdinalIgnoreCase))
                    s.Location = line[(eq + 1)..].Trim();
            }
        }
        return s;
    }

    /// <summary>
    /// The one list of backup items older versions kept for all installations (the [Items] section), or null if there is
    /// none. Used once, to give each installation that list as its own.
    /// </summary>
    public static HashSet<string>? ReadLegacyItems()
    {
        var lines = IniStore.ReadLines("Backup", "");
        if (lines is null)
            return null;

        HashSet<string>? items = null;
        string section = "";
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is '#' or ';')
                continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                section = line[1..^1];
                if (section.Equals("Items", StringComparison.OrdinalIgnoreCase))
                    items ??= new HashSet<string>(StringComparer.Ordinal);
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq > 0 && items != null && section.Equals("Items", StringComparison.OrdinalIgnoreCase)
                && line[(eq + 1)..].Trim().Equals("true", StringComparison.OrdinalIgnoreCase))
                items.Add(line[..eq].Trim().ToLowerInvariant());
        }
        return items;
    }

    public void Save()
    {
        var sb = new StringBuilder();
        sb.Append("[Options]\n");
        sb.Append("location = ").Append(Location).Append('\n');
        IniStore.WriteText("Backup", sb.ToString());
    }
}
