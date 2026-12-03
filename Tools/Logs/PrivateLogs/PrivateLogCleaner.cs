using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CityHelper.Tools.LogManager;

namespace CityHelper.Tools.Logs.PrivateLogs;

/// <summary>What removing the AFK messages from a log did: messages and lines removed, the copy that was kept, or what went wrong.</summary>
public sealed record AfkRemoval(int Messages, int Lines, string? CopyPath, string? Problem);

/// <summary>
/// Removes the AFK auto-replies from a private log. An auto-reply is a message that contains
/// <c>[AUTO-REPLY -- User is away]</c> (any case), whether you sent it (<c>--&gt;Name:</c>) or they did.
/// </summary>
public static class PrivateLogCleaner
{
    public const string AfkMarker = "[AUTO-REPLY -- User is away]";

    // The three bytes of a UTF-8 byte order mark, as Latin-1 characters
    private const string Utf8Bom = "\u00EF\u00BB\u00BF";

    public static bool IsAfkMessage(string message) => message.Contains(AfkMarker, StringComparison.OrdinalIgnoreCase);

    /// <summary>How many AFK messages (and lines, with any continuation lines they have) the log holds. Writes nothing.</summary>
    public static (int Messages, int Lines) Count(string path)
    {
        using var reader = Open(path);
        return Process(reader, null);
    }

    /// <summary>
    /// Takes every AFK message out of the log. The lines that stay are written back exactly as they were (their line
    /// endings and text are not touched). With <paramref name="keepCopy"/> the original is copied to
    /// <paramref name="copiesDirectory"/> first, with the date and time in its name. A log the game has open is left alone.
    /// </summary>
    public static AfkRemoval Remove(string path, bool keepCopy, string copiesDirectory)
    {
        if (LogOperations.IsOpenElsewhere(path))
            return new AfkRemoval(0, 0, null, "open in the game, so it was left alone");

        var temp = path + ".afk.tmp";
        try
        {
            (int Messages, int Lines) found;
            using (var reader = Open(path))
            using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(output, Encoding.Latin1, 1 << 16))
                found = Process(reader, writer);

            if (found.Messages == 0)
            {
                File.Delete(temp);
                return new AfkRemoval(0, 0, null, null);
            }

            string? copy = null;
            if (keepCopy)
            {
                Directory.CreateDirectory(copiesDirectory);
                var stem = Path.GetFileNameWithoutExtension(path) + "_" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                var ext = Path.GetExtension(path);
                copy = Path.Combine(copiesDirectory, stem + ext);
                for (int n = 2; File.Exists(copy); n++)
                    copy = Path.Combine(copiesDirectory, $"{stem} ({n}){ext}");
                File.Copy(path, copy);
            }
            File.Move(temp, path, overwrite: true);
            return new AfkRemoval(found.Messages, found.Lines, copy, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temp); }
            catch (Exception inner) when (inner is IOException or UnauthorizedAccessException) { }
            return new AfkRemoval(0, 0, null, ex.Message);
        }
    }

    // Latin-1 turns every byte into one character and back again, so whatever the file holds (UTF-8 text, a BOM, odd bytes)
    // is written out unchanged; only the ASCII parts are looked at
    private static StreamReader Open(string path) =>
        new(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16), Encoding.Latin1, false, 1 << 16);

    /// <summary>Walks the lines; the ones that are not AFK messages are written to <paramref name="keep"/> (if there is one).</summary>
    private static (int Messages, int Lines) Process(TextReader reader, TextWriter? keep)
    {
        int messages = 0, lines = 0;
        bool skipping = false, first = true;
        foreach (var raw in LinesWithEnds(reader))
        {
            var line = raw;
            if (first)
            {
                first = false;
                if (line.StartsWith(Utf8Bom, StringComparison.Ordinal))
                {
                    keep?.Write(Utf8Bom);                    // the byte order mark stays, whatever happens to the first line
                    line = line[Utf8Bom.Length..];
                }
            }
            if (PrivateLogParser.TryParse(line.TrimEnd('\r', '\n'), out var entry))
            {
                skipping = IsAfkMessage(entry.Message);
                if (skipping)
                    messages++;
            }
            // a line that is not a message belongs to the message before it, so it goes with it
            if (skipping)
            {
                lines++;
                continue;
            }
            keep?.Write(line);
        }
        return (messages, lines);
    }

    /// <summary>Each line with its own line ending (so the file can be written back unchanged).</summary>
    private static IEnumerable<string> LinesWithEnds(TextReader reader)
    {
        var line = new StringBuilder();
        int c;
        while ((c = reader.Read()) >= 0)
        {
            line.Append((char)c);
            if (c == '\n')
            {
                yield return line.ToString();
                line.Clear();
            }
        }
        if (line.Length > 0)
            yield return line.ToString();
    }
}
