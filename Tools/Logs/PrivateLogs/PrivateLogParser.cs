using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace CityHelper.Tools.Logs.PrivateLogs;

/// <summary>One line of a private chat log: when, whether you sent it, the character's name, and the text.</summary>
public sealed record PrivateEntry(DateTime Time, bool Sent, string Name, string Message);

/// <summary>
/// Reads the files in an account's logs\private folder. There is one file per person you talked to (named for their
/// account), with a line per message:
/// <code>
/// 02-13-2026 18:52:02 Psyber: a message from the character Psyber
/// 02-13-2026 18:52:21 --&gt;Psyber: a tell you sent to the character Psyber
/// </code>
/// A line that starts with --&gt; is a tell sent to that person; the others are messages from them.
/// </summary>
public static class PrivateLogParser
{
    private static readonly Regex Line = new(@"^(\d\d)-(\d\d)-(\d{4}) (\d\d):(\d\d):(\d\d) (-->)?([^:]+): ?(.*)$", RegexOptions.Compiled);

    /// <summary>Reads one line (dates are month-day-year). False if it isn't a message line.</summary>
    public static bool TryParse(string line, out PrivateEntry entry)
    {
        entry = null!;
        var m = Line.Match(line);
        if (!m.Success)
            return false;
        try
        {
            var time = new DateTime(int.Parse(m.Groups[3].Value), int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value),
                                    int.Parse(m.Groups[4].Value), int.Parse(m.Groups[5].Value), int.Parse(m.Groups[6].Value));
            entry = new PrivateEntry(time, m.Groups[7].Success, m.Groups[8].Value.Trim(), m.Groups[9].Value.TrimStart());
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;               // not a real date or time
        }
    }

    /// <summary>
    /// The messages of the file. A line that is not a message continues the one before it. A very large log can take a
    /// while, so <paramref name="cancel"/> stops it (it throws <see cref="OperationCanceledException"/>).
    /// </summary>
    public static List<PrivateEntry> Read(string path, CancellationToken cancel = default)
    {
        var entries = new List<PrivateEntry>();
        int n = 0;
        foreach (var line in Lines(path))
        {
            if (++n % 4096 == 0)
                cancel.ThrowIfCancellationRequested();
            if (TryParse(line, out var entry))
                entries.Add(entry);
            else if (entries.Count > 0 && line.Length > 0)
                entries[^1] = entries[^1] with { Message = entries[^1].Message + "\n" + line };
        }
        return entries;
    }

    /// <summary>The character names in the file (the person's characters, from both their messages and your tells to them).</summary>
    public static List<string> Names(string path)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new List<string>();
        foreach (var line in Lines(path))
            if (TryParse(line, out var entry) && entry.Name.Length > 0 && seen.Add(entry.Name))
                names.Add(entry.Name);
        return names;
    }

    // Shared access, so a log the game still has open can be read
    private static IEnumerable<string> Lines(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        string? line;
        while ((line = reader.ReadLine()) != null)
            yield return line;
    }
}
