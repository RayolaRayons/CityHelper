using System.Text;
using CityHelper.Services;
using CityHelper.Tools.Logs.PrivateLogs;
using CityHelper.Tools.Logs.ViewModels;
using Xunit;

namespace CityHelper.Tests;

/// <summary>Taking the AFK auto-replies ("[AUTO-REPLY -- User is away]") out of a private log.</summary>
public class PrivateLogCleanerTests
{
    // Four messages worth keeping or removing, with a continuation line after one of each
    private static readonly string[] Original =
    {
        "06-24-2026 22:50:40 Psyber: hello there, café ñ",
        "06-24-2026 22:50:52 -->Psyber:  [AUTO-REPLY -- User is away] guarded and careful",
        "this goes with the auto-reply above",
        "06-24-2026 22:51:10 Psyber: [auto-reply -- user is away] their own auto reply",
        "06-24-2026 22:51:30 Psyber: a real answer",
        "this goes with the real answer",
    };

    private static readonly string[] Kept =
    {
        "06-24-2026 22:50:40 Psyber: hello there, café ñ",
        "06-24-2026 22:51:30 Psyber: a real answer",
        "this goes with the real answer",
    };

    private static byte[] Bytes(IEnumerable<string> lines, string newline) =>
        new UTF8Encoding(false).GetBytes(string.Join(newline, lines) + newline);

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void The_AFK_messages_go_with_their_continuation_lines_and_the_rest_is_kept_byte_for_byte(string newline)
    {
        using var t = new TempDir();
        var path = Path.Combine(t.Dir("private"), "Nosrac.txt");
        File.WriteAllBytes(path, Bytes(Original, newline));

        var result = PrivateLogCleaner.Remove(path, keepCopy: false, copiesDirectory: Path.Combine(t.Path, "Archive"));

        Assert.Null(result.Problem);
        Assert.Equal(2, result.Messages);                        // the one you sent and the one you got
        Assert.Equal(3, result.Lines);                           // and the line that went with the first
        Assert.Equal(Bytes(Kept, newline), File.ReadAllBytes(path));       // accents and line endings untouched
        Assert.False(File.Exists(path + ".afk.tmp"));
    }

    [Fact]
    public void Count_says_how_many_without_changing_the_file()
    {
        using var t = new TempDir();
        var path = Path.Combine(t.Dir("private"), "Nosrac.txt");
        File.WriteAllBytes(path, Bytes(Original, "\n"));

        Assert.Equal((2, 3), PrivateLogCleaner.Count(path));
        Assert.Equal(Bytes(Original, "\n"), File.ReadAllBytes(path));
    }

    [Fact]
    public void A_copy_of_the_original_is_kept_when_asked_and_only_then()
    {
        using var t = new TempDir();
        var path = Path.Combine(t.Dir("private"), "Nosrac.txt");
        var copies = Path.Combine(t.Path, "Archive");
        File.WriteAllBytes(path, Bytes(Original, "\n"));

        var kept = PrivateLogCleaner.Remove(path, keepCopy: true, copiesDirectory: copies);

        Assert.NotNull(kept.CopyPath);
        Assert.StartsWith("Nosrac_", Path.GetFileName(kept.CopyPath));
        Assert.Equal(Bytes(Original, "\n"), File.ReadAllBytes(kept.CopyPath!));      // the copy is the log as it was

        File.WriteAllBytes(path, Bytes(Original, "\n"));
        Directory.Delete(copies, true);
        var none = PrivateLogCleaner.Remove(path, keepCopy: false, copiesDirectory: copies);

        Assert.Null(none.CopyPath);
        Assert.False(Directory.Exists(copies));
    }

    [Fact]
    public void A_log_without_AFK_messages_is_left_alone_with_no_copy()
    {
        using var t = new TempDir();
        var path = Path.Combine(t.Dir("private"), "Nosrac.txt");
        File.WriteAllBytes(path, Bytes(Kept, "\n"));
        var stamp = File.GetLastWriteTimeUtc(path);

        var result = PrivateLogCleaner.Remove(path, keepCopy: true, copiesDirectory: Path.Combine(t.Path, "Archive"));

        Assert.Equal(new AfkRemoval(0, 0, null, null), result);
        Assert.Equal(Bytes(Kept, "\n"), File.ReadAllBytes(path));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(path));
        Assert.False(Directory.Exists(Path.Combine(t.Path, "Archive")));
        Assert.False(File.Exists(path + ".afk.tmp"));
    }

    [Fact]
    public void A_log_the_game_has_open_is_left_alone()
    {
        using var t = new TempDir();
        var path = Path.Combine(t.Dir("private"), "Nosrac.txt");
        File.WriteAllBytes(path, Bytes(Original, "\n"));

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))        // the game holds it
        {
            var result = PrivateLogCleaner.Remove(path, keepCopy: true, copiesDirectory: Path.Combine(t.Path, "Archive"));
            Assert.Contains("open in the game", result.Problem);
        }
        Assert.Equal(Bytes(Original, "\n"), File.ReadAllBytes(path));
    }

    [Fact]
    public void A_byte_order_mark_is_kept_even_when_the_first_line_is_removed()
    {
        using var t = new TempDir();
        var path = Path.Combine(t.Dir("private"), "Nosrac.txt");
        var bom = new byte[] { 0xEF, 0xBB, 0xBF };
        var lines = new[] { "06-24-2026 22:50:52 -->Psyber: [AUTO-REPLY -- User is away] first", "06-24-2026 22:51:30 Psyber: second" };
        File.WriteAllBytes(path, bom.Concat(Bytes(lines, "\n")).ToArray());

        var result = PrivateLogCleaner.Remove(path, keepCopy: false, copiesDirectory: t.Path);

        Assert.Equal(1, result.Messages);
        Assert.Equal(bom.Concat(Bytes(lines.Skip(1), "\n")).ToArray(), File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData("[AUTO-REPLY -- User is away] hi", true)]
    [InlineData("[auto-reply -- user is away]", true)]
    [InlineData("thanks [AUTO-REPLY -- User is away] later", true)]
    [InlineData("I am away", false)]
    [InlineData("[AUTO-REPLY] something else", false)]
    public void Which_messages_count_as_AFK(string message, bool afk)
    {
        Assert.Equal(afk, PrivateLogCleaner.IsAfkMessage(message));
    }
}

