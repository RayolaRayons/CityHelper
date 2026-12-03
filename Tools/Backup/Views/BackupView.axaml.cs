using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using CityHelper.Tools.Backup.ViewModels;
using CityHelper.Views;

namespace CityHelper.Tools.Backup.Views;

public partial class BackupView : UserControl
{
    public BackupView()
    {
        InitializeComponent();
    }

    private BackupViewModel? Vm => DataContext as BackupViewModel;
    private Window? Owner => TopLevel.GetTopLevel(this) as Window;

    private async void OnCreate(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm || Owner is not { } owner)
            return;
        if (vm.CheckCanCreate() is { } problem)
        {
            vm.StatusText = problem;
            return;
        }

        var result = await ProgressWindow.RunAsync(owner, "Create Backup",
            (progress, cancel) => Task.Run(() => vm.CreateBackup(progress, cancel)));
        await new MessageBox("Backup", vm.DescribeCreated(result)).ShowDialog(owner);
    }

    private async void OnRecover(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm || Owner is not { } owner || vm.SelectedBackup is not { } row)
            return;

        // Everything in the backup is listed; nothing is ticked until the person chooses
        var keys = await new BackupRecoverWindow(row.Info).ShowDialog<System.Collections.Generic.List<string>?>(owner);
        if (keys is null || keys.Count == 0)
            return;

        var (target, exact) = vm.TargetFor(row.Info);
        if (target is null)
        {
            vm.StatusText = "Select an installation to recover into first.";
            return;
        }

        var names = string.Join(", ", row.Info.Items.Where(i => keys.Contains(i.Key)).Select(i => i.Name));
        var question = $"Recover {keys.Count} item(s) ({names}) from the backup of {row.DateText} into \"{target.Name}\" ({target.Path})?\n\n"
                     + (exact ? "" : $"The backup was made for \"{row.Installation}\", which is not in your list, so the selected installation is used.\n\n")
                     + "Files that are in the backup replace the files that are there now.";
        if (!await new ConfirmBox("Recover Backup", question).ShowDialog<bool>(owner))
            return;

        var result = await ProgressWindow.RunAsync(owner, "Recover Backup",
            (progress, cancel) => Task.Run(() => vm.Restore(row.Info, target, keys, progress, cancel)));

        var message = result.Cancelled ? $"Stopped after {result.Files:N0} file(s)."
                                       : $"Recovered {result.Files:N0} file(s) into {target.Name}.";
        if (result.Errors.Count > 0)
            message += $"\n\n{result.Errors.Count} problem(s):\n" + string.Join("\n", result.Errors.Take(5)) + (result.Errors.Count > 5 ? "\n..." : "");
        vm.StatusText = message.Split('\n')[0];
        await new MessageBox("Recover Backup", message).ShowDialog(owner);
    }

    private async void OnDelete(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm || Owner is not { } owner || vm.SelectedBackup is not { } row)
            return;
        if (await new ConfirmBox("Delete Backup", $"Delete the backup of {row.DateText}?\n\n{Path.GetFileName(row.Info.Path)}").ShowDialog<bool>(owner))
            vm.DeleteSelected(out _);
    }

    private void OnOpenFolder(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm)
            return;
        var folder = vm.Location;
        if (!Directory.Exists(folder))
        {
            vm.StatusText = "The backup folder does not exist yet; it is created with the first backup.";
            return;
        }
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }
}
