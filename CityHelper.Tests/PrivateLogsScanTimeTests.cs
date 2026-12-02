using CityHelper.Services;
using CityHelper.Tools.Logs.PrivateLogs;
using CityHelper.Tools.Logs.ViewModels;
using Xunit;

namespace CityHelper.Tests;

/// <summary>The last scan time kept in the ini, per folder.</summary>
public class PrivateLogsSettingsTests
{
    [Fact]
    public void The_last_scan_time_of_each_folder_is_saved_and_read_back()
    {
        using var t = new TempDir();
        var path = Path.Combine(t.Path, "privatelogs.ini");
        var first = @"G:\Homecoming\accounts\Unleet\logs\private";
        var second = @"H:\Homecoming\accounts\Unleet2\logs\private";
        var s = new PrivateLogsSettings { ShowDates = true };
        s.SetLastScan(first, new DateTime(2026, 12, 1, 10, 30, 0, DateTimeKind.Utc));
        s.SetLastScan(second, new DateTime(2026, 11, 20, 8, 0, 5, DateTimeKind.Utc));
        s.Save(path);

        var again = PrivateLogsSettings.Load(path);

        Assert.True(again.ShowDates);
        Assert.Equal(new DateTime(2026, 12, 1, 10, 30, 0), again.LastScanUtc(first));
        Assert.Equal(new DateTime(2026, 11, 20, 8, 0, 5), again.LastScanUtc(second));
        Assert.Equal(new DateTime(2026, 12, 1, 10, 30, 0), again.LastScanUtc(first.ToLowerInvariant() + @"\"));   // case and a closing slash don't matter
        Assert.Null(again.LastScanUtc(@"G:\Homecoming\accounts\Nobody\logs\private"));
    }

    [Fact]
    public void A_folder_that_was_never_scanned_has_no_time()
    {
        Assert.Null(new PrivateLogsSettings().LastScanUtc(@"C:\anything"));
    }
}

/// <summary>A scan limited to the logs modified after a time.</summary>
public class PrivateScanSinceTests
{
    [Fact]
    public void A_scan_since_a_time_reads_exactly_the_logs_modified_after_it()
    {
        using var t = new TempDir();
        var dir = t.Dir("private");
        File.WriteAllLines(Path.Combine(dir, "Old.txt"), new[] { "02-13-2026 18:52:02 Old Char: hi" });
        File.WriteAllLines(Path.Combine(dir, "Changed.txt"), new[] { "02-13-2026 18:52:02 Changed Char: hi" });
        var cache = new PrivateCharacterCache(Path.Combine(t.Path, "c.json"));
        var since = DateTime.UtcNow;

        File.AppendAllLines(Path.Combine(dir, "Changed.txt"), new[] { "02-14-2026 09:00:00 Second Alt: hello" });
        File.SetLastWriteTimeUtc(Path.Combine(dir, "Changed.txt"), since.AddMinutes(1));
        File.SetLastWriteTimeUtc(Path.Combine(dir, "Old.txt"), since.AddHours(-1));

        var result = PrivateCharacterScanner.Scan(dir, cache, null, since);

        Assert.Equal(1, result.Read);                                   // only the one modified after the time
        Assert.Equal(new[] { new CharacterMatch("Second Alt", "Changed") }, cache.Find(dir, "second"));
        Assert.Empty(cache.Find(dir, "old"));                           // Old.txt was not read
    }
}

/// <summary>Opening a character's log, and scanning what changed when the tab loads. (The toggles and scan times are saved in the shared ini.)</summary>
[Collection("ini")]
public class PrivateLogsOpenAndRescanTests
{
    private static string Logs(TempDir t)
    {
        var dir = t.Dir("private");
        File.WriteAllLines(Path.Combine(dir, "Nosrac.txt"), new[]
        {
            "02-13-2026 18:52:02 Psyber: hi there",
            "02-13-2026 18:52:21 -->Psyber: hello back",
            "02-14-2026 09:00:00 Psyber: where is the hero",
        });
        File.WriteAllLines(Path.Combine(dir, "Pop Tart.txt"), new[] { "02-15-2026 10:00:00 Tart Girl: it's me" });
        return dir;
    }

    private static PrivateLogsViewModel Open(TempDir t, string dir, PrivateCharacterCache? cache = null) =>
        new(new AppState(), cache ?? new PrivateCharacterCache(Path.Combine(t.Path, "characters.json")), () => dir);

    private static void CleanIni() => IniStore.WriteText("PrivateLogs", "");

    [Fact]
    public async Task Picking_a_character_of_the_open_account_reads_its_log_again_and_clears_the_search()
    {
        using var t = new TempDir();
        CleanIni();
        try
        {
            var dir = Logs(t);
            var vm = Open(t, dir);
            await vm.Loading;
            await vm.ScanAsync();
            vm.CharacterQuery = "psyber";
            var match = Assert.Single(vm.CharacterResults);
            Assert.Equal("Nosrac", vm.SelectedAccount!.Name);           // that account is already open
            vm.SearchText = "hero";
            Assert.Single(vm.Lines);

            File.AppendAllLines(Path.Combine(dir, "Nosrac.txt"), new[] { "02-16-2026 11:00:00 Psyber: brand new message" });
            vm.SelectedCharacterResult = match;
            await vm.Loading;

            Assert.Equal("", vm.SearchText);
            Assert.Equal(4, vm.Lines.Count);                            // read from disk again, with the new message
            Assert.Equal("brand new message", vm.Lines[^1].Message);
        }
        finally { CleanIni(); }
    }

    [Fact]
    public async Task Picking_a_character_of_another_account_opens_that_log_at_once()
    {
        using var t = new TempDir();
        CleanIni();
        try
        {
            var vm = Open(t, Logs(t));
            await vm.Loading;
            await vm.ScanAsync();
            vm.CharacterQuery = "tart g";

            vm.SelectedCharacterResult = vm.CharacterResults.Single();
            await vm.Loading;

            Assert.Equal("Pop Tart", vm.SelectedAccount!.Name);
            Assert.Equal("it's me", vm.Lines.Single().Message);
        }
        finally { CleanIni(); }
    }

    [Fact]
    public async Task Opening_a_log_that_changed_since_the_scan_keeps_its_characters_up_to_date()
    {
        using var t = new TempDir();
        CleanIni();
        try
        {
            var dir = Logs(t);
            var cache = new PrivateCharacterCache(Path.Combine(t.Path, "characters.json"));
            PrivateCharacterScanner.Scan(dir, cache);                   // the cache as of this scan (no scan time is recorded)
            File.AppendAllLines(Path.Combine(dir, "Nosrac.txt"), new[] { "02-16-2026 11:00:00 Fresh Alt: surprise" });

            var vm = Open(t, dir, cache);                               // opens the first chat, Nosrac
            await vm.Loading;
            vm.CharacterQuery = "fresh";

            Assert.Equal(new[] { new CharacterMatch("Fresh Alt", "Nosrac") }, vm.CharacterResults);
        }
        finally { CleanIni(); }
    }

    [Fact]
    public async Task Without_a_last_scan_time_loading_scans_nothing()
    {
        using var t = new TempDir();
        CleanIni();
        try
        {
            var vm = Open(t, Logs(t));
            await vm.Loading;
            await vm.Scanning;
            vm.CharacterQuery = "tart";

            Assert.Empty(vm.CharacterResults);                          // Scan Characters has not been used yet
        }
        finally { CleanIni(); }
    }

    [Fact]
    public async Task A_scan_records_its_time_and_loading_again_scans_only_the_logs_modified_after_it()
    {
        using var t = new TempDir();
        CleanIni();
        try
        {
            var dir = Logs(t);
            var first = Open(t, dir);
            await first.Loading;
            await first.ScanAsync();
            Assert.NotNull(PrivateLogsSettings.Load().LastScanUtc(dir));          // recorded in the ini

            // After the scan, one log gets a new character
            var file = Path.Combine(dir, "Pop Tart.txt");
            File.AppendAllLines(file, new[] { "02-16-2026 12:00:00 Late Alt: hi" });
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(5));

            var second = Open(t, dir);                                  // loading the tab again
            await second.Scanning;
            second.CharacterQuery = "late";

            Assert.Equal(new[] { new CharacterMatch("Late Alt", "Pop Tart") }, second.CharacterResults);
            Assert.Contains("1 log(s) changed since the last scan", second.StatusText);
        }
        finally { CleanIni(); }
    }
}

/// <summary>A very large private log (over 100 MB) is shown as loading, not as the chat before it. (Tested with a tiny limit.)</summary>
[Collection("ini")]
public class PrivateLogsLargeFileTests
{
    // Nosrac.txt is a few hundred bytes, Pop Tart.txt about fifty: with a 100 byte limit the first is "very large"
    private static string Logs(TempDir t)
    {
        var dir = t.Dir("private");
        File.WriteAllLines(Path.Combine(dir, "Nosrac.txt"), new[]
        {
            "02-13-2026 18:52:02 Psyber: hi there, this line is long enough to make the file bigger",
            "02-13-2026 18:52:21 -->Psyber: hello back, and this one is long enough as well",
            "02-14-2026 09:00:00 Psyber: where is the hero, a third line to be sure of the size",
        });
        File.WriteAllLines(Path.Combine(dir, "Pop Tart.txt"), new[] { "02-15-2026 10:00:00 Tart Girl: it's me" });
        return dir;
    }

