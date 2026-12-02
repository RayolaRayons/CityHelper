using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using CityHelper.Views;

namespace CityHelper.Services.MacroImages;

/// <summary>The dialogs around the macro image cache: the update with progress, the first-run download, the result.</summary>
public static class MacroImageUi
{
    /// <summary>Updates the cache with a progress box; reports the outcome. Returns true if a list is cached afterwards.</summary>
    public static async Task<bool> SyncAsync(Window owner)
    {
        var result = await ProgressWindow.RunAsync(owner, "Macro Images", (progress, cancel) =>
            MacroImageScraper.SyncAsync(new Progress<MacroImageProgress>(p => progress.Report((p.Message, p.Done, p.Total))), cancel));

        string message =
            result.Error != null ? "The macro images could not be updated:\n" + result.Error :
            result.Cancelled ? "Stopped. " + MacroImageCache.Describe() + "\nUpdate again from Options > Update to finish downloading."
            : $"Macro Images updated: {result.Entries:N0} images listed, {result.Downloaded:N0} downloaded"
              + (result.Failed > 0 ? $", {result.Failed:N0} could not be downloaded (update again to retry)." : ".");
        await new MessageBox("Macro Images", message).ShowDialog(owner);
        return MacroImageCache.IsConfigured;
    }

    /// <summary>
    /// Downloads the list without a dialog when there is none: the status bar says what is being downloaded and how many
    /// of how many. Only a failure is reported in a box.
    /// </summary>
    private static async Task DownloadWithStatusAsync(Window owner)
    {
        AppStatus.Report("Macro Images", "starting...", 0, 0);
        try
        {
            var result = await MacroImageScraper.SyncAsync(
                new Progress<MacroImageProgress>(p => AppStatus.Report("Macro Images", p.Message, p.Done, p.Total)), CancellationToken.None);
            if (result.Error != null)
                await new MessageBox("Macro Images", "The macro images could not be updated:\n" + result.Error).ShowDialog(owner);
        }
        finally
        {
            AppStatus.Clear();
        }
    }

    /// <summary>True if the list is available; if not, downloads it now (progress in the status bar).</summary>
    public static async Task<bool> EnsureAsync(Window owner)
    {
        await Task.Run(MacroImageCache.SeedIfMissing);       // the copy built into the program, if there is no cache yet
        if (MacroImageCache.IsConfigured)
            return true;
        await DownloadWithStatusAsync(owner);
        return MacroImageCache.IsConfigured;
    }

    /// <summary>
    /// At start: if nothing is cached (and the person didn't turn the download down in an earlier version), download the
    /// list, saying so in the status bar.
    /// </summary>
    public static async Task DownloadIfMissingAsync(Window owner)
    {
        await Task.Run(MacroImageCache.SeedIfMissing);       // the built-in copy makes the download unnecessary
        if (MacroImageCache.IsConfigured || AppSettings.Load().MacroImagePromptDismissed)
            return;
        await DownloadWithStatusAsync(owner);
    }
}
