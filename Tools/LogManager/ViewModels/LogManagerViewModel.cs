using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CityHelper.Services;
using CityHelper.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CityHelper.Tools.LogManager.ViewModels;

public sealed partial class LogFileViewModel : ObservableObject
{
    public LogFileViewModel(FileInfo file, LogScanEntry? scan = null)
    {
        Path = file.FullName;
        Name = file.Name;
        SizeBytes = file.Length;
        Modified = file.LastWriteTime;
        SizeText = FormatSize(file.Length);
        ModifiedText = file.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
        Date = LogOperations.DateOf(file.FullName);
        IsDaily = LogOperations.IsDailyLog(file.Name);
        IsMerged = LogOperations.IsMergedLog(file.Name);
        IsInUse = LogOperations.IsOpenElsewhere(file.FullName);
        File = file;
        ShowScan(scan);
    }

    public FileInfo File { get; }

    /// <summary>Lines Cleanup, Insert Channels and Fix System would change, from the last scan (empty if not scanned).</summary>
    [ObservableProperty] private string _cleanupText = "";
    [ObservableProperty] private string _insertText = "";
    [ObservableProperty] private string _fixText = "";

    /// <summary>The same counts as numbers (null if not scanned), for sorting.</summary>
    public int? CleanupCount { get; private set; }
    public int? InsertCount { get; private set; }
    public int? FixCount { get; private set; }

    public long SizeBytes { get; }
    public DateTime Modified { get; }

    public void ShowScan(LogScanEntry? scan)
    {
        CleanupCount = scan?.Cleanup;
        InsertCount = scan?.Insert;
        FixCount = scan?.Fix;
        CleanupText = scan is null ? "" : scan.Cleanup.ToString("N0");
        InsertText = scan is null ? "" : scan.Insert.ToString("N0");
        FixText = scan is null ? "" : scan.Fix.ToString("N0");
    }

    public string Path { get; }
    public string Name { get; }

    /// <summary>The date in the file name (the file's date if it has none); the list is ordered by it.</summary>
    public DateTime Date { get; }

    /// <summary>A single day's log as written by the game (not a merged file).</summary>
    public bool IsDaily { get; }

    /// <summary>A log made by a merge (weekly, monthly or merged).</summary>
    public bool IsMerged { get; }

    /// <summary>The game has the file open right now, so merging and cleanup leave it alone.</summary>
    public bool IsInUse { get; }

    public string DisplayName => IsInUse ? Name + "   (open in the game)" : Name;
    public string SizeText { get; }
    public string ModifiedText { get; }

    [ObservableProperty]
    private bool _isChecked;

    // A log the game has open can't be checked (merging and cleanup leave it alone)
    partial void OnIsCheckedChanged(bool value)
    {
        if (value && IsInUse)
            IsChecked = false;
    }

    private static string FormatSize(long bytes) =>
        bytes >= 1 << 20 ? $"{bytes / (double)(1 << 20):0.0} MB" :
        bytes >= 1 << 10 ? $"{bytes / (double)(1 << 10):0.#} KB" : $"{bytes} B";
}

/// <summary>Lists the selected account's log files and merges / trims the selected ones.</summary>
public sealed partial class LogManagerViewModel : ViewModelBase
{
    private readonly AppState _state;
    private int _version;

