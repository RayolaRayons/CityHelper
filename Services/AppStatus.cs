using System;

namespace CityHelper.Services;

/// <summary>
/// A message for the main window's status bar that belongs to no tool: what is being downloaded right now and how far
/// along it is. It shows in place of the selected tool's status text until it is cleared.
/// </summary>
public static class AppStatus
{
    private static string _text = "";

    public static string Text => _text;

    /// <summary>Raised (on any thread) when the text changes.</summary>
    public static event Action? Changed;

    public static void Report(string text)
    {
        _text = text;
        Changed?.Invoke();
    }

    /// <summary>"Powers: reading power sets (12 of 458)" - the job, what it is on, and the count when there is one.</summary>
    public static void Report(string job, string item, int done, int total) =>
        Report(total > 0 ? $"{job}: {item} ({done:N0} of {total:N0})" : $"{job}: {item}");

    public static void Clear() => Report("");
}
