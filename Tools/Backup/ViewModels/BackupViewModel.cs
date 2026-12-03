using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using CityHelper.Models;
using CityHelper.Services;
using CityHelper.Tools.ConfigSync;
using CityHelper.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CityHelper.Tools.Backup.ViewModels;

/// <summary>One line of the backup list.</summary>
public sealed class BackupRow
{
    public BackupRow(BackupInfo info)
    {
        Info = info;
        DateText = info.Created.ToString("yyyy-MM-dd HH:mm:ss");
        SizeText = info.Size >= 1L << 30 ? $"{info.Size / (double)(1L << 30):0.00} GB"
                 : info.Size >= 1L << 20 ? $"{info.Size / (double)(1L << 20):0.0} MB"
                 : $"{Math.Max(1, info.Size / 1024)} KB";
        ItemsText = string.Join(", ", info.Items.Select(i => i.Name));
    }

    public BackupInfo Info { get; }
    public string DateText { get; }
    public string Installation => Info.Installation;
    public string Account => Info.Account;
    public string ItemsText { get; }
    public string SizeText { get; }
}

/// <summary>Lists the backups in the backup folder; creating, recovering and deleting are driven from the view (they need windows).</summary>
public sealed partial class BackupViewModel : ViewModelBase
{
    private readonly AppState _state;

    public BackupViewModel(AppState state)
    {
        _state = state;
        Refresh();
    }

    public ObservableCollection<BackupRow> Backups { get; } = new();

    [ObservableProperty] private BackupRow? _selectedBackup;
    [ObservableProperty] private string _locationText = "";
    [ObservableProperty] private string _statusText = "";

    public string Location => BackupSettings.Load().EffectiveLocation(_state);

    /// <summary>Re-reads the backup folder (a new location, or backups made elsewhere).</summary>
    [RelayCommand]
    public void Refresh()
    {
        var settings = BackupSettings.Load();
        var location = settings.EffectiveLocation(_state);
        LocationText = "Backup folder: " + location;

        var selectedPath = SelectedBackup?.Info.Path;
        Backups.Clear();
        foreach (var info in BackupService.List(location))
            Backups.Add(new BackupRow(info));
        SelectedBackup = Backups.FirstOrDefault(b => b.Info.Path == selectedPath);

        StatusText = Backups.Count == 0
            ? "No backups yet. Create Backup saves a snapshot of the items ticked under Options > Config Sync & Backup."
            : $"{Backups.Count} backup(s).";
    }

    // ------------------------------------------------------------ create

    private ConfigSyncSettings LoadSync() =>
        ConfigSyncSettings.Load(_state.Installations.Select(i => i.Name).ToList(), _state.Installations.FirstOrDefault(i => i.IsDefault)?.Name);

    /// <summary>A reason a backup can't be made now, or null.</summary>
    public string? CheckCanCreate() =>
        _state.SelectedInstallation is null ? "Select an installation first."
        : _state.SelectedAccount is null ? "Select an account first (some items are kept per account)."
        : null;

    /// <summary>Makes the backup (call off the UI thread).</summary>
    public BackupResult CreateBackup(IProgress<(string Message, int Done, int Total)> progress, CancellationToken cancel)
    {
        var inst = _state.SelectedInstallation!;
        var account = _state.SelectedAccount!;
        var settings = BackupSettings.Load();
        var sync = LoadSync();
        // The game environment folder (live, beta...) and the items to save are this installation's, as set in Options
        var env = sync.Find(inst.Name)?.GameEnvironment ?? SyncItems.DefaultGameEnvironment;
        return BackupService.Create(inst.Path, inst.Name, account.Name, env, sync.Effective(inst.Name).BackupItems,
                                    settings.EffectiveLocation(_state), progress, cancel);
    }

    public string DescribeCreated(BackupResult result)
    {
        Refresh();
        string text =
            result.Cancelled ? "Backup stopped; nothing was saved."
            : result.Problem != null ? "Backup failed: " + result.Problem
            : $"Backup saved: {Path.GetFileName(result.Path)} ({result.Files:N0} files)."
              + (result.Errors.Count > 0 ? $" {result.Errors.Count} file(s) could not be read: " + string.Join("; ", result.Errors.Take(3)) : "");
        StatusText = text;
        return text;
    }

    // ------------------------------------------------------------ recover / delete

    /// <summary>The installation a backup belongs to (by name), or the selected one if that is gone.</summary>
    public (Installation? Installation, bool Exact) TargetFor(BackupInfo info)
    {
        var named = _state.Installations.FirstOrDefault(i => i.Name.Equals(info.Installation, StringComparison.OrdinalIgnoreCase));
        return named != null ? (named, true) : (_state.SelectedInstallation, false);
    }

    public RestoreResult Restore(BackupInfo info, Installation target, System.Collections.Generic.IEnumerable<string> keys,
                                 IProgress<(string Message, int Done, int Total)> progress, CancellationToken cancel) =>
        BackupService.Restore(info.Path, target.Path, keys, progress, cancel);

    public bool DeleteSelected(out string message)
    {
        if (SelectedBackup is not { } row)
        {
            message = "Select a backup first.";
            return false;
        }
        try
        {
            File.Delete(row.Info.Path);
            message = "Deleted " + Path.GetFileName(row.Info.Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            message = "Could not delete it: " + ex.Message;
            return false;
        }
        Refresh();
        StatusText = message;
        return true;
    }
}