    public LogManagerViewModel(AppState state)
    {
        _state = state;
        _state.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppState.SelectedInstallation) or nameof(AppState.SelectedAccount))
                Refresh(keepChecks: false);
        };
        RefreshOptions();
        Refresh(keepChecks: false);
    }

    public ObservableCollection<LogFileViewModel> Files { get; } = new();

    /// <summary>
    /// The period merge button: "Merge Weekly" / "Merge Monthly" for the merge type chosen in Options. It is always shown;
    /// with "No merge" it is disabled and its tooltip says what to set.
    /// </summary>
    [ObservableProperty] private string _periodMergeText = "Merge Weekly / Monthly";
    [ObservableProperty] private string _periodMergeTip = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MergePeriodCommand))]
    private bool _hasMergeScope;

    /// <summary>Reads the merge type from the options again (at start, and after the options were saved).</summary>
    public void RefreshOptions()
    {
        var type = LogManagerSettings.Load().MergeType;
        HasMergeScope = type != MergeType.Selected;
        PeriodMergeText = type switch { MergeType.Weekly => "Merge Weekly", MergeType.Monthly => "Merge Monthly", _ => "Merge Weekly / Monthly" };
        PeriodMergeTip = HasMergeScope
            ? "Combines the selected daily logs (or all the daily logs if none are selected) into one file per week or month, as chosen under Options > Logs (Merge type). Logs open in the game are skipped."
            : "Choose Weekly or Monthly as the Merge type under Options > Logs to use this button. It then combines the selected daily logs into one file per week or month.";
    }

    /// <summary>"Scan All" when no file is checked, otherwise "Scan Selected (n)".</summary>
    [ObservableProperty] private string _scanText = "Scan All";

    /// <summary>
    /// The header checkbox: checked when every file that can be selected is, empty when none is, and mixed in between.
    /// Setting it checks or unchecks them all (a click on the mixed state checks all).
    /// </summary>
    public bool? AllChecked
    {
        get => _allChecked;
        set
        {
            if (value == false && _allChecked == null)
                value = true;
            _updatingAll = true;
            foreach (var f in Files.Where(f => !f.IsInUse))
                f.IsChecked = value == true;
            _updatingAll = false;
            UpdateScanText();
            OnPropertyChanged();
        }
    }

    private bool? _allChecked = false;
    private bool _updatingAll;

    /// <summary>Follows the checkboxes: the Scan button's label and the header checkbox.</summary>
    private void UpdateScanText()
    {
        int n = Files.Count(f => f.IsChecked);
        ScanText = n == 0 ? "Scan All" : $"Scan Selected ({n})";

        var selectable = Files.Where(f => !f.IsInUse).ToList();
        bool? all = !selectable.Any(f => f.IsChecked) ? false : selectable.All(f => f.IsChecked) ? true : null;
        if (all != _allChecked)
        {
            _allChecked = all;
            OnPropertyChanged(nameof(AllChecked));
        }
    }

    // --- Sorting: click a column heading to sort by it, again to reverse ---

    private string _sortColumn = "File";
    private bool _sortDescending = true;       // newest first, as the list always was

    public string FileHeader => Header("File");
    public string SizeHeader => Header("Size");
    public string ModifiedHeader => Header("Modified");
    public string CleanupHeader => Header("Cleanup");
    public string InsertHeader => Header("Insert");
    public string FixHeader => Header("Fix");

    private string Header(string column) => _sortColumn != column ? column : column + (_sortDescending ? " ▼" : " ▲");

    [RelayCommand]
    private void SortBy(string column)
    {
        _sortDescending = _sortColumn == column && !_sortDescending;
        _sortColumn = column;
        foreach (var name in new[] { nameof(FileHeader), nameof(SizeHeader), nameof(ModifiedHeader), nameof(CleanupHeader), nameof(InsertHeader), nameof(FixHeader) })
            OnPropertyChanged(name);
        ApplySort();
    }

    /// <summary>Puts the list in the chosen order (the file name breaks ties). Checks stay as they are.</summary>
    private void ApplySort()
    {
        IOrderedEnumerable<LogFileViewModel> By<T>(Func<LogFileViewModel, T> key) =>
            _sortDescending ? Files.OrderByDescending(key) : Files.OrderBy(key);

        var ordered = (_sortColumn switch
        {
            "Size" => By(f => f.SizeBytes),
            "Modified" => By(f => f.Modified),
            "Cleanup" => By(f => f.CleanupCount ?? -1),
            "Insert" => By(f => f.InsertCount ?? -1),
            "Fix" => By(f => f.FixCount ?? -1),
            _ => By(f => f.Date),
        }).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();

        if (ordered.SequenceEqual(Files))
            return;
        for (int i = 0; i < ordered.Count; i++)
        {
            int from = Files.IndexOf(ordered[i]);
            if (from != i)
                Files.Move(from, i);
        }
    }

    [ObservableProperty]
    private string _folderText = "";

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MergeCommand), nameof(MergePeriodCommand), nameof(InsertChannelsCommand), nameof(FixSystemCommand), nameof(CleanupCommand), nameof(ScanFilesCommand))]
    private bool _isBusy;

    private string? LogDirectory =>
        _state.SelectedInstallation is { } inst && _state.SelectedAccount is { } account
            ? Path.Combine(inst.Path, "accounts", account.Name, "logs")
            : null;

    /// <summary>Re-reads the folder. Checked files stay checked on a manual refresh.</summary>
    [RelayCommand]
    private void Refresh() => Refresh(keepChecks: true);

    /// <summary>
    /// The background upkeep switched on in Options: archives the daily logs that are already inside a weekly / monthly
    /// log. Re-lists the folder if anything changed. (The automatic System channel fix is not done here: it is done
    /// when a merge is started.)
    /// </summary>
    private async Task MaintainAsync(string dir, LogManagerSettings settings)
    {
        int version = _version;
        var result = await Task.Run(() =>
        {
            var sum = new LogOperationResult();
            if (settings.ValidateOrphanedDailies)
            {
                var orphans = LogOperations.ArchiveContainedDailies(dir, settings.CopiesFolder);
                sum.Messages.AddRange(orphans.Messages);
                sum.Errors.AddRange(orphans.Errors);
            }
            return sum;
        });
        if (version != _version || result.Messages.Count == 0 && result.Errors.Count == 0)
            return;
        Refresh(keepChecks: true, validate: false);
        StatusText = Summarize(result);
    }

    private void Refresh(bool keepChecks, bool validate = true)
    {
        _version++;
        var previouslyChecked = keepChecks
            ? Files.Where(f => f.IsChecked).Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>();
        Files.Clear();
        UpdateScanText();
        var channelKey = LogScanCache.ChannelKey(LogManagerSettings.Load().IncludedChannels);

        var dir = LogDirectory;
        if (dir is null)
        {
            FolderText = "";
            StatusText = "Select an installation and account.";
            return;
        }

        FolderText = dir;
        if (!Directory.Exists(dir))
        {
            StatusText = "This account has no logs folder.";
            return;
        }

        try
        {
            // Only the .txt logs directly in the folder (private chat and the Archive subfolder are separate)
            // In sequence by the date in the file name, newest at the top, so merged files sit among the days they cover
            var infos = new DirectoryInfo(dir).EnumerateFiles("*.txt", SearchOption.TopDirectoryOnly)
                .Where(f => f.Extension.Equals(".txt", StringComparison.OrdinalIgnoreCase))
                .Select(f => new LogFileViewModel(f, LogScanCache.Get(f, channelKey)) { IsChecked = previouslyChecked.Contains(f.Name) })
                .OrderByDescending(f => f.Date).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var file in infos)
            {
                file.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(LogFileViewModel.IsChecked) && !_updatingAll) UpdateScanText();
                };
                Files.Add(file);
            }
            ApplySort();
            UpdateScanText();
            StatusText = Files.Count == 0 ? "No log files found." : $"{Files.Count} log file(s).";
            var settings = LogManagerSettings.Load();
            if (validate && settings.ValidateOrphanedDailies)
                _ = MaintainAsync(dir, settings);
            _ = ScanAsync(Files.Where(f => f.IsDaily && f.CleanupText.Length == 0).ToList());

        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = "Could not read the logs folder: " + ex.Message;
        }
    }

    /// <summary>Select Daily Logs: checks every log that is not a merged log (weekly, monthly or merged), except any the game has open.</summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private void SelectDailyLogs() => SelectDailies(setStatus: true);

    private void SelectDailies(bool setStatus)
    {
        int open = 0, selected = 0;
        foreach (var f in Files)
        {
            f.IsChecked = !f.IsMerged && !f.IsInUse;
            if (f.IsChecked) selected++;
            if (!f.IsMerged && f.IsInUse) open++;
        }
        if (setStatus)
            StatusText = $"Selected {selected} daily log(s)" + (open > 0 ? $"; {open} open in the game can't be selected." : ".");
    }

    private bool CanRun => !IsBusy;

    private bool CanMergePeriod => !IsBusy && HasMergeScope;

    /// <summary>Merge: the selected files are combined into one file.</summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task MergeAsync() => RunMergeAsync(MergeType.Selected);

    /// <summary>
    /// Merge Weekly / Merge Monthly (the merge type in Options): the selected logs, or all the daily logs if none are
    /// selected, are combined into one file per week / month.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanMergePeriod))]
    private Task MergePeriodAsync()
    {
        var type = LogManagerSettings.Load().MergeType;
        if (type == MergeType.Selected)
        {
            StatusText = "Choose Weekly or Monthly as the merge type under Options > Logs first.";
            return Task.CompletedTask;
        }
        if (!Files.Any(f => f.IsChecked))
            SelectDailies(setStatus: false);
        return RunMergeAsync(type);
    }

    private async Task RunMergeAsync(MergeType type)
    {
        var dir = LogDirectory;
        var settings = LogManagerSettings.Load();

        var checkedFiles = Files.Where(f => f.IsChecked).Select(f => f.Path).ToList();
        if (dir is null || checkedFiles.Count == 0)
        {
            StatusText = type == MergeType.Selected ? "Select the log files to merge first." : "There are no daily logs to merge.";
            return;
        }
        if (type == MergeType.Selected && checkedFiles.Count < 2)
        {
            StatusText = "Select at least two files to merge.";
            return;
        }

        IsBusy = true;
        StatusText = "Merging...";
        var result = await Task.Run(() =>
        {
            var fixes = new LogOperationResult();
            if (settings.FixAtMergeEnabled)
                foreach (var file in checkedFiles)
                {
                    var one = LogOperations.FixTimestampedSystemMessages(dir, file, settings.KeepCopies, settings.CopiesFolder);
                    fixes.Messages.AddRange(one.Messages.Where(m => m.Contains(": fixed ")));
                    fixes.Errors.AddRange(one.Errors);
                }
            var merged = LogOperations.Merge(dir, checkedFiles, type, settings.KeepCopies, settings.CopiesFolder);
            merged.Messages.InsertRange(0, fixes.Messages);
            merged.Errors.InsertRange(0, fixes.Errors);
            return merged;
        });
        IsBusy = false;

        Refresh(keepChecks: false);
        StatusText = Summarize(result);
    }

    /// <summary>Runs a rewrite on each checked file (off the UI thread) and lists what it did.</summary>
    private async Task RunOnCheckedAsync(string noneChecked, string busyText,
                                         Func<string, string, LogManagerSettings, LogOperationResult> operation)
    {
        var dir = LogDirectory;
        var checkedFiles = Files.Where(f => f.IsChecked).Select(f => f.Path).ToList();
        if (dir is null || checkedFiles.Count == 0)
        {
            StatusText = noneChecked;
            return;
        }

        var settings = LogManagerSettings.Load();
        IsBusy = true;
        StatusText = busyText;
        var result = await Task.Run(() =>
        {
            var sum = new LogOperationResult();
            foreach (var file in checkedFiles)
            {
                var one = operation(dir, file, settings);
                sum.Messages.AddRange(one.Messages);
                sum.Errors.AddRange(one.Errors);
            }
            return sum;
        });
        IsBusy = false;

        Refresh(keepChecks: true, validate: false);
        var rescan = Files.Where(f => f.IsChecked && f.CleanupText.Length == 0).ToList();
        StatusText = Summarize(result);
        await ScanAsync(rescan, keepStatus: true);
    }

    /// <summary>Adds [Combat] / [System] / [Reward] / [Auction] to the lines of the selected files that have no channel but are known messages.</summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task InsertChannelsAsync() =>
        RunOnCheckedAsync("Select the log files to add channels to first.", "Adding channels...",
            (dir, file, s) => LogOperations.InsertChannels(dir, file, s.KeepCopies, s.CopiesFolder));

    /// <summary>A timestamp used as a channel, e.g. [05:53], becomes [System] in the selected files.</summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task FixSystemAsync() =>
        RunOnCheckedAsync("Select the log files to fix first.", "Fixing...",
            (dir, file, s) => LogOperations.FixTimestampedSystemMessages(dir, file, s.KeepCopies, s.CopiesFolder));

    /// <summary>Asks the person to confirm (Yes / No); set by the view. Without it a confirmation counts as "No".</summary>
    public Func<string, Task<bool>>? Confirm { get; set; }

    /// <summary>
    /// Clean Up Logs: removes the entries of the channels left unchecked in Options > Logs from the selected files.
    /// Removing a lot of a log (more than 20% of its lines or 5000 lines, whichever is fewer) needs a confirmation first.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task CleanupAsync()
    {
        var checkedFiles = Files.Where(f => f.IsChecked).ToList();
        if (checkedFiles.Count == 0)
        {
            StatusText = "Select the log files to clean up first.";
            return;
        }

        var settings = LogManagerSettings.Load();
        IsBusy = true;
        StatusText = "Checking...";
        List<(string Name, int Removed, int Total)> previews;
        try
        {
            previews = await Task.Run(() => checkedFiles.Select(f =>
            {
                var p = LogOperations.PreviewCleanup(f.Path, settings.IncludedChannels);
                return (f.Name, p.Removed, p.Total);
            }).ToList());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            IsBusy = false;
            StatusText = "Could not read a file: " + ex.Message;
            return;
        }
        IsBusy = false;

        if (previews.Sum(p => p.Removed) == 0)
        {
            StatusText = checkedFiles.Count == 1 ? $"{checkedFiles[0].Name}: nothing to remove." : "Nothing to remove from the selected files.";
            return;
        }

        var big = previews.Where(p => p.Removed > Math.Min(p.Total * 0.2, 5000)).ToList();
        if (big.Count > 0)
        {
            var lines = big.Take(8).Select(p => $"  {p.Name}: {p.Removed:N0} of {p.Total:N0} lines ({(p.Total == 0 ? 0 : 100.0 * p.Removed / p.Total):0}%)");
            var message = "Cleanup would remove a lot from:\n\n" + string.Join("\n", lines)
                        + (big.Count > 8 ? $"\n  ... and {big.Count - 8:N0} more" : "") + "\n\n"
                        + (settings.KeepCopies ? "A copy is kept first.\n\n" : "No copy is kept (see Options > Logs).\n\n")
                        + "Continue?";
            if (Confirm is null || !await Confirm(message))
            {
                StatusText = "Cleanup cancelled.";
                return;
            }
        }

        await RunOnCheckedAsync("Select the log files to clean up first.", "Cleaning up...",
            (dir, file, s) => LogOperations.Cleanup(dir, new[] { file }, s.IncludedChannels, s.KeepCopies, s.CopiesFolder));
    }

    private readonly System.Threading.SemaphoreSlim _scanGate = new(1, 1);

    /// <summary>Scan All / Scan Selected: reads every log, or only the checked ones (not those open in the game) and updates the counts, which are saved in the cache.</summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ScanFilesAsync()
    {
        var files = Files.Where(f => f.IsChecked).ToList();
        if (files.Count == 0)
            files = Files.ToList();
        StatusText = "Scanning...";
        int done = await ScanAsync(files, keepStatus: true);
        StatusText = $"Scanned {done} log file(s).";
    }

    /// <summary>Counts what each operation would change in the files and shows and saves the result. Returns how many were scanned.</summary>
    private async Task<int> ScanAsync(IReadOnlyList<LogFileViewModel> files, bool keepStatus = false)
    {
        files = files.Where(f => !f.IsInUse).ToList();
        if (files.Count == 0)
            return 0;
        var keep = LogManagerSettings.Load().IncludedChannels;
        var key = LogScanCache.ChannelKey(keep);

        await _scanGate.WaitAsync();
        try
        {
            var results = await Task.Run(() =>
            {
                var list = new List<(LogFileViewModel Vm, FileInfo Info, LogScanEntry Entry)>();
                foreach (var f in files)
                {
                    try
                    {
                        var info = new FileInfo(f.Path);
                        var (cleanup, insert, fix) = LogOperations.Scan(f.Path, keep);
                        list.Add((f, info, new LogScanEntry
                        {
                            Length = info.Length, ModifiedUtcTicks = info.LastWriteTimeUtc.Ticks, ChannelKey = key,
                            Cleanup = cleanup, Insert = insert, Fix = fix, ScannedUtc = DateTime.UtcNow,
                        }));
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // skipped: the game may have just opened it
                    }
                }
                LogScanCache.Set(list.Select(r => (r.Info, r.Entry)));
                return list;
            });
            foreach (var r in results)
                r.Vm.ShowScan(r.Entry);
            if (_sortColumn is "Cleanup" or "Insert" or "Fix")
                ApplySort();                       // the counts just changed
            return results.Count;
        }
        finally
        {
            _scanGate.Release();
        }
    }

    private static string Summarize(LogOperationResult r)
    {
        var parts = new List<string>(r.Messages);
        if (r.Errors.Count > 0)
            parts.Add("Errors: " + string.Join("; ", r.Errors));
        return string.Join("   |   ", parts);
    }
}
