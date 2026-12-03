using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CityHelper.Services;
using CityHelper.Tools.LogManager;
using CityHelper.Tools.Logs.PrivateLogs;
using CityHelper.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CityHelper.Tools.Logs.ViewModels;

/// <summary>One private log file: the person (account) you talked to.</summary>
public sealed record PrivateAccount(string Name, string Path)
{
    public override string ToString() => Name;
}

/// <summary>One message as the list shows it: the part before the text (date, time, who) and the text.</summary>
public sealed class PrivateLineRow
{
    public PrivateLineRow(PrivateEntry entry, string prefix)
    {
        Entry = entry;
        Prefix = prefix;
    }

    public PrivateEntry Entry { get; }
    public string Prefix { get; }
    public string Message => Entry.Message;
    public bool IsSent => Entry.Sent;
}

/// <summary>
/// The Private tab: the chat with one person (a file in the account's logs\private), with the date, time and name
/// toggles, a search, and a way to find the account of a character by name.
/// </summary>
public sealed partial class PrivateLogsViewModel : ViewModelBase
{
    private readonly AppState _state;
    private readonly Func<string?>? _directoryOverride;
    private readonly PrivateCharacterCache _cache;
    private PrivateLogsSettings _settings;
    private List<PrivateEntry> _entries = new();
    private int _loadVersion;
    private CancellationTokenSource? _loadCts;
    private readonly long _largeFileBytes;
    private bool _loading;

    /// <summary>A log bigger than this (100 MB) takes a while to read: it is shown as loading, not as the chat before it.</summary>
    public const long DefaultLargeFileBytes = 100L * 1024 * 1024;

