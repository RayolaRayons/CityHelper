using System;
using System.Collections.Generic;
using Avalonia.Media;

namespace CityHelper.Ribbon;

/// <summary>Menu icons (24x24 path data), chosen by keywords in the command label. First match wins.</summary>
public static class RibbonIcons
{
    private const string Save = "M15,9H5V5H15M12,19A3,3 0 0,1 9,16A3,3 0 0,1 12,13A3,3 0 0,1 15,16A3,3 0 0,1 12,19M17,3H5C3.89,3 3,3.9 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V7L17,3Z";
    private const string FolderOpen = "M19,20H4C2.89,20 2,19.1 2,18V6C2,4.89 2.89,4 4,4H10L12,6H19A2,2 0 0,1 21,8H21L4,8V18L6.14,10H23.21L20.93,18.5C20.7,19.37 19.92,20 19,20Z";
    private const string Folder = "M10,4H4C2.89,4 2,4.89 2,6V18A2,2 0 0,0 4,20H20A2,2 0 0,0 22,18V8C22,6.89 21.1,6 20,6H12L10,4Z";
    private const string NewFile = "M14,2H6A2,2 0 0,0 4,4V20A2,2 0 0,0 6,22H18A2,2 0 0,0 20,20V8L14,2M13,9V3.5L18.5,9H13Z";
    private const string Refresh = "M17.65,6.35C16.2,4.9 14.21,4 12,4A8,8 0 0,0 4,12A8,8 0 0,0 12,20C15.73,20 18.84,17.45 19.73,14H17.65C16.83,16.33 14.61,18 12,18A6,6 0 0,1 6,12A6,6 0 0,1 12,6C13.66,6 15.14,6.69 16.22,7.78L13,11H20V4L17.65,6.35Z";
    private const string Quit = "M19,3H5C3.89,3 3,3.89 3,5V9H5V5H19V19H5V15H3V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5C21,3.89 20.1,3 19,3M10.08,15.58L11.5,17L16.5,12L11.5,7L10.08,8.41L12.67,11H3V13H12.67L10.08,15.58Z";
    private const string Cog = "M12,15.5A3.5,3.5 0 0,1 8.5,12A3.5,3.5 0 0,1 12,8.5A3.5,3.5 0 0,1 15.5,12A3.5,3.5 0 0,1 12,15.5M19.43,12.97C19.47,12.65 19.5,12.33 19.5,12C19.5,11.67 19.47,11.34 19.43,11L21.54,9.37C21.73,9.22 21.78,8.95 21.66,8.73L19.66,5.27C19.54,5.05 19.27,4.96 19.05,5.05L16.56,6.05C16.04,5.66 15.5,5.32 14.87,5.07L14.5,2.42C14.46,2.18 14.25,2 14,2H10C9.75,2 9.54,2.18 9.5,2.42L9.13,5.07C8.5,5.32 7.96,5.66 7.44,6.05L4.95,5.05C4.72,4.96 4.46,5.05 4.34,5.27L2.34,8.73C2.21,8.95 2.27,9.22 2.46,9.37L4.57,11C4.53,11.34 4.5,11.67 4.5,12C4.5,12.33 4.53,12.65 4.57,12.97L2.46,14.63C2.27,14.78 2.21,15.05 2.34,15.27L4.34,18.73C4.46,18.95 4.72,19.03 4.95,18.95L7.44,17.94C7.96,18.34 8.5,18.68 9.13,18.93L9.5,21.58C9.54,21.82 9.75,22 10,22H14C14.25,22 14.46,21.82 14.5,21.58L14.87,18.93C15.5,18.67 16.04,18.34 16.56,17.94L19.05,18.95C19.27,19.03 19.54,18.95 19.66,18.73L21.66,15.27C21.78,15.05 21.73,14.78 21.54,14.63L19.43,12.97Z";
    private const string Info = "M13,9H11V7H13M13,17H11V11H13M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2Z";
    private const string Add = "M19,13H13V19H11V13H5V11H11V5H13V11H19V13Z";
    private const string Delete = "M19,4H15.5L14.5,3H9.5L8.5,4H5V6H19M6,19A2,2 0 0,0 8,21H16A2,2 0 0,0 18,19V7H6V19Z";
    private const string Copy = "M19,21H8V7H19M19,5H8A2,2 0 0,0 6,7V21A2,2 0 0,0 8,23H19A2,2 0 0,0 21,21V7A2,2 0 0,0 19,5M16,1H4A2,2 0 0,0 2,3V17H4V3H16V1Z";
    private const string Paste = "M19,20H5V4H7V7H17V4H19M12,2A1,1 0 0,1 13,3A1,1 0 0,1 12,4A1,1 0 0,1 11,3A1,1 0 0,1 12,2M19,2H14.82C14.4,0.84 13.3,0 12,0C10.7,0 9.6,0.84 9.18,2H5A2,2 0 0,0 3,4V20A2,2 0 0,0 5,22H19A2,2 0 0,0 21,20V4A2,2 0 0,0 19,2Z";
    private const string Undo = "M12.5,8C9.85,8 7.45,9 5.6,10.6L2,7V16H11L7.38,12.38C8.77,11.22 10.54,10.5 12.5,10.5C16.04,10.5 19.05,12.81 20.1,16L22.47,15.22C21.08,11.03 17.15,8 12.5,8Z";
    private const string Close = "M19,6.41L17.59,5L12,10.59L6.41,5L5,6.41L10.59,12L5,17.59L6.41,19L12,13.41L17.59,19L19,17.59L13.41,12L19,6.41Z";
    private const string Export = "M14,3V5H17.59L7.76,14.83L9.17,16.24L19,6.41V10H21V3M19,19H5V5H12V3H5C3.89,3 3,3.9 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V12H19V19Z";
    private const string Plus = Add;
    private const string Expand = "M4,11 L20,11 L20,13 L4,13 Z M12,2 L17.5,7.4 L13.6,7.4 L13.6,9.4 L10.4,9.4 L10.4,7.4 L6.5,7.4 Z M12,22 L17.5,16.6 L13.6,16.6 L13.6,14.6 L10.4,14.6 L10.4,16.6 L6.5,16.6 Z";
    private const string Collapse = "M4,11 L20,11 L20,13 L4,13 Z M12,9.4 L17.5,4 L13.6,4 L13.6,2 L10.4,2 L10.4,4 L6.5,4 Z M12,14.6 L17.5,20 L13.6,20 L13.6,22 L10.4,22 L10.4,20 L6.5,20 Z";
    // PopMenu Hero's toolbar: shapes of their own, so Save As, Import and Collapse Root are not mistaken for Save, Open and Collapse All.
    private const string SaveAs = "F0 M 12.5,7.58 L 4.3,7.58 L 4.3,4.3 L 12.5,4.3 M 10.04,15.78 A 2.46,2.46 0 0,1 7.58,13.32 A 2.46,2.46 0 0,1 10.04,10.86 A 2.46,2.46 0 0,1 12.5,13.32 A 2.46,2.46 0 0,1 10.04,15.78 M 14.14,2.66 L 4.3,2.66 C 3.389,2.66 2.66,3.398 2.66,4.3 L 2.66,15.78 A 1.64,1.64 0 0,0 4.3,17.42 L 15.78,17.42 A 1.64,1.64 0 0,0 17.42,15.78 L 17.42,5.94 L 14.14,2.66 Z M 22.654,13.905 C 22.904,13.656 22.904,13.24 22.654,13.003 L 21.156,11.505 C 20.92,11.256 20.504,11.256 20.254,11.505 L 19.076,12.676 L 21.476,15.076 M 11.32,20.44 L 11.32,22.84 L 13.72,22.84 L 20.798,15.755 L 18.398,13.355 L 11.32,20.44 Z";
    private const string Import = "M3,14 L5,14 L5,18 L19,18 L19,14 L21,14 L21,20 L3,20 Z M10.4,3 L13.6,3 L13.6,9 L17,9 L12,14.4 L7,9 L10.4,9 Z";
    private const string CollapseRoot = "M4,3 L20,3 L20,5 L4,5 Z M12,7 L18.5,13.5 L14.2,13.5 L14.2,21 L9.8,21 L9.8,13.5 L5.5,13.5 Z";
    // A menu panel: a title bar, entries, and a submenu arrow beside it
    private const string Game = "F0 M4,3 L16,3 Q18,3 18,5 L18,19 Q18,21 16,21 L4,21 Q2,21 2,19 L2,5 Q2,3 4,3 Z M5,6 L15,6 L15,8 L5,8 Z M5,10 L15,10 L15,12.4 L5,12.4 Z M5,14.4 L12,14.4 L12,16.4 L5,16.4 Z M19.5,9 L22.5,12 L19.5,15 Z";
    private const string Eye = "M12,9A3,3 0 0,0 9,12A3,3 0 0,0 12,15A3,3 0 0,0 15,12A3,3 0 0,0 12,9M12,17A5,5 0 0,1 7,12A5,5 0 0,1 12,7A5,5 0 0,1 17,12A5,5 0 0,1 12,17M12,4.5C7,4.5 2.73,7.61 1,12C2.73,16.39 7,19.5 12,19.5C17,19.5 21.27,16.39 23,12C21.27,7.61 17,4.5 12,4.5Z";

