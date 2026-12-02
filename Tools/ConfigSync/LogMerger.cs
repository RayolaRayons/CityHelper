using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CityHelper.Tools.ConfigSync;

/// <summary>
/// Two-way merge of the .txt log files in two folders: the chat logs (the logs folder) and the private logs (logs\private).
/// What happens to each file name:
/// <list type="bullet">
/// <item>On one side only: copied to the other side.</item>
/// <item>On both sides with different content: the unique lines of both are merged, ordered by the timestamp each entry
/// starts with, and the same merged file is written to both sides. This is the rule for private logs, for weekly and
/// monthly logs, and for any daily logs that differ.</item>
/// <item>With orphan validation (the logs folder): a daily log that is on one side only is first checked against the
/// weekly / monthly log of its period, taking the logs of both folders together. If every entry is already in it the
/// daily is discarded (moved to the Archive folder) instead of being copied across, and the weekly / monthly log goes to
/// both sides.</item>
/// </list>
/// The weekly and monthly logs are brought up to date first, so a daily is always checked against their final content.
/// </summary>
public static class LogMerger
{
    // Chat logs start a line with "2026-11-01 10:00:00"; private logs write the date month first: "02-13-2026 18:52:02"
    private static readonly Regex IsoStamp = new(@"^(\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2})(?!\d)", RegexOptions.Compiled);
    private static readonly Regex UsStamp = new(@"^(\d{2})-(\d{2})-(\d{4}) (\d{2}:\d{2}:\d{2})(?!\d)", RegexOptions.Compiled);

