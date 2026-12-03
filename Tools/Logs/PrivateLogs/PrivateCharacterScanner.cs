using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CityHelper.Tools.Logs.PrivateLogs;

/// <summary>What a character scan did: the private logs in the folder, how many it had to read, and the characters found.</summary>
public sealed record PrivateScanResult(int Files, int Read, int Failed, int Characters);

/// <summary>Reads the private logs of a folder and keeps the character names of each in the cache.</summary>
public static class PrivateCharacterScanner
{
    /// <summary>
    /// Scans the folder. Without <paramref name="modifiedAfterUtc"/> it reads every log that is not in the cache as it is
    /// now (the same size and time), so the first scan takes the longest and later ones only read what changed. With it,
    /// it reads exactly the logs modified after that time, which is what "scan what changed since the last scan" needs.
    /// (Call off the UI thread.)
    /// </summary>
    public static PrivateScanResult Scan(string directory, PrivateCharacterCache cache, IProgress<(int Done, int Total)>? progress = null,
                                         DateTime? modifiedAfterUtc = null)
    {
        if (!Directory.Exists(directory))
            return new PrivateScanResult(0, 0, 0, 0);

        var files = new DirectoryInfo(directory).EnumerateFiles("*.txt", SearchOption.TopDirectoryOnly).ToList();
        var results = new ConcurrentBag<(FileInfo File, IReadOnlyList<string> Names)>();

        var changed = modifiedAfterUtc is { } since
            ? files.Where(f => f.LastWriteTimeUtc > since).ToList()
            : files.Where(f => cache.NamesOf(f) is null).ToList();

        // The progress counts what is being read; a full scan also counts the logs that were already known
        int total = modifiedAfterUtc is null ? files.Count : changed.Count;
        int done = modifiedAfterUtc is null ? files.Count - changed.Count : 0;
        int failed = 0;
        progress?.Report((done, total));

        Parallel.ForEach(changed, new ParallelOptions { MaxDegreeOfParallelism = 4 }, file =>
        {
            try
            {
                results.Add((file, PrivateLogParser.Names(file.FullName)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Interlocked.Increment(ref failed);       // the game may have just opened it: the next scan tries again
            }
            int n = Interlocked.Increment(ref done);
            if (n % 25 == 0 || n == total)
                progress?.Report((n, total));
        });

        cache.Set(directory, results, files.Select(f => f.FullName).ToList());
        return new PrivateScanResult(files.Count, changed.Count, failed, cache.Summary(directory).Characters);
    }
}