    private static PrivateLogsViewModel Open(TempDir t, string dir, long limit) =>
        new(new AppState(), new PrivateCharacterCache(Path.Combine(t.Path, "characters.json")), () => dir, limit);

    private static void CleanIni() => IniStore.WriteText("PrivateLogs", "");

    [Fact]
    public async Task A_large_log_clears_the_old_listing_and_shows_loading_until_it_has_loaded()
    {
        using var t = new TempDir();
        CleanIni();
        try
        {
            var vm = Open(t, Logs(t), limit: 100);
            await vm.Loading;
            vm.SelectedAccount = vm.Accounts.Single(a => a.Name == "Pop Tart");
            await vm.Loading;
            Assert.Single(vm.Lines);
            Assert.False(vm.IsLoadingLarge);

            var seen = new List<(string Property, bool Loading, int Lines, string Text)>();
            vm.PropertyChanged += (_, e) => seen.Add((e.PropertyName!, vm.IsLoadingLarge, vm.Lines.Count, vm.LoadingText));
            vm.SelectedAccount = vm.Accounts.Single(a => a.Name == "Nosrac");        // the large one
            await vm.Loading;

            // The indicator came on with the old chat gone (not still showing), then went off with the new chat in
            Assert.Contains(seen, s => s.Property == nameof(vm.Lines) && s.Loading && s.Lines == 0);
            Assert.Contains(seen, s => s.Property == nameof(vm.IsLoadingLarge) && s.Loading && s.Text.StartsWith("Loading Nosrac ("));
            Assert.False(vm.IsLoadingLarge);
            Assert.Equal(3, vm.Lines.Count);
            Assert.StartsWith("Nosrac: ", vm.StatusText);
            Assert.EndsWith("3 messages.", vm.StatusText);
        }
        finally { CleanIni(); }
    }