    // Order matters: more specific keywords first.
    private static readonly (string Keyword, string Data)[] Map =
    {
        ("save as", SaveAs),
        ("save", Save),
        ("new from folder", Folder),
        ("new", NewFile),
        ("open folder", Folder),
        ("open", FolderOpen),
        ("import", Import),
        ("export", Export),
        ("refresh", Refresh),
        ("reload", Refresh),
        ("sync", Refresh),
        ("quit", Quit),
        ("close", Close),
        ("option", Cog),
        ("about", Info),
        ("add", Plus),
        ("pack", Add),
        ("delete", Delete),
        ("copy", Copy),
        ("paste", Paste),
        ("undo", Undo),
        ("expand", Expand),
        ("collapse root", CollapseRoot),
        ("collapse", Collapse),
        ("game", Game),
        ("preview", Eye),
    };

    private static readonly Dictionary<string, Geometry?> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The path data of the icon a label gets (the first keyword that matches), or null if none does.</summary>
    internal static string? DataFor(string label)
    {
        foreach (var (keyword, data) in Map)
            if (label.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                return data;
        return null;
    }

    public static Geometry? For(string label)
    {
        if (Cache.TryGetValue(label, out var cached)) return cached;
        var data = DataFor(label);
        var g = data is null ? null : Geometry.Parse(data);
        Cache[label] = g;
        return g;
    }
}
