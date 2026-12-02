using CityHelper.Tools.ConfigSync;
using Xunit;

namespace CityHelper.Tests;

/// <summary>
/// Config Sync's log merge: private logs and changed weekly / monthly logs are merged line by line into the same file on both
/// sides, and a daily log that is on one side only is checked against the weekly / monthly log of its period first.
/// (In the "ini" collection: the merge reads Log Manager's copies folder.)
/// </summary>
[Collection("ini")]
public class ConfigSyncLogMergeTests
{
    private static string Local(TempDir t, string name) => Path.Combine(t.Path, "local", name);
    private static string Sync(TempDir t, string name) => Path.Combine(t.Path, "sync", name);

    // ------------------------------------------------------------ private logs

    [Fact]
    public void Private_logs_are_merged_to_their_unique_lines_in_timestamp_order_and_both_sides_get_the_same_file()
    {
        using var t = new TempDir();
        t.Write("local/Nosrac.txt", "02-13-2026 18:52:02 Psyber: one", "02-13-2026 18:52:21 -->Psyber: two");
        t.Write("sync/Nosrac.txt", "02-13-2026 18:52:02 Psyber: one", "02-14-2026 09:00:00 Psyber: three");

        var result = LogMerger.Merge(t.Dir("local"), t.Dir("sync"));

        var expected = new[]
        {
            "02-13-2026 18:52:02 Psyber: one",         // in both files: kept once
            "02-13-2026 18:52:21 -->Psyber: two",
            "02-14-2026 09:00:00 Psyber: three",
        };
        Assert.Equal(1, result.Merged);
        Assert.Equal(expected, File.ReadAllLines(Local(t, "Nosrac.txt")));
        Assert.Equal(expected, File.ReadAllLines(Sync(t, "Nosrac.txt")));
        Assert.Equal(File.ReadAllBytes(Local(t, "Nosrac.txt")), File.ReadAllBytes(Sync(t, "Nosrac.txt")));
    }

    [Fact]
    public void Private_log_lines_are_ordered_by_the_real_date_not_by_the_text()
    {
        using var t = new TempDir();
        // As text "01-02-2026" sorts before "12-31-2025"; as dates it is the other way round
        t.Write("local/Nosrac.txt", "01-02-2026 10:00:00 Psyber: later");
        t.Write("sync/Nosrac.txt", "12-31-2025 10:00:00 Psyber: earlier");

        LogMerger.Merge(t.Dir("local"), t.Dir("sync"));

        Assert.Equal(new[] { "12-31-2025 10:00:00 Psyber: earlier", "01-02-2026 10:00:00 Psyber: later" }, File.ReadAllLines(Local(t, "Nosrac.txt")));
    }

    [Fact]
    public void A_line_repeated_inside_one_private_log_is_not_collapsed()
    {
        using var t = new TempDir();
        t.Write("local/Nosrac.txt", "02-13-2026 18:52:02 Psyber: hi", "02-13-2026 18:52:02 Psyber: hi");
        t.Write("sync/Nosrac.txt", "02-13-2026 18:52:02 Psyber: hi", "02-14-2026 09:00:00 Psyber: new");

        LogMerger.Merge(t.Dir("local"), t.Dir("sync"));

        Assert.Equal(new[] { "02-13-2026 18:52:02 Psyber: hi", "02-13-2026 18:52:02 Psyber: hi", "02-14-2026 09:00:00 Psyber: new" },
                     File.ReadAllLines(Sync(t, "Nosrac.txt")));
    }

    [Fact]
    public void A_private_log_on_one_side_only_is_copied_to_the_other()
    {
        using var t = new TempDir();
        t.Write("local/Alpha.txt", "02-13-2026 18:52:02 A: hi");
        t.Write("sync/Beta.txt", "02-14-2026 09:00:00 B: yo");

        var result = LogMerger.Merge(t.Dir("local"), t.Dir("sync"));

        Assert.Equal(2, result.Copied);
        Assert.True(File.Exists(Sync(t, "Alpha.txt")));
        Assert.True(File.Exists(Local(t, "Beta.txt")));
    }

    // ------------------------------------------------------------ weekly and monthly logs

    [Fact]
    public void Weekly_and_monthly_logs_changed_on_both_sides_are_merged_into_the_same_file()
    {
        using var t = new TempDir();
        t.Write("local/chatlogWeekly 2026-11-09.txt", "2026-11-10 10:00:00 [Local] A: tue");
        t.Write("sync/chatlogWeekly 2026-11-09.txt", "2026-11-11 10:00:00 [Local] B: wed", "2026-11-10 10:00:00 [Local] A: tue");
        t.Write("local/chatlogMonthly 2026-11-01.txt", "2026-11-20 10:00:00 [Local] A: twentieth");
        t.Write("sync/chatlogMonthly 2026-11-01.txt", "2026-11-05 10:00:00 [Local] B: fifth");

        var result = LogMerger.Merge(t.Dir("local"), t.Dir("sync"));

        Assert.Equal(2, result.Merged);
        var weekly = new[] { "2026-11-10 10:00:00 [Local] A: tue", "2026-11-11 10:00:00 [Local] B: wed" };
        var monthly = new[] { "2026-11-05 10:00:00 [Local] B: fifth", "2026-11-20 10:00:00 [Local] A: twentieth" };
        Assert.Equal(weekly, File.ReadAllLines(Local(t, "chatlogWeekly 2026-11-09.txt")));
        Assert.Equal(weekly, File.ReadAllLines(Sync(t, "chatlogWeekly 2026-11-09.txt")));
        Assert.Equal(monthly, File.ReadAllLines(Local(t, "chatlogMonthly 2026-11-01.txt")));
        Assert.Equal(monthly, File.ReadAllLines(Sync(t, "chatlogMonthly 2026-11-01.txt")));
    }