/// <summary>The Remove AFK Messages button of the Private tab. (Its settings are in the shared ini.)</summary>
[Collection("ini")]
public class PrivateLogsRemoveAfkTests
{
    private static string Logs(TempDir t)
    {
        var dir = t.Dir("private");
        File.WriteAllLines(Path.Combine(dir, "Nosrac.txt"), new[]
        {
            "06-24-2026 22:50:40 Psyber: hello",
            "06-24-2026 22:50:52 -->Psyber:  [AUTO-REPLY -- User is away] guarded and careful",
            "06-24-2026 22:51:10 Psyber: [AUTO-REPLY -- User is away] busy",
            "06-24-2026 22:51:30 Psyber: back now",
        });
        File.WriteAllLines(Path.Combine(dir, "Pop Tart.txt"), new[] { "06-25-2026 10:00:00 Tart Girl: it's me" });
        return dir;
    }

    private static PrivateLogsViewModel Open(TempDir t, string dir) =>
        new(new AppState(), new PrivateCharacterCache(Path.Combine(t.Path, "characters.json")), () => dir);

    private static void CleanIni() { IniStore.WriteText("PrivateLogs", ""); IniStore.WriteText("LogManager", ""); }

    [Fact]
    public async Task Confirming_removes_the_AFK_messages_keeps_a_copy_and_shows_the_log_again()
    {
        using var t = new TempDir();
        CleanIni();
        try
        {
            var dir = Logs(t);
            var vm = Open(t, dir);
            await vm.Loading;
            Assert.Equal(4, vm.Lines.Count);
            string? asked = null;
            vm.Confirm = q => { asked = q; return Task.FromResult(true); };

            await vm.RemoveAfkAsync();

            Assert.Contains("Remove 2 AFK message(s) from Nosrac?", asked);
            Assert.Equal(new[] { "hello", "back now" }, vm.Lines.Select(l => l.Message));
            Assert.Equal(new[] { "hello", "back now" }, PrivateLogParser.Read(Path.Combine(dir, "Nosrac.txt")).Select(e => e.Message));
            Assert.StartsWith("Removed 2 AFK message(s) from Nosrac; a copy was kept (Nosrac_", vm.StatusText);
            Assert.Single(Directory.GetFiles(Path.Combine(t.Path, "Archive")));        // beside the other log copies
            Assert.True(vm.RemoveAfkCommand.CanExecute(null));
        }
        finally { CleanIni(); }
    }

    [Fact]
    public async Task Saying_no_changes_nothing()
    {
        using var t = new TempDir();
        CleanIni();
        try
        {
            var dir = Logs(t);
            var before = File.ReadAllBytes(Path.Combine(dir, "Nosrac.txt"));
            var vm = Open(t, dir);
            await vm.Loading;
            vm.Confirm = _ => Task.FromResult(false);

            await vm.RemoveAfkAsync();

            Assert.Equal(before, File.ReadAllBytes(Path.Combine(dir, "Nosrac.txt")));
            Assert.Equal(4, vm.Lines.Count);
            Assert.Contains("cancelled", vm.StatusText);
            Assert.False(Directory.Exists(Path.Combine(t.Path, "Archive")));
        }
        finally { CleanIni(); }
    }

    [Fact]
    public async Task A_log_with_no_AFK_messages_does_not_ask()
    {
        using var t = new TempDir();
        CleanIni();
        try
        {
            var vm = Open(t, Logs(t));
            await vm.Loading;
            vm.SelectedAccount = vm.Accounts.Single(a => a.Name == "Pop Tart");
            await vm.Loading;
            var asked = false;
            vm.Confirm = _ => { asked = true; return Task.FromResult(true); };

            await vm.RemoveAfkAsync();

            Assert.False(asked);
            Assert.Equal("Pop Tart: there are no AFK messages.", vm.StatusText);
        }
        finally { CleanIni(); }
    }

    [Fact]
    public void The_button_needs_an_open_log()
    {
        try
        {
            var vm = new PrivateLogsViewModel(new AppState(), new PrivateCharacterCache(Path.Combine(Path.GetTempPath(), "none-" + Guid.NewGuid().ToString("N") + ".json")), () => null);

            Assert.False(vm.RemoveAfkCommand.CanExecute(null));
        }
        finally { CleanIni(); }
    }
}
