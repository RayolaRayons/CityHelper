using CityHelper.Services;
using CityHelper.Tools.Logs.PrivateLogs;
using CityHelper.Tools.Logs.ViewModels;
using Xunit;

namespace CityHelper.Tests;

/// <summary>The lines of a private log: "MM-dd-yyyy HH:mm:ss Name: text", with --> in front of a tell you sent.</summary>
public class PrivateLogParserTests
{
    [Fact]
    public void A_message_from_the_other_person_is_read_with_its_month_first_date()
    {
        Assert.True(PrivateLogParser.TryParse("02-13-2026 18:52:02 Psyber:  (I mean it has for me. haha", out var e));

        Assert.Equal(new DateTime(2026, 2, 13, 18, 52, 2), e.Time);
        Assert.False(e.Sent);
        Assert.Equal("Psyber", e.Name);
        Assert.Equal("(I mean it has for me. haha", e.Message);
    }

    [Fact]
    public void A_line_that_starts_with_an_arrow_is_a_tell_you_sent_to_that_character()
    {
        Assert.True(PrivateLogParser.TryParse("02-13-2026 18:52:21 -->Psyber:  (Assume no, if I dod pop in and see you then all the better)", out var e));

        Assert.True(e.Sent);
        Assert.Equal("Psyber", e.Name);
        Assert.StartsWith("(Assume no", e.Message);
    }

    [Fact]
    public void Names_can_have_spaces_and_the_text_can_have_colons()
    {
        Assert.True(PrivateLogParser.TryParse("12-31-2025 00:00:01 Alex Gunn: see: this", out var e));

        Assert.Equal("Alex Gunn", e.Name);
        Assert.Equal("see: this", e.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("just some text")]
    [InlineData("13-45-2026 18:52:02 Psyber: not a real date")]
    [InlineData("2026-02-13 18:52:02 [Local] Psyber: the other log format")]
    public void Lines_that_are_not_messages_are_not_parsed(string line)
    {
        Assert.False(PrivateLogParser.TryParse(line, out _));
    }

    [Fact]
    public void A_line_that_is_not_a_message_continues_the_message_before_it()
    {
        using var t = new TempDir();
        var path = t.Write("p.txt", "02-13-2026 18:52:02 Psyber: first line", "second line", "02-13-2026 18:53:00 -->Psyber: reply");

        var entries = PrivateLogParser.Read(path);

        Assert.Equal(2, entries.Count);
        Assert.Equal("first line\nsecond line", entries[0].Message);
    }

    [Fact]
    public void Names_lists_each_character_once_from_both_directions()
    {
        using var t = new TempDir();
        var path = t.Write("p.txt",
            "02-13-2026 18:52:02 Psyber: hi",
            "02-13-2026 18:52:21 -->psyber: hello",       // the same character, other case
            "02-14-2026 09:00:00 Psyber Two: it is me again");

        Assert.Equal(new[] { "Psyber", "Psyber Two" }, PrivateLogParser.Names(path));
    }
}

/// <summary>The character cache and the scan that fills it.</summary>
public class PrivateCharacterScanTests
{
    private static string Logs(TempDir t)
    {
        var dir = t.Dir("private");
        File.WriteAllLines(Path.Combine(dir, "Nosrac.txt"), new[] { "02-13-2026 18:52:02 Psyber: hi", "02-13-2026 18:52:21 -->Psyber: yo" });
        File.WriteAllLines(Path.Combine(dir, "Pop Tart.txt"), new[] { "02-14-2026 10:00:00 Psyche: hello", "02-14-2026 10:00:05 -->Psyche: hey", "02-15-2026 10:00:00 Tart Girl: it's me" });
        return dir;
    }

    [Fact]
    public void A_scan_keeps_the_characters_of_every_file_and_finds_the_account_by_name()
    {
        using var t = new TempDir();
        var dir = Logs(t);
        var cache = new PrivateCharacterCache(Path.Combine(t.Path, "cache", "characters.json"));

        var result = PrivateCharacterScanner.Scan(dir, cache);

        Assert.Equal(new PrivateScanResult(2, 2, 0, 3), result);
        Assert.Equal(new[] { new CharacterMatch("Psyber", "Nosrac") }, cache.Find(dir, "psyb"));
        Assert.Equal(new[] { new CharacterMatch("Tart Girl", "Pop Tart") }, cache.Find(dir, "girl"));
    }

    [Fact]
    public void A_better_match_comes_first()
    {
        using var t = new TempDir();
        var dir = Logs(t);
        var cache = new PrivateCharacterCache(Path.Combine(t.Path, "cache.json"));
        PrivateCharacterScanner.Scan(dir, cache);

        // "Psyche" is an exact match; "Psyber" only starts with "Psy"
        Assert.Equal("Psyche", cache.Find(dir, "Psyche")[0].Character);
        Assert.Equal(new[] { "Psyber", "Psyche" }, cache.Find(dir, "Psy").Select(m => m.Character));
    }

    [Fact]
    public void A_second_scan_reads_only_the_files_that_changed()
    {
        using var t = new TempDir();
        var dir = Logs(t);
        var cache = new PrivateCharacterCache(Path.Combine(t.Path, "cache.json"));
        PrivateCharacterScanner.Scan(dir, cache);

        Assert.Equal(0, PrivateCharacterScanner.Scan(dir, cache).Read);

        File.AppendAllLines(Path.Combine(dir, "Nosrac.txt"), new[] { "02-16-2026 11:00:00 New Alt: surprise" });
        var again = PrivateCharacterScanner.Scan(dir, cache);

        Assert.Equal(1, again.Read);
        Assert.Equal(new[] { new CharacterMatch("New Alt", "Nosrac") }, cache.Find(dir, "alt"));
    }