    public PrivateLogsViewModel(AppState state, PrivateCharacterCache? cache = null, Func<string?>? directory = null,
                                long largeFileBytes = DefaultLargeFileBytes)
    {
        _state = state;
        _largeFileBytes = largeFileBytes;
        _cache = cache ?? PrivateCharacterCache.Default;
        _directoryOverride = directory;
        _settings = PrivateLogsSettings.Load();
        _loading = true;
        _showDates = _settings.ShowDates;
        _showTimes = _settings.ShowTimes;
        _showNames = _settings.ShowNames;
        _showSent = _settings.ShowSent;
        _showReceived = _settings.ShowReceived;
        _loading = false;

        _state.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppState.SelectedInstallation) or nameof(AppState.SelectedAccount))
                Reload();
        };
        Reload();
    }

    /// <summary>The selected account's logs\private folder, or null if no installation and account are selected.</summary>
    public string? Directory =>
        _directoryOverride != null ? _directoryOverride()
        : _state.SelectedInstallation is { } inst && _state.SelectedAccount is { } account
            ? System.IO.Path.Combine(inst.Path, "accounts", account.Name, "logs", "private")
            : null;

    public ObservableCollection<PrivateAccount> Accounts { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveAfkCommand))]
    private PrivateAccount? _selectedAccount;

    // What each message shows
    [ObservableProperty] private bool _showDates;
    [ObservableProperty] private bool _showTimes;
    [ObservableProperty] private bool _showNames;
    [ObservableProperty] private bool _showSent;
    [ObservableProperty] private bool _showReceived;

    /// <summary>Only the messages that contain this text (any case) are listed, and the text is marked.</summary>
    [ObservableProperty] private string _searchText = "";

    public IReadOnlyList<PrivateLineRow> Lines { get; private set; } = Array.Empty<PrivateLineRow>();

    /// <summary>True while a very large log (over 100 MB) is being read; the view shows a loading indicator.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveAfkCommand))]
    private bool _isLoadingLarge;

    /// <summary>"Loading Nosrac (143.2 MB)..." while IsLoadingLarge.</summary>
    [ObservableProperty] private string _loadingText = "";

    [ObservableProperty] private string _folderText = "";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _countText = "";

    /// <summary>The characters seen in the open chat.</summary>
    [ObservableProperty] private string _accountCharactersText = "";

    // --- Finding an account by character name ---

    [ObservableProperty] private string _characterQuery = "";

    public IReadOnlyList<CharacterMatch> CharacterResults { get; private set; } = Array.Empty<CharacterMatch>();

    [ObservableProperty] private CharacterMatch? _selectedCharacterResult;

    /// <summary>What is in the cache: how many accounts were read and how many characters they hold.</summary>
    [ObservableProperty] private string _knownText = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    private bool _isScanning;

    /// <summary>The load of the open chat (so a caller can wait for it).</summary>
    public Task Loading { get; private set; } = Task.CompletedTask;

    /// <summary>The scan of the logs changed since the last scan, started when the folder is loaded (so a caller can wait for it).</summary>
    public Task Scanning { get; private set; } = Task.CompletedTask;

    // ------------------------------------------------------------ the list of accounts

    /// <summary>F5 / Refresh: reads the folder and the open chat again.</summary>
    [RelayCommand]
    private void Refresh() => Reload();

    private void Reload()
    {
        var dir = Directory;
        var keep = SelectedAccount?.Name;
        ScanCommand.NotifyCanExecuteChanged();
        Accounts.Clear();
        SelectedAccount = null;

        if (dir is null)
        {
            FolderText = "";
            StatusText = "Select an installation and account.";
            ShowEntries(new List<PrivateEntry>());
            return;
        }
        FolderText = dir;
        if (!System.IO.Directory.Exists(dir))
        {
            StatusText = "This account has no private logs.";
            ShowEntries(new List<PrivateEntry>());
            UpdateKnown();
            return;
        }

        try
        {
            foreach (var file in new DirectoryInfo(dir).EnumerateFiles("*.txt", SearchOption.TopDirectoryOnly)
                                     .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
                Accounts.Add(new PrivateAccount(System.IO.Path.GetFileNameWithoutExtension(file.Name), file.FullName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = "Could not read the private logs folder: " + ex.Message;
            return;
        }

        StatusText = Accounts.Count == 0 ? "No private logs found." : $"{Accounts.Count:N0} account(s).";
        UpdateKnown();
        UpdateCharacterResults();
        SelectedAccount = Accounts.FirstOrDefault(a => a.Name.Equals(keep, StringComparison.OrdinalIgnoreCase)) ?? Accounts.FirstOrDefault();
        if (SelectedAccount is null)
            ShowEntries(new List<PrivateEntry>());

        Scanning = ScanChangedAsync(dir);
    }

    // ------------------------------------------------------------ the open chat

    partial void OnSelectedAccountChanged(PrivateAccount? value) => Loading = LoadAsync(value);

    private async Task LoadAsync(PrivateAccount? account)
    {
        int version = ++_loadVersion;
        _loadCts?.Cancel();                              // a read of the chat before this one is no longer wanted
        var cts = _loadCts = new CancellationTokenSource();
        if (account is null)
        {
            IsLoadingLarge = false;
            return;
        }

        long length = 0;
        try { length = new FileInfo(account.Path).Length; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        bool large = length > _largeFileBytes;
        IsLoadingLarge = large;
        if (large)
        {
            // Say it is loading instead of leaving the chat before it on screen (the read takes a while)
            LoadingText = $"Loading {account.Name} ({FormatSize(length)})...";
            StatusText = LoadingText;
            _entries = new List<PrivateEntry>();
            ApplyRows(new List<PrivateLineRow>());
            AccountCharactersText = "";
        }

        try
        {
            // Reading, naming the characters and building the rows all happen off the UI thread, so the window stays alive
            var view = Options();
            var loaded = await Task.Run(() =>
            {
                var info = new FileInfo(account.Path);
                var read = PrivateLogParser.Read(account.Path, cts.Token);
                var names = read.Select(e => e.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                // A log changed since the last scan: its names are known now, so keep them
                var refreshed = false;
                if (_cache.NamesOf(info) is null)
                {
                    _cache.Update(info, names);
                    refreshed = true;
                }
                return (Entries: read, Rows: BuildRows(read, view), Names: names, Refreshed: refreshed);
            }, cts.Token);
            if (version != _loadVersion)
                return;

            _entries = loaded.Entries;
            ApplyRows(loaded.Rows);
            if (Options() != view)
                Rebuild();                                // a toggle or the search was changed while it loaded
            AccountCharactersText = loaded.Names.Count == 0 ? "" :
                "Characters: " + string.Join(", ", loaded.Names.Take(12)) + (loaded.Names.Count > 12 ? ", ..." : "");
            if (loaded.Refreshed)
            {
                UpdateKnown();
                UpdateCharacterResults();
            }
            if (large)
                StatusText = $"{account.Name}: {FormatSize(length)}, {loaded.Entries.Count:N0} messages.";
        }
        catch (OperationCanceledException)
        {
            // a newer load took over
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (version == _loadVersion)
            {
                ShowEntries(new List<PrivateEntry>());
                StatusText = "Could not read " + account.Name + ": " + ex.Message;
            }
        }
        finally
        {
            if (version == _loadVersion)
                IsLoadingLarge = false;
        }
    }

    private static string FormatSize(long bytes) =>
        bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):0.0} GB" :
        bytes >= 1L << 20 ? $"{bytes / (double)(1L << 20):0.0} MB" :
        bytes >= 1L << 10 ? $"{bytes / (double)(1L << 10):0.#} KB" : $"{bytes} B";

    private void ShowEntries(List<PrivateEntry> entries)
    {
        _entries = entries;
        if (entries.Count == 0)
            AccountCharactersText = "";
        Rebuild();
    }

    /// <summary>What the list shows, as a snapshot (so the rows can be built off the UI thread).</summary>
    private readonly record struct ViewOptions(bool Dates, bool Times, bool Names, bool Sent, bool Received, string Search);

    private ViewOptions Options() => new(ShowDates, ShowTimes, ShowNames, ShowSent, ShowReceived, SearchText.Trim());

    /// <summary>Builds the list from the messages: the direction toggles and the search pick them, the others shape each line.</summary>
    private void Rebuild() => ApplyRows(BuildRows(_entries, Options()));

    private static List<PrivateLineRow> BuildRows(List<PrivateEntry> entries, ViewOptions o)
    {
        var rows = new List<PrivateLineRow>();
        foreach (var e in entries)
        {
            if (e.Sent ? !o.Sent : !o.Received)
                continue;
            if (o.Search.Length > 0 && !e.Message.Contains(o.Search, StringComparison.OrdinalIgnoreCase) && !e.Name.Contains(o.Search, StringComparison.OrdinalIgnoreCase))
                continue;
            rows.Add(new PrivateLineRow(e, Prefix(e, o)));
        }
        return rows;
    }

    private void ApplyRows(List<PrivateLineRow> rows)
    {
        Lines = rows;
        OnPropertyChanged(nameof(Lines));
        CountText = _entries.Count == 0 ? "" :
            rows.Count == _entries.Count ? $"{_entries.Count:N0} messages" : $"{rows.Count:N0} of {_entries.Count:N0} messages";
    }

    /// <summary>The part before the text. A sent tell is marked with an arrow (and the name it went to).</summary>
    private static string Prefix(PrivateEntry e, ViewOptions o)
    {
        var parts = new List<string>();
        if (o.Dates)
            parts.Add(e.Time.ToString("yyyy-MM-dd"));
        if (o.Times)
            parts.Add(e.Time.ToString("HH:mm:ss"));
        var who = o.Names ? (e.Sent ? "\u2192 " : "") + e.Name + ":" : (e.Sent ? "\u2192" : "\u2190");
        parts.Add(who);
        return string.Join(" ", parts);
    }

    partial void OnShowDatesChanged(bool value) => ToggleChanged();
    partial void OnShowTimesChanged(bool value) => ToggleChanged();
    partial void OnShowNamesChanged(bool value) => ToggleChanged();
    partial void OnShowSentChanged(bool value) => ToggleChanged();
    partial void OnShowReceivedChanged(bool value) => ToggleChanged();
    partial void OnSearchTextChanged(string value) => Rebuild();

    private void ToggleChanged()
    {
        if (_loading)
            return;
        _settings.ShowDates = ShowDates;
        _settings.ShowTimes = ShowTimes;
        _settings.ShowNames = ShowNames;
        _settings.ShowSent = ShowSent;
        _settings.ShowReceived = ShowReceived;
        try { _settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }       // used this time, just not kept
        Rebuild();
    }

    // ------------------------------------------------------------ characters

    partial void OnCharacterQueryChanged(string value) => UpdateCharacterResults();

    private void UpdateCharacterResults()
    {
        var dir = Directory;
        CharacterResults = dir is null ? Array.Empty<CharacterMatch>() : _cache.Find(dir, CharacterQuery);
        OnPropertyChanged(nameof(CharacterResults));
    }

    /// <summary>Picking a character opens the account it was seen in.</summary>
    partial void OnSelectedCharacterResultChanged(CharacterMatch? value)
    {
        if (value is not null)
            OpenCharacter(value);
    }

    /// <summary>
    /// Loads the private log of the character's account at once, fresh from disk, with no search left over from the chat
    /// before (it would hide the lines). If that account is already open it is read again.
    /// </summary>
    private void OpenCharacter(CharacterMatch match)
    {
        var account = Accounts.FirstOrDefault(a => a.Name.Equals(match.Account, StringComparison.OrdinalIgnoreCase));
        if (account is null)
        {
            StatusText = $"{match.Account} is not in this folder any more (scan the characters again).";
            return;
        }
        SearchText = "";
        StatusText = $"{match.Character}: {match.Account}";
        if (SelectedAccount == account)
            Loading = LoadAsync(account);           // already the open chat: no selection change, so load it again here
        else
            SelectedAccount = account;              // the change loads it
    }

    private void UpdateKnown()
    {
        var dir = Directory;
        if (dir is null)
        {
            KnownText = "";
            return;
        }
        var (files, characters) = _cache.Summary(dir);
        KnownText = files == 0
            ? "No characters are known yet. Scan Characters reads every private log and keeps the names."
            : $"{characters:N0} characters known from {files:N0} account(s).";
    }

    private bool CanScan => !IsScanning && Directory is not null;

    /// <summary>
    /// Scan Characters: reads every private log that is not in the cache as it is now and keeps the character names of
    /// each. Logs that have not changed are skipped. The status bar says how far it is.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanScan))]
    public async Task ScanAsync()
    {
        var dir = Directory;
        if (dir is null)
            return;
        var result = await RunScanAsync(dir, since: null);
        if (result is not null)
            StatusText = $"Scanned {result.Files:N0} private log(s): {result.Read:N0} read, {result.Files - result.Read:N0} unchanged"
                       + (result.Failed > 0 ? $", {result.Failed:N0} could not be read (scan again to retry)." : ".");
    }

    /// <summary>
    /// When the folder is loaded: scans the logs modified after the last scan (the time recorded in the ini for this folder),
    /// so the characters stay current without scanning everything. A folder that was never scanned has no such time, and
    /// is left for Scan Characters.
    /// </summary>
    private async Task ScanChangedAsync(string dir)
    {
        var since = _settings.LastScanUtc(dir);
        if (since is null || IsScanning || !System.IO.Directory.Exists(dir))
            return;
        var result = await RunScanAsync(dir, since);
        if (result is { Read: > 0 })
            StatusText = $"Updated the characters of {result.Read:N0} log(s) changed since the last scan.";
    }

    /// <summary>Runs a scan (all, or only the logs modified after <paramref name="since"/>) and records when it started.</summary>
    private async Task<PrivateScanResult?> RunScanAsync(string dir, DateTime? since)
    {
        IsScanning = true;
        var started = DateTime.UtcNow;
        var job = since is null ? "scanning for characters" : "updating characters";
        if (since is null)
        {
            StatusText = "Scanning private logs...";
            AppStatus.Report("Private Logs", job, 0, 0);
        }

        PrivateScanResult? result = null;
        try
        {
            var progress = new Progress<(int Done, int Total)>(p =>
            {
                if (p.Total == 0)
                    return;                       // nothing changed: nothing to show
                if (since is null)
                    StatusText = $"Scanning private logs ({p.Done:N0} of {p.Total:N0})...";
                AppStatus.Report("Private Logs", job, p.Done, p.Total);
            });
            result = await Task.Run(() => PrivateCharacterScanner.Scan(dir, _cache, progress, since));

            // The time is when the scan started, so a log written while it ran is read by the next one. A log that could
            // not be read keeps the old time, so it is tried again.
            if (result.Failed == 0)
            {
                _settings.SetLastScan(dir, started);
                try { _settings.Save(); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
        finally
        {
            AppStatus.Clear();
            IsScanning = false;
        }
        UpdateKnown();
        UpdateCharacterResults();
        return result;
    }

    // ------------------------------------------------------------ removing AFK messages

    /// <summary>True while the AFK messages are being removed (the button waits).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveAfkCommand))]
    private bool _isBusy;

    /// <summary>Asks the person to confirm (Yes / No); set by the view. Without it a confirmation counts as "No".</summary>
    public Func<string, Task<bool>>? Confirm { get; set; }

    private bool CanRemoveAfk => !IsBusy && !IsLoadingLarge && SelectedAccount is not null;

    /// <summary>
    /// Remove AFK Messages: takes every message that contains the AFK auto-reply text out of the open private log (the ones
    /// you sent and the ones you got). It asks first, says how many there are, keeps a copy of the log if the Log Manager
    /// option for copies is on, and then shows the log again.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRemoveAfk))]
    public async Task RemoveAfkAsync()
    {
        var account = SelectedAccount;
        var dir = Directory;
        if (account is null || dir is null)
            return;

        IsBusy = true;
        try
        {
            StatusText = $"Looking for AFK messages in {account.Name}...";
            var count = await Task.Run(() => PrivateLogCleaner.Count(account.Path));
            if (count.Messages == 0)
            {
                StatusText = $"{account.Name}: there are no AFK messages.";
                return;
            }

            var settings = LogManagerSettings.Load();
            var question = $"Remove {count.Messages:N0} AFK message(s) from {account.Name}?\n\n"
                         + $"These are the messages that contain {PrivateLogCleaner.AfkMarker}, sent or received.\n\n"
                         + (settings.KeepCopies ? $"A copy of the log ({FormatSize(new FileInfo(account.Path).Length)}) is kept first.\n\n" : "No copy is kept (see Options > Logs).\n\n")
                         + "Continue?";
            if (Confirm is null || !await Confirm(question))
            {
                StatusText = "Removing AFK messages was cancelled.";
                return;
            }

            // Copies go beside the other log copies: the Archive folder of the logs folder (or the one set in the options)
            var logsFolder = System.IO.Path.GetDirectoryName(dir) ?? dir;
            var copies = LogOperations.CopiesDirectory(logsFolder, settings.CopiesFolder);
            StatusText = $"Removing AFK messages from {account.Name}...";
            AppStatus.Report("Private Logs", $"removing AFK messages from {account.Name}", 0, 0);
            var result = await Task.Run(() => PrivateLogCleaner.Remove(account.Path, settings.KeepCopies, copies));
            if (result.Problem is not null)
            {
                StatusText = $"{account.Name}: {result.Problem}";
                return;
            }

            await (Loading = LoadAsync(account));         // the log as it is now
            StatusText = $"Removed {result.Messages:N0} AFK message(s) from {account.Name}"
                       + (result.CopyPath is not null ? $"; a copy was kept ({System.IO.Path.GetFileName(result.CopyPath)})." : ".");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = $"Could not remove the AFK messages from {account.Name}: {ex.Message}";
        }
        finally
        {
            AppStatus.Clear();
            IsBusy = false;
        }
    }
}
