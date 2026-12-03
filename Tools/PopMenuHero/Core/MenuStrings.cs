using System;
using System.IO;
using System.Linq;
using CityHelper.Services;

namespace CityHelper.Tools.PopMenuHero.Core;

/// <summary>
/// The slash command strings that open a popmenu: a macro (with or without an icon) and a key bind. They all end in
/// <c>"popmenu &lt;menuname&gt;"</c>, where the menu name is the name of the menu's .mnu file. Each value is in double
/// quotes; a value with a double quote in it is wrapped in <c>&lt;&amp; &amp;&gt;</c> instead (see <see cref="CommandQuote"/>).
/// </summary>
public static class MenuStrings
{
    // What shows where a value has not been entered yet
    public const string MenuNamePlaceholder = "<menuname>";
    public const string DisplayNamePlaceholder = "<displayname>";
    public const string KeyPlaceholder = "<key>";
    public const string IconPlaceholder = "<icon>";

    /// <summary>
    /// <c>/macro "Name" "popmenu menu"</c>, or with an icon <c>/macro_image "icon" "Name" "popmenu menu"</c>.
    /// </summary>
    public static string Macro(string menuName, string displayName, string icon)
    {
        var name = Or(displayName, DisplayNamePlaceholder);
        var command = PopMenuCommand(menuName);
        return string.IsNullOrWhiteSpace(icon)
            ? $"/macro {CommandQuote.Wrap(name)} {CommandQuote.Wrap(command)}"
            : $"/macro_image {CommandQuote.Wrap(Clean(icon))} {CommandQuote.Wrap(name)} {CommandQuote.Wrap(command)}";
    }

    /// <summary><c>/bind "key" "popmenu menu"</c>.</summary>
    public static string Bind(string menuName, string key) =>
        $"/bind {CommandQuote.Wrap(Or(key, KeyPlaceholder))} {CommandQuote.Wrap(PopMenuCommand(menuName))}";

    private static string PopMenuCommand(string menuName) => "popmenu " + Or(menuName, MenuNamePlaceholder);

    /// <summary>The value, trimmed (or the placeholder if it is empty).</summary>
    private static string Or(string value, string placeholder) => Clean(value) is { Length: > 0 } clean ? clean : placeholder;

    private static string Clean(string value) => (value ?? "").Trim();

    /// <summary>
    /// The menu name for <c>popmenu</c>: the name of the file the menu is saved in (without .mnu); for a menu that has not
    /// been saved yet, the name its file would get, which is the name of its first menu. Empty if there is neither.
    /// </summary>
    public static string NameFor(string? currentFile, string? firstMenuName)
    {
        if (!string.IsNullOrWhiteSpace(currentFile))
            return Path.GetFileNameWithoutExtension(currentFile);
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat((firstMenuName ?? "").Where(c => Array.IndexOf(invalid, c) < 0)).Trim();
    }
}