    private static readonly Regex ConsolidatedName = new(@"^chatlog(Weekly|Monthly)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Merging reads both files into memory, so a log bigger than this is skipped with a message instead of risking the
    /// program running out of memory (in Log Manager, Remove AFK Messages shrinks a private log that is mostly auto-replies).
    /// </summary>
    internal static long MaxMergeBytes = 250L * 1024 * 1024;

    internal sealed class Entry
    {
        public DateTime Time { get; init; }
        public List<string> Lines { get; } = new();
        public string Key => Lines.Count == 1 ? Lines[0] : string.Join("\n", Lines);
    }

    // ------------------------------------------------------------ the plan

    private enum StepKind { CopyToSync, CopyToLocal, Merge, DiscardLocal, DiscardSync }

    private sealed record Step(StepKind Kind, string Name, bool Consolidated);

    private sealed record MergePlan(List<Step> Steps, int UpToDate, Dictionary<string, string> Local, Dictionary<string, string> Sync);

    /// <summary>
    /// Works out what a merge would do, without doing any of it: the weekly / monthly logs first, then the rest. Both
    /// <see cref="HasDifferences"/> and <see cref="Merge"/> use it, so what the Sync button offers is what a sync does.
    /// </summary>
    private static MergePlan Plan(string localDir, string syncDir, bool validateOrphans)
    {
        var local = Files(localDir);
        var sync = Files(syncDir);
        var consolidated = validateOrphans ? new LogManager.ConsolidatedLogs(new[] { localDir, syncDir }) : null;

        var steps = new List<Step>();
        int upToDate = 0;
        var names = local.Keys.Union(sync.Keys, StringComparer.OrdinalIgnoreCase)
                         .OrderBy(n => IsConsolidated(n) ? 0 : 1)
                         .ThenBy(n => n, StringComparer.OrdinalIgnoreCase)
                         .ToList();

        foreach (var name in names)
        {
            bool isConsolidated = IsConsolidated(name);
            bool hasLocal = local.TryGetValue(name, out var lp);
            bool hasSync = sync.TryGetValue(name, out var sp);
            // Only daily logs are checked against the weekly / monthly ones (and only when the option is on)
            bool checkDaily = consolidated is { Any: true } && LogManager.LogOperations.IsDailyLog(name);

            if (hasLocal && hasSync)
            {
                if (checkDaily && consolidated!.Contains(lp!) && (SameContent(lp!, sp!) || consolidated.Contains(sp!)))
                {
                    steps.Add(new Step(StepKind.DiscardLocal, name, false));
                    steps.Add(new Step(StepKind.DiscardSync, name, false));
                }
                else if (SameContent(lp!, sp!))
                    upToDate++;
                else
                    steps.Add(new Step(StepKind.Merge, name, isConsolidated));
            }
            else if (hasLocal)
            {
                steps.Add(checkDaily && consolidated!.Contains(lp!)
                    ? new Step(StepKind.DiscardLocal, name, false)
                    : new Step(StepKind.CopyToSync, name, isConsolidated));
            }
            else if (IsArchivedLocally(localDir, name, sp!))
            {
                upToDate++;                  // Log Manager archived it on purpose: don't bring it back
            }
            else
            {
                steps.Add(checkDaily && consolidated!.Contains(sp!)
                    ? new Step(StepKind.DiscardSync, name, false)
                    : new Step(StepKind.CopyToLocal, name, isConsolidated));
            }
        }
        return new MergePlan(steps, upToDate, local, sync);
    }

    private static bool IsConsolidated(string name) => ConsolidatedName.IsMatch(name);

    /// <summary>True if a merge would do anything: copy a file across, merge two that differ, or discard a daily log.</summary>
    public static bool HasDifferences(string localDir, string syncDir, bool validateOrphans = false) =>
        Plan(localDir, syncDir, validateOrphans).Steps.Count > 0;

    /// <summary>
    /// True if the local Archive subfolder (where Log Manager moves merged and cleaned logs) holds a file with this name
    /// and size. Such a log was deliberately moved away from the logs folder, so it must not be copied back from the
    /// sync folder. Log Manager numbers archived duplicates "name (2).txt", so those count as the same name.
    /// </summary>
    private static bool IsArchivedLocally(string localDir, string name, string syncPath)
    {
        try
        {
            long size = new FileInfo(syncPath).Length;
            var stem = Path.GetFileNameWithoutExtension(name);
            var ext = Path.GetExtension(name);

            // Log Manager moves logs to Archive in the logs folder, or to the copies folder set in its options
            var folders = new List<string> { Path.Combine(localDir, "Archive") };
            if (LogManager.LogManagerSettings.Load().CopiesFolder is { Length: > 0 } custom)
                folders.Add(custom);

            foreach (var archive in folders.Where(Directory.Exists))
                foreach (var file in Directory.EnumerateFiles(archive, stem + "*" + ext, SearchOption.TopDirectoryOnly))
                {
                    var found = Path.GetFileNameWithoutExtension(file);
                    bool sameName = found.Equals(stem, StringComparison.OrdinalIgnoreCase) ||
                                    Regex.IsMatch(found, "^" + Regex.Escape(stem) + @" \(\d+\)$", RegexOptions.IgnoreCase);
                    if (sameName && Path.GetExtension(file).Equals(ext, StringComparison.OrdinalIgnoreCase)
                        && new FileInfo(file).Length == size)
                        return true;
                }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // an unreadable archive folder means nothing is known to be archived
        }
        return false;
    }

    // ------------------------------------------------------------ the merge

    public static CopyResult Merge(string localDir, string syncDir, bool validateOrphans = false)
    {
        var result = new CopyResult();
        try
        {
            Directory.CreateDirectory(localDir);
            Directory.CreateDirectory(syncDir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            result.Errors.Add(ex.Message);
            return result;
        }

        var plan = Plan(localDir, syncDir, validateOrphans);
        result.UpToDate += plan.UpToDate;
        var copiesFolder = LogManager.LogManagerSettings.Load().CopiesFolder;

        bool consolidatedFailed = false;
        LogManager.ConsolidatedLogs? afterMerge = null;
        foreach (var step in plan.Steps)
        {
            try
            {
                switch (step.Kind)
                {
                    case StepKind.CopyToSync:
                        SharedFile.Copy(plan.Local[step.Name], Path.Combine(syncDir, step.Name));
                        result.Copied++;
                        break;
                    case StepKind.CopyToLocal:
                        SharedFile.Copy(plan.Sync[step.Name], Path.Combine(localDir, step.Name));
                        result.Copied++;
                        break;
                    case StepKind.Merge:
                        MergeFiles(plan.Local[step.Name], plan.Sync[step.Name]);
                        result.Merged++;
                        break;
                    default:
                        Discard(step, plan, localDir, syncDir, copiesFolder, consolidatedFailed, ref afterMerge, result);
                        break;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                result.Errors.Add($"{step.Name}: {ex.Message}");
                if (step.Consolidated)
                    consolidatedFailed = true;
            }
        }
        return result;
    }

    /// <summary>
    /// Moves a daily log that is already inside a weekly / monthly log to the Archive folder. The check is made again here,
    /// against the weekly / monthly logs as they are now that they have been brought up to date, and nothing is discarded
    /// if one of them could not be (the daily log is kept until the next sync).
    /// </summary>
    private static void Discard(Step step, MergePlan plan, string localDir, string syncDir, string? copiesFolder,
                                bool consolidatedFailed, ref LogManager.ConsolidatedLogs? afterMerge, CopyResult result)
    {
        bool local = step.Kind == StepKind.DiscardLocal;
        var path = local ? plan.Local[step.Name] : plan.Sync[step.Name];
        afterMerge ??= new LogManager.ConsolidatedLogs(new[] { localDir, syncDir });

        // A log the game has open is still being written; one the weekly / monthly logs no longer cover stays
        if (consolidatedFailed || (local && LogManager.LogOperations.IsOpenElsewhere(path)) || !afterMerge.Contains(path))
        {
            result.UpToDate++;
            return;
        }
        if (local)
            LogManager.LogOperations.ArchiveFile(localDir, path, copiesFolder);
        else
            LogManager.LogOperations.ArchiveFile(syncDir, path, null);        // beside the sync folder's logs, not in the local copies folder
        result.Discarded++;
    }

    private static void MergeFiles(string localPath, string syncPath)
    {
        foreach (var path in new[] { localPath, syncPath })
        {
            long length = new FileInfo(path).Length;
            if (length > MaxMergeBytes)
                throw new IOException($"too large to merge ({length / (1024 * 1024):N0} MB; the limit is {MaxMergeBytes / (1024 * 1024):N0} MB), so it was left as it is");
        }

        var merged = UnionSorted(new[] { Parse(SharedFile.ReadAllLines(localPath)), Parse(SharedFile.ReadAllLines(syncPath)) });
        var lines = merged.SelectMany(e => e.Lines);
        var newline = UsesCrLf(localPath) ? "\r\n" : Environment.NewLine;
        var text = string.Join(newline, lines) + newline;

        var utf8 = new UTF8Encoding(false);
        File.WriteAllText(localPath, text, utf8);
        File.WriteAllText(syncPath, text, utf8);

        // Same timestamp on both so the two sides don't look different afterwards
        var now = DateTime.UtcNow;
        File.SetLastWriteTimeUtc(localPath, now);
        File.SetLastWriteTimeUtc(syncPath, now);
    }

    /// <summary>Whether the file ends its lines with CR LF (read from its first block).</summary>
    private static bool UsesCrLf(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var block = new byte[1 << 16];
        int n = stream.Read(block, 0, block.Length);
        return block.AsSpan(0, n).IndexOf(new byte[] { 13, 10 }) >= 0;
    }

    /// <summary>
    /// Multiset union of the sources, ordered by timestamp. An identical entry is kept as many times as the source
    /// with the most copies has it, so repeated lines inside one file survive but the same line in two files is not
    /// doubled. The sort is stable: entries with the same timestamp keep source order, then line order.
    /// </summary>
    internal static List<Entry> UnionSorted(IEnumerable<List<Entry>> sources)
    {
        var added = new Dictionary<string, int>();
        var all = new List<Entry>();
        foreach (var source in sources)
        {
            var seen = new Dictionary<string, int>();
            foreach (var e in source)
            {
                var key = e.Key;
                seen[key] = seen.GetValueOrDefault(key) + 1;
                if (seen[key] > added.GetValueOrDefault(key))
                {
                    added[key] = seen[key];
                    all.Add(e);
                }
            }
        }
        return all.OrderBy(e => e.Time).ToList();
    }

    /// <summary>
    /// Groups lines into entries: a line starting with a timestamp (either "2026-11-01 10:00:00" or the private logs'
    /// "11-01-2026 10:00:00") begins one; other lines continue the previous entry.
    /// </summary>
    internal static List<Entry> Parse(IEnumerable<string> lines)
    {
        var entries = new List<Entry>();
        Entry? current = null;
        foreach (var line in lines)
        {
            if (TryStamp(line, out var time))
            {
                current = new Entry { Time = time };
                entries.Add(current);
            }
            else if (current is null)
            {
                // Lines before the first timestamp stay at the top
                current = new Entry { Time = DateTime.MinValue };
                entries.Add(current);
            }
            current.Lines.Add(line);
        }
        return entries;
    }

    private static bool TryStamp(string line, out DateTime time)
    {
        var iso = IsoStamp.Match(line);
        if (iso.Success)
            return DateTime.TryParseExact(iso.Groups[1].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

        var us = UsStamp.Match(line);
        if (us.Success)
            return DateTime.TryParseExact($"{us.Groups[3].Value}-{us.Groups[1].Value}-{us.Groups[2].Value} {us.Groups[4].Value}",
                                          "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
        time = default;
        return false;
    }

    private static Dictionary<string, string> Files(string dir)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(dir))
            return map;
        foreach (var f in Directory.EnumerateFiles(dir, "*.txt", SearchOption.TopDirectoryOnly))
            if (Path.GetExtension(f).Equals(".txt", StringComparison.OrdinalIgnoreCase))
                map[Path.GetFileName(f)] = f;
        return map;
    }

    private static bool SameContent(string a, string b)
    {
        try
        {
            // Read through shared access: FileInfo.Length is stale and File.ReadAllBytes fails for a log the game has open
            return SharedFile.SameBytes(a, b);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