    // ------------------------------------------------------------ dailies on one side only

    private const string X = "2026-11-10 10:00:00 [Local] A: hi";
    private const string Y = "2026-11-11 10:00:00 [Local] B: yo";

    [Fact]
    public void A_local_daily_that_is_in_the_sync_folders_weekly_is_discarded_and_the_weekly_goes_to_both()
    {
        using var t = new TempDir();
        t.Write("local/chatlog 2026-11-10.txt", X);
        t.Write("sync/chatlogWeekly 2026-11-09.txt", X, Y);

        var result = LogMerger.Merge(t.Dir("local"), t.Dir("sync"), validateOrphans: true);

        Assert.Equal(1, result.Discarded);
        Assert.Equal(1, result.Copied);                                             // the weekly log, to the local side
        Assert.False(File.Exists(Local(t, "chatlog 2026-11-10.txt")));
        Assert.True(File.Exists(Path.Combine(t.Path, "local", "Archive", "chatlog 2026-11-10.txt")));    // moved, not deleted
        Assert.False(File.Exists(Sync(t, "chatlog 2026-11-10.txt")));               // and not copied across
        Assert.Equal(new[] { X, Y }, File.ReadAllLines(Local(t, "chatlogWeekly 2026-11-09.txt")));
        Assert.Equal(new[] { X, Y }, File.ReadAllLines(Sync(t, "chatlogWeekly 2026-11-09.txt")));
    }

    [Fact]
    public void A_sync_daily_that_is_in_the_local_weekly_is_discarded_and_the_weekly_goes_to_both()
    {
        using var t = new TempDir();
        t.Write("local/chatlogWeekly 2026-11-09.txt", X, Y);
        t.Write("sync/chatlog 2026-11-10.txt", X);

        var result = LogMerger.Merge(t.Dir("local"), t.Dir("sync"), validateOrphans: true);

        Assert.Equal(1, result.Discarded);
        Assert.Equal(1, result.Copied);                                             // the weekly log, to the sync folder
        Assert.False(File.Exists(Local(t, "chatlog 2026-11-10.txt")));
        Assert.False(File.Exists(Sync(t, "chatlog 2026-11-10.txt")));
        Assert.True(File.Exists(Path.Combine(t.Path, "sync", "Archive", "chatlog 2026-11-10.txt")));
        Assert.Equal(new[] { X, Y }, File.ReadAllLines(Sync(t, "chatlogWeekly 2026-11-09.txt")));
    }

    [Fact]
    public void A_daily_is_checked_against_the_weekly_logs_of_both_sides_taken_together()
    {
        using var t = new TempDir();
        t.Write("local/chatlogWeekly 2026-11-09.txt", X);              // each weekly log has only one of the two entries...
        t.Write("sync/chatlogWeekly 2026-11-09.txt", Y);
        t.Write("local/chatlog 2026-11-10.txt", X, Y);                 // ...the daily log has both

        var result = LogMerger.Merge(t.Dir("local"), t.Dir("sync"), validateOrphans: true);

        Assert.Equal(1, result.Merged);                                              // the weekly logs, into the same file
        Assert.Equal(1, result.Discarded);                                           // and then the daily is inside them
        Assert.False(File.Exists(Sync(t, "chatlog 2026-11-10.txt")));
        Assert.Equal(new[] { X, Y }, File.ReadAllLines(Local(t, "chatlogWeekly 2026-11-09.txt")));
        Assert.Equal(new[] { X, Y }, File.ReadAllLines(Sync(t, "chatlogWeekly 2026-11-09.txt")));
    }

    [Fact]
    public void A_daily_that_is_not_in_the_weekly_log_is_copied_across_as_usual()
    {
        using var t = new TempDir();
        t.Write("local/chatlogWeekly 2026-11-09.txt", Y);
        t.Write("local/chatlog 2026-11-10.txt", X);                    // X is not in the weekly log

        var result = LogMerger.Merge(t.Dir("local"), t.Dir("sync"), validateOrphans: true);

        Assert.Equal(0, result.Discarded);
        Assert.True(File.Exists(Local(t, "chatlog 2026-11-10.txt")));
        Assert.True(File.Exists(Sync(t, "chatlog 2026-11-10.txt")));
        Assert.True(File.Exists(Sync(t, "chatlogWeekly 2026-11-09.txt")));
    }

