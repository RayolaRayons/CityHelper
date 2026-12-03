using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
using CityHelper.Tools.ConfigSync;

namespace CityHelper.Tools.Backup;

/// <summary>What one item (Binds, Popmenus...) holds inside a backup.</summary>
public sealed record BackupItemInfo(string Key, string Name, int Files, long Bytes);

/// <summary>The manifest stored inside every backup zip (manifest.json).</summary>
public sealed class BackupManifest
{
    public DateTime CreatedUtc { get; set; }
    public string Installation { get; set; } = "";
    public string Account { get; set; } = "";
    public string GameEnvironment { get; set; } = "";
    public List<BackupItemInfo> Items { get; set; } = new();
}

/// <summary>A backup zip in the backup folder.</summary>
public sealed record BackupInfo(string Path, DateTime Created, string Installation, string Account,
                                IReadOnlyList<BackupItemInfo> Items, long Size);

public sealed record BackupResult(string? Path, int Files, long Bytes, IReadOnlyList<string> Errors, string? Problem, bool Cancelled = false);

public sealed record RestoreResult(int Files, IReadOnlyList<string> Errors, bool Cancelled = false);

/// <summary>
/// Backups are zipped snapshots of the chosen items (the same items Config Sync lists) of one installation and
/// account. Inside the zip: manifest.json, and each file at files/&lt;item&gt;/&lt;path relative to the installation&gt;.
/// </summary>
public static class BackupService
{
    private const string ManifestName = "manifest.json";
    private const string FilePrefix = "files/";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    // ------------------------------------------------------------ creating

    private sealed record Source(string Absolute, string Relative);

