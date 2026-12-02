using CityHelper.Tools.ConfigSync;
using CityHelper.Tools.ConfigSync.ViewModels;
using Xunit;

namespace CityHelper.Tests;

/// <summary>Config Sync and Backup share one item list: each installation chooses what is synced and what is backed up.</summary>
public class ConfigSyncBackupSettingsTests
{
    private static readonly string[] Names = { "Live", "Beta" };

    [Fact]
    public void Sync_and_backup_items_are_saved_and_read_back_independently()
    {
        using var t = new TempDir();
        var path = Path.Combine(t.Path, "configsync.ini");
        var settings = ConfigSyncSettings.Load(Names, "Live", path);
        var live = settings.Find("Live")!;
        live.EnabledItems = new HashSet<string> { "binds", "mods" };
        live.BackupItems = new HashSet<string> { "binds", "player_notes", "costume_files" };
        settings.Save(path);

        var again = ConfigSyncSettings.Load(Names, "Live", path).Find("Live")!;

        Assert.Equal(new[] { "binds", "mods" }, again.EnabledItems.OrderBy(k => k));
        Assert.Equal(new[] { "binds", "costume_files", "player_notes" }, again.BackupItems.OrderBy(k => k));
    }

    [Fact]
    public void Settings_without_backup_flags_start_with_the_synced_items()
    {
        using var t = new TempDir();
        var path = Path.Combine(t.Path, "configsync.ini");
        Directory.CreateDirectory(t.Path);
        File.WriteAllText(path, "[General]\ndefault_environment = Live\n\n[Environment1]\nname = Live\nbinds = true\nmods = true\nplayer_notes = false\n");

        var live = ConfigSyncSettings.Load(Names, "Live", path).Find("Live")!;

        Assert.Equal(new[] { "binds", "mods" }, live.BackupItems.OrderBy(k => k));
    }

    [Fact]
    public void An_installation_that_uses_the_default_gets_the_defaults_backup_items()
    {
        using var t = new TempDir();
        var path = Path.Combine(t.Path, "configsync.ini");
        var settings = ConfigSyncSettings.Load(Names, "Live", path);
        settings.Find("Live")!.BackupItems = new HashSet<string> { "popmenus" };
        settings.Find("Beta")!.UseDefault = true;
        settings.Find("Beta")!.BackupItems = new HashSet<string> { "mods" };
        settings.Save(path);

        var again = ConfigSyncSettings.Load(Names, "Live", path);

        Assert.Equal(new[] { "popmenus" }, again.Effective("Beta").BackupItems);
    }

    [Fact]
    public void Options_grid_rows_carry_both_choices_and_write_them_back()
    {
        var live = new EnvironmentSettings("Live")
        {
            EnabledItems = new HashSet<string> { "binds" },
            BackupItems = new HashSet<string> { "binds", "mods" },
        };
        var editor = new EnvironmentEditor(live, isDefault: true);

        Assert.True(editor.ItemRows.Single(r => r.Key == "binds").Sync);
        Assert.False(editor.ItemRows.Single(r => r.Key == "mods").Sync);
        Assert.True(editor.ItemRows.Single(r => r.Key == "mods").Backup);

        editor.ItemRows.Single(r => r.Key == "mods").Sync = true;
        editor.ItemRows.Single(r => r.Key == "binds").Backup = false;
        var saved = editor.ToSettings();

        Assert.Equal(new[] { "binds", "mods" }, saved.EnabledItems.OrderBy(k => k));
        Assert.Equal(new[] { "mods" }, saved.BackupItems);
    }
}

/// <summary>The one backup item list older versions kept for all installations becomes each installation's own.</summary>
[Collection("ini")]
public class LegacyBackupItemsTests
{
    [Fact]
    public void The_old_global_backup_items_are_read_and_then_given_to_installations_without_backup_flags()
    {
        try
        {
            CityHelper.Services.IniStore.WriteText("Backup", "[Options]\nlocation = \n\n[Items]\nbinds = true\nmods = false\nplayer_notes = true\n");
            CityHelper.Services.IniStore.WriteText("ConfigSync", "[General]\ndefault_environment = Live\n\n[Environment1]\nname = Live\nmods = true\n");

            var legacy = CityHelper.Tools.Backup.BackupSettings.ReadLegacyItems();
            var live = ConfigSyncSettings.Load(new[] { "Live" }, "Live").Find("Live")!;

            Assert.Equal(new[] { "binds", "player_notes" }, legacy!.OrderBy(k => k));
            Assert.Equal(new[] { "binds", "player_notes" }, live.BackupItems.OrderBy(k => k));
            Assert.Equal(new[] { "mods" }, live.EnabledItems);      // what is synced is not touched
        }
        finally
        {
            CityHelper.Services.IniStore.WriteText("Backup", "");
            CityHelper.Services.IniStore.WriteText("ConfigSync", "");
        }
    }
}
