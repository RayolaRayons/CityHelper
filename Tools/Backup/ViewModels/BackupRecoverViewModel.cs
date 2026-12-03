using System;
using System.Collections.Generic;
using System.Linq;
using CityHelper.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CityHelper.Tools.Backup.ViewModels;

/// <summary>One item of a backup that can be recovered.</summary>
public sealed partial class RecoverItem : ObservableObject
{
    private readonly Action _changed;

    public RecoverItem(BackupItemInfo info, Action changed)
    {
        Key = info.Key;
        Name = info.Name;
        DetailText = $"{info.Files:N0} file(s), {FormatSize(info.Bytes)}";
        _changed = changed;
    }

    public string Key { get; }
    public string Name { get; }
    public string DetailText { get; }

    [ObservableProperty]
    private bool _isChecked;                // nothing is selected to begin with

    partial void OnIsCheckedChanged(bool value) => _changed();

    private static string FormatSize(long bytes) =>
        bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):0.00} GB" :
        bytes >= 1L << 20 ? $"{bytes / (double)(1L << 20):0.0} MB" :
        bytes >= 1L << 10 ? $"{bytes / (double)(1L << 10):0.#} KB" : $"{bytes} B";
}

/// <summary>The window listing everything in a backup, to choose what to recover.</summary>
public sealed partial class BackupRecoverViewModel : ViewModelBase
{
    public BackupRecoverViewModel(BackupInfo info)
    {
        Heading = $"{info.Created:yyyy-MM-dd HH:mm:ss}   -   {info.Installation}, account {info.Account}";
        Items = info.Items.Select(i => new RecoverItem(i, () => OnPropertyChanged(nameof(AnyChecked)))).ToList();
    }

    public string Heading { get; }
    public IReadOnlyList<RecoverItem> Items { get; }

    public bool AnyChecked => Items.Any(i => i.IsChecked);

    public List<string> SelectedKeys() => Items.Where(i => i.IsChecked).Select(i => i.Key).ToList();

    public void SetAll(bool value)
    {
        foreach (var item in Items)
            item.IsChecked = value;
    }
}