    /// <summary>The files an item covers, as Config Sync defines it (paths, file pattern, nested exclusion).</summary>
    private static List<Source> Collect(SyncItemDef item, string installPath, string account, string env)
    {
        var list = new List<Source>();
        var exclude = item.RelativeExclude(account, env);
        string? skip = exclude is null ? null
            : Path.GetFullPath(Path.Combine(installPath, exclude)).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

        foreach (var relative in item.RelativePaths(account, env))
        {
            var path = Path.Combine(installPath, relative);
            try
            {
                if (File.Exists(path))
                {
                    list.Add(new Source(path, relative));
                }
                else if (Directory.Exists(path))
                {
                    var options = new EnumerationOptions { RecurseSubdirectories = item.Recursive, IgnoreInaccessible = true };
                    foreach (var file in new DirectoryInfo(path).EnumerateFiles(item.FilePattern ?? "*", options))
                    {
                        if (skip != null && file.FullName.StartsWith(skip, StringComparison.OrdinalIgnoreCase))
                            continue;
                        list.Add(new Source(file.FullName, Path.GetRelativePath(installPath, file.FullName)));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // an unreadable folder contributes nothing
            }
        }
        return list;
    }

    public static string FileName(string installation, string account, DateTime when) =>
        $"Backup_{Safe(installation)}_{Safe(account)}_{when:yyyyMMdd-HHmmss}.zip";

    private static string Safe(string text)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            text = text.Replace(c, '_');
        return text.Replace(' ', '_');
    }

    /// <summary>Zips the items of the installation / account into a new timestamped archive in <paramref name="location"/>.</summary>
    public static BackupResult Create(string installPath, string installation, string account, string env,
                                      IEnumerable<string> itemKeys, string location,
                                      IProgress<(string Message, int Done, int Total)>? progress, CancellationToken cancel)
    {
        var keys = itemKeys.ToHashSet(StringComparer.Ordinal);
        var items = SyncItems.All.Where(i => keys.Contains(i.Key)).ToList();
        if (items.Count == 0)
            return new BackupResult(null, 0, 0, Array.Empty<string>(), "No items are selected for backup (see Options > Config Sync & Backup).");

        progress?.Report(("Looking for files...", 0, 0));
        var plan = items.Select(i => (Item: i, Files: Collect(i, installPath, account, env))).ToList();
        int total = plan.Sum(p => p.Files.Count);
        if (total == 0)
            return new BackupResult(null, 0, 0, Array.Empty<string>(), "None of the selected items has any files yet.");

        var errors = new List<string>();
        var created = DateTime.Now;
        string final = Path.Combine(location, FileName(installation, account, created));
        string temp = final + ".tmp";
        long bytes = 0;
        int done = 0;
        try
        {
            Directory.CreateDirectory(location);
            var manifest = new BackupManifest
            {
                CreatedUtc = created.ToUniversalTime(),
                Installation = installation,
                Account = account,
                GameEnvironment = env,
                Items = plan.Where(p => p.Files.Count > 0)
                            .Select(p => new BackupItemInfo(p.Item.Key, p.Item.DisplayName, p.Files.Count, p.Files.Sum(SafeLength)))
                            .ToList(),
            };

            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                var manifestEntry = zip.CreateEntry(ManifestName, CompressionLevel.Optimal);
                using (var writer = new StreamWriter(manifestEntry.Open()))
                    writer.Write(JsonSerializer.Serialize(manifest, Json));

                foreach (var (item, files) in plan)
                    foreach (var source in files)
                    {
                        cancel.ThrowIfCancellationRequested();
                        try
                        {
                            // Shared access, so a log the game has open can still be saved
                            using var input = new FileStream(source.Absolute, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                            var entry = zip.CreateEntry(FilePrefix + item.Key + "/" + source.Relative.Replace('\\', '/'), CompressionLevel.Optimal);
                            entry.LastWriteTime = ClampTime(File.GetLastWriteTime(source.Absolute));
                            using var output = entry.Open();
                            input.CopyTo(output);
                            bytes += input.Length;
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        {
                            errors.Add($"{source.Relative}: {ex.Message}");
                        }
                        done++;
                        if (done % 20 == 0 || done == total)
                            progress?.Report(($"Adding {item.DisplayName} ({done:N0} of {total:N0} files)...", done, total));
                    }
            }
            File.Move(temp, final, overwrite: true);
            return new BackupResult(final, done - errors.Count, bytes, errors, null);
        }
        catch (OperationCanceledException)
        {
            TryDelete(temp);
            return new BackupResult(null, 0, 0, errors, null, Cancelled: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            TryDelete(temp);
            return new BackupResult(null, 0, 0, errors, ex.Message);
        }
    }

    private static long SafeLength(Source source)
    {
        try { return new FileInfo(source.Absolute).Length; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return 0; }
    }

    // Zip entries can't be dated before 1980
    private static DateTimeOffset ClampTime(DateTime time) =>
        time < new DateTime(1980, 1, 1) ? new DateTime(1980, 1, 1) : time;

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    // ------------------------------------------------------------ listing

    /// <summary>The backups in the folder, newest first. Zips without a manifest are not backups and are ignored.</summary>
    public static List<BackupInfo> List(string location)
    {
        var result = new List<BackupInfo>();
        if (!Directory.Exists(location))
            return result;
        try
        {
            foreach (var file in Directory.EnumerateFiles(location, "Backup_*.zip", SearchOption.TopDirectoryOnly))
                if (ReadManifest(file) is { } manifest)
                    result.Add(new BackupInfo(file, manifest.CreatedUtc.ToLocalTime(), manifest.Installation, manifest.Account,
                                              manifest.Items, new FileInfo(file).Length));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // an unreadable folder lists nothing
        }
        return result.OrderByDescending(b => b.Created).ToList();
    }

    public static BackupManifest? ReadManifest(string zipPath)
    {
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            var entry = zip.GetEntry(ManifestName);
            if (entry is null)
                return null;
            using var reader = new StreamReader(entry.Open());
            return JsonSerializer.Deserialize<BackupManifest>(reader.ReadToEnd(), Json);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // ------------------------------------------------------------ recovering

    /// <summary>Puts the chosen items of the backup back into the installation, overwriting the files that are there.</summary>
    public static RestoreResult Restore(string zipPath, string installPath, IEnumerable<string> itemKeys,
                                        IProgress<(string Message, int Done, int Total)>? progress, CancellationToken cancel)
    {
        var prefixes = itemKeys.Select(k => FilePrefix + k + "/").ToList();
        var errors = new List<string>();
        int restored = 0;
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            var entries = zip.Entries
                .Where(e => e.Name.Length > 0 && prefixes.Any(p => e.FullName.StartsWith(p, StringComparison.Ordinal)))
                .ToList();
            var root = Path.GetFullPath(installPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

            for (int i = 0; i < entries.Count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                var entry = entries[i];
                var relative = entry.FullName[(entry.FullName.IndexOf('/', FilePrefix.Length) + 1)..];
                var destination = Path.GetFullPath(Path.Combine(installPath, relative.Replace('/', Path.DirectorySeparatorChar)));
                if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"{entry.FullName}: outside the installation folder, skipped");
                    continue;
                }
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    entry.ExtractToFile(destination, overwrite: true);
                    restored++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    errors.Add($"{relative}: {ex.Message}");
                }
                if (i % 20 == 0 || i == entries.Count - 1)
                    progress?.Report(($"Restoring ({i + 1:N0} of {entries.Count:N0} files)...", i + 1, entries.Count));
            }
        }
        catch (OperationCanceledException)
        {
            return new RestoreResult(restored, errors, Cancelled: true);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            errors.Add(ex.Message);
        }
        return new RestoreResult(restored, errors);
    }
}