    [Fact]
    public void A_daily_on_both_sides_that_is_in_a_monthly_log_is_discarded_from_both()
    {
        using var t = new TempDir();
        t.Write("local/chatlogMonthly 2026-11-01.txt", X, Y);
        t.Write("local/chatlog 2026-11-10.txt", X);
        t.Write("sync/chatlog 2026-11-10.txt", X);

        var result = LogMerger.Merge(t.Dir("local"), t.Dir("sync"), validateOrphans: true);

        Assert.Equal(2, result.Discarded);
        Assert.False(File.Exists(Local(t, "chatlog 2026-11-10.txt")));
        Assert.False(File.Exists(Sync(t, "chatlog 2026-11-10.txt")));
        Assert.True(File.Exists(Sync(t, "chatlogMonthly 2026-11-01.txt")));
    }

    [Fact]
    public void Without_the_option_dailies_are_never_discarded()
    {
        using var t = new TempDir();
        t.Write("local/chatlog 2026-11-10.txt", X);
        t.Write("sync/chatlogWeekly 2026-11-09.txt", X, Y);

        var result = LogMerger.Merge(t.Dir("local"), t.Dir("sync"), validateOrphans: false);

        Assert.Equal(0, result.Discarded);
        Assert.True(File.Exists(Sync(t, "chatlog 2026-11-10.txt")));
    }

    [Fact]
    public void A_daily_is_kept_when_a_weekly_log_could_not_be_brought_up_to_date()
    {
        using var t = new TempDir();
        t.Write("local/chatlogWeekly 2026-11-09.txt", X);
        t.Write("sync/chatlogWeekly 2026-11-09.txt", Y);
        t.Write("local/chatlog 2026-11-10.txt", X, Y);
        var blocked = Sync(t, "chatlogWeekly 2026-11-09.txt");
        File.SetAttributes(blocked, FileAttributes.ReadOnly);                        // the merge can't write this one
        try
        {
            var result = LogMerger.Merge(t.Dir("local"), t.Dir("sync"), validateOrphans: true);

            Assert.Single(result.Errors);
            Assert.Equal(0, result.Discarded);
            Assert.True(File.Exists(Local(t, "chatlog 2026-11-10.txt")));            // nothing is discarded on an unfinished merge
        }
        finally { File.SetAttributes(blocked, FileAttributes.Normal); }
    }

    // ------------------------------------------------------------ the plan and the scan agree

    [Fact]
    public void The_scan_sees_a_difference_until_the_merge_has_been_done_and_not_after()
    {
        using var t = new TempDir();
        t.Write("local/chatlog 2026-11-10.txt", X);
        t.Write("sync/chatlogWeekly 2026-11-09.txt", X, Y);
        t.Write("local/Nosrac.txt", "02-13-2026 18:52:02 Psyber: one");
        t.Write("sync/Nosrac.txt", "02-14-2026 09:00:00 Psyber: two");

        Assert.True(LogMerger.HasDifferences(t.Dir("local"), t.Dir("sync"), validateOrphans: true));
        LogMerger.Merge(t.Dir("local"), t.Dir("sync"), validateOrphans: true);

        Assert.False(LogMerger.HasDifferences(t.Dir("local"), t.Dir("sync"), validateOrphans: true));
        var again = LogMerger.Merge(t.Dir("local"), t.Dir("sync"), validateOrphans: true);
        Assert.Equal(0, again.Copied + again.Merged + again.Discarded);              // a second sync has nothing left to do
    }

    [Fact]
    public void A_discard_alone_counts_as_a_difference()
    {
        using var t = new TempDir();
        t.Write("local/chatlogWeekly 2026-11-09.txt", X, Y);
        t.Write("sync/chatlogWeekly 2026-11-09.txt", X, Y);
        t.Write("local/chatlog 2026-11-10.txt", X);                    // the only thing to do: discard this daily

        Assert.True(LogMerger.HasDifferences(t.Dir("local"), t.Dir("sync"), validateOrphans: true));
        Assert.True(LogMerger.HasDifferences(t.Dir("local"), t.Dir("sync"), validateOrphans: false));   // (without the option it is copied)
    }

    // ------------------------------------------------------------ very large logs

    [Fact]
    public void A_log_too_large_to_merge_is_left_as_it_is_with_a_message()
    {
        using var t = new TempDir();
        t.Write("local/Nosrac.txt", "02-13-2026 18:52:02 Psyber: one");
        t.Write("sync/Nosrac.txt", "02-14-2026 09:00:00 Psyber: two");
        var before = File.ReadAllBytes(Local(t, "Nosrac.txt"));
        var limit = LogMerger.MaxMergeBytes;
        LogMerger.MaxMergeBytes = 10;
        try
        {
            var result = LogMerger.Merge(t.Dir("local"), t.Dir("sync"));

            Assert.Equal(0, result.Merged);
            Assert.Contains("too large to merge", Assert.Single(result.Errors));
            Assert.Equal(before, File.ReadAllBytes(Local(t, "Nosrac.txt")));
        }
        finally { LogMerger.MaxMergeBytes = limit; }
    }
}