    [Fact]
    public void The_cache_is_kept_in_its_file_and_forgets_files_that_are_gone()
    {
        using var t = new TempDir();
        var dir = Logs(t);
        var file = Path.Combine(t.Path, "cache", "characters.json");
        PrivateCharacterScanner.Scan(dir, new PrivateCharacterCache(file));

        Assert.Equal((2, 3), new PrivateCharacterCache(file).Summary(dir));      // a new instance reads the saved file

        File.Delete(Path.Combine(dir, "Pop Tart.txt"));
        var cache = new PrivateCharacterCache(file);
        PrivateCharacterScanner.Scan(dir, cache);

        Assert.Equal((1, 1), cache.Summary(dir));
        Assert.Empty(cache.Find(dir, "girl"));
    }

    [Fact]
    public void A_folder_that_is_not_there_has_nothing_to_scan()
    {
        using var t = new TempDir();

        var result = PrivateCharacterScanner.Scan(Path.Combine(t.Path, "nope"), new PrivateCharacterCache(Path.Combine(t.Path, "c.json")));

        Assert.Equal(new PrivateScanResult(0, 0, 0, 0), result);
    }
}

/// <summary>The Private tab: accounts, the toggles, the search and the character lookup. (Its toggles are saved in the shared ini.)</summary>
[Collection("ini")]
public class PrivateLogsViewModelTests
{
    private static PrivateLogsViewModel Make(TempDir t, out string dir)
    {
        dir = t.Dir("private");
        File.WriteAllLines(Path.Combine(dir, "Nosrac.txt"), new[]
        {
            "02-13-2026 18:52:02 Psyber: hi there",
            "02-13-2026 18:52:21 -->Psyber: hello back",
            "02-14-2026 09:00:00 Psyber: where is the hero",
        });
        File.WriteAllLines(Path.Combine(dir, "Pop Tart.txt"), new[] { "02-15-2026 10:00:00 Tart Girl: it's me" });
        var folder = dir;
        return new PrivateLogsViewModel(new AppState(), new PrivateCharacterCache(Path.Combine(t.Path, "characters.json")), () => folder);
    }

    [Fact]
    public async Task The_accounts_are_the_files_and_the_first_chat_is_open()
    {
        using var t = new TempDir();
        try
        {
            var vm = Make(t, out _);
            await vm.Loading;

            Assert.Equal(new[] { "Nosrac", "Pop Tart" }, vm.Accounts.Select(a => a.Name));
            Assert.Equal("Nosrac", vm.SelectedAccount!.Name);
            Assert.Equal(3, vm.Lines.Count);
            Assert.Equal("3 messages", vm.CountText);
        }
        finally { IniStore.WriteText("PrivateLogs", ""); }
    }

    [Fact]
    public async Task The_toggles_show_or_hide_the_date_time_and_name()
    {
        using var t = new TempDir();
        try
        {
            var vm = Make(t, out _);
            await vm.Loading;
            vm.ShowDates = false; vm.ShowTimes = true; vm.ShowNames = true;
            Assert.Equal("18:52:02 Psyber:", vm.Lines[0].Prefix);
            Assert.Equal("18:52:21 → Psyber:", vm.Lines[1].Prefix);          // a sent tell has an arrow

            vm.ShowDates = true;
            Assert.Equal("2026-02-13 18:52:02 Psyber:", vm.Lines[0].Prefix);

            vm.ShowTimes = false; vm.ShowDates = false; vm.ShowNames = false;
            Assert.Equal("←", vm.Lines[0].Prefix);
            Assert.Equal("→", vm.Lines[1].Prefix);
        }
        finally { IniStore.WriteText("PrivateLogs", ""); }
    }

    [Fact]
    public async Task Sent_and_received_can_be_hidden_and_the_search_lists_only_matching_messages()
    {
        using var t = new TempDir();
        try
        {
            var vm = Make(t, out _);
            await vm.Loading;

            vm.ShowSent = false;
            Assert.Equal(2, vm.Lines.Count);
            Assert.All(vm.Lines, l => Assert.False(l.IsSent));

            vm.ShowSent = true;
            vm.SearchText = "HERO";
            Assert.Single(vm.Lines);
            Assert.Equal("where is the hero", vm.Lines[0].Message);
            Assert.Equal("1 of 3 messages", vm.CountText);
        }
        finally { IniStore.WriteText("PrivateLogs", ""); }
    }

    [Fact]
    public async Task Scanning_then_picking_a_character_opens_its_account()
    {
        using var t = new TempDir();
        try
        {
            var vm = Make(t, out _);
            await vm.Loading;
            Assert.Empty(vm.CharacterResults);

            await vm.ScanAsync();
            vm.CharacterQuery = "tart g";

            var match = Assert.Single(vm.CharacterResults);
            Assert.Equal("Pop Tart", match.Account);

            vm.SelectedCharacterResult = match;
            await vm.Loading;

            Assert.Equal("Pop Tart", vm.SelectedAccount!.Name);
            Assert.Equal("it's me", vm.Lines.Single().Message);
        }
        finally { IniStore.WriteText("PrivateLogs", ""); }
    }

    [Fact]
    public async Task No_selected_installation_means_no_private_logs_to_show()
    {
        try
        {
            var vm = new PrivateLogsViewModel(new AppState(), new PrivateCharacterCache(Path.Combine(Path.GetTempPath(), "none-" + Guid.NewGuid().ToString("N") + ".json")), () => null);
            await vm.Loading;

            Assert.Empty(vm.Accounts);
            Assert.Equal("Select an installation and account.", vm.StatusText);
        }
        finally { IniStore.WriteText("PrivateLogs", ""); }
    }
}