    [Fact]
    public async Task A_log_that_is_not_over_the_limit_is_never_shown_as_loading()
    {
        using var t = new TempDir();
        CleanIni();
        try
        {
            var dir = Logs(t);
            var limit = new FileInfo(Path.Combine(dir, "Nosrac.txt")).Length;          // exactly the limit is not "more than"
            var vm = Open(t, dir, limit);
            await vm.Loading;
            var loadingEver = false;
            vm.PropertyChanged += (_, e) => loadingEver |= e.PropertyName == nameof(vm.IsLoadingLarge) && vm.IsLoadingLarge;

            vm.SelectedAccount = vm.Accounts.Single(a => a.Name == "Pop Tart");
            await vm.Loading;
            vm.SelectedAccount = vm.Accounts.Single(a => a.Name == "Nosrac");
            await vm.Loading;

            Assert.False(loadingEver);
            Assert.Equal(3, vm.Lines.Count);
        }
        finally { CleanIni(); }
    }

    [Fact]
    public async Task Choosing_another_log_while_a_large_one_loads_ends_on_the_newest_without_the_indicator()
    {
        using var t = new TempDir();
        CleanIni();
        try
        {
            var vm = Open(t, Logs(t), limit: 100);
            await vm.Loading;

            vm.SelectedAccount = vm.Accounts.Single(a => a.Name == "Pop Tart");
            vm.SelectedAccount = vm.Accounts.Single(a => a.Name == "Nosrac");        // a large one, started and then...
            vm.SelectedAccount = vm.Accounts.Single(a => a.Name == "Pop Tart");      // ...replaced by a small one
            await vm.Loading;
            await Task.Delay(50);                                                    // let the abandoned read finish

            Assert.Equal("Pop Tart", vm.SelectedAccount!.Name);
            Assert.False(vm.IsLoadingLarge);
            Assert.Equal("it's me", vm.Lines.Single().Message);
        }
        finally { CleanIni(); }
    }

    [Fact]
    public void Reading_a_log_can_be_cancelled()
    {
        using var t = new TempDir();
        var path = t.Write("big.txt", Enumerable.Range(0, 5000).Select(i => $"02-13-2026 18:52:02 Psyber: message {i}").ToArray());
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => PrivateLogParser.Read(path, cts.Token));
        Assert.Equal(5000, PrivateLogParser.Read(path).Count);                      // and reads everything when it is not
    }

    [Fact]
    public void The_default_limit_is_100_megabytes()
    {
        Assert.Equal(100L * 1024 * 1024, PrivateLogsViewModel.DefaultLargeFileBytes);
    }
}
