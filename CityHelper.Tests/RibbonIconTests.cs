using System.Text.RegularExpressions;
using CityHelper.Ribbon;
using Xunit;

namespace CityHelper.Tests;

/// <summary>PopMenu Hero's toolbar icons: every one has its own shape, and the path data is well formed.</summary>
public class RibbonIconTests
{
    private static readonly string[] Toolbar =
    {
        "New", "Open", "Save", "Save As", "Import", "Undo", "Copy", "Paste", "Delete", "Expand All", "Collapse Root", "Collapse All", "MNU Preview", "Game Preview",
    };

    // How many numbers each SVG path command takes
    private static readonly Dictionary<char, int> Arity = new()
    {
        ['M'] = 2, ['L'] = 2, ['H'] = 1, ['V'] = 1, ['C'] = 6, ['S'] = 4, ['Q'] = 4, ['T'] = 2, ['A'] = 7, ['Z'] = 0,
    };

    /// <summary>
    /// Checks path data the way the SVG grammar reads it (an optional "F0" / "F1" fill rule first, then commands each followed
    /// by whole sets of numbers). Avalonia needs a drawing platform to parse a geometry, which a test does not have.
    /// </summary>
    private static (bool Ok, string Problem, int Figures) Validate(string data)
    {
        var text = data.Trim();
        if (Regex.IsMatch(text, @"^F[01]\s"))
            text = text[2..].Trim();

        int figures = 0;
        if (text.Length == 0 || char.ToUpperInvariant(text[0]) != 'M')
            return (false, "a path starts with M", 0);

        foreach (Match m in Regex.Matches(text, @"([A-Za-z])([^A-Za-z]*)"))
        {
            var command = char.ToUpperInvariant(m.Groups[1].Value[0]);
            if (!Arity.TryGetValue(command, out var arity))
                return (false, $"unknown command {m.Groups[1].Value}", figures);
            if (command == 'M')
                figures++;

            var numbers = Regex.Matches(m.Groups[2].Value, @"-?\d*\.?\d+(?:[eE][-+]?\d+)?");
            var leftovers = Regex.Replace(m.Groups[2].Value, @"-?\d*\.?\d+(?:[eE][-+]?\d+)?", "").Trim(' ', ',', '\t');
            if (leftovers.Length > 0)
                return (false, $"unexpected text '{leftovers}' after {m.Groups[1].Value}", figures);
            if (arity == 0 ? numbers.Count != 0 : numbers.Count == 0 || numbers.Count % arity != 0)
                return (false, $"{m.Groups[1].Value} has {numbers.Count} numbers, not a multiple of {arity}", figures);
        }
        return (true, "", figures);
    }

    [Fact]
    public void Every_toolbar_command_has_an_icon_with_well_formed_path_data()
    {
        foreach (var label in Toolbar)
        {
            var data = RibbonIcons.DataFor(label);

            Assert.True(data is not null, $"{label} has no icon");
            var (ok, problem, figures) = Validate(data!);
            Assert.True(ok, $"{label}: {problem}");
            Assert.True(figures > 0, $"{label} draws nothing");
        }
    }

    [Fact]
    public void The_new_icons_are_well_formed()
    {
        foreach (var label in new[] { "Save As", "Import", "Expand All", "Collapse All", "Collapse Root" })
            Assert.True(Validate(RibbonIcons.DataFor(label)!).Ok, label);
    }

    [Fact]
    public void The_validator_notices_a_broken_path()
    {
        Assert.False(Validate("M0,0 L5").Ok);              // a point is missing a coordinate
        Assert.False(Validate("L5,5").Ok);                 // no start
        Assert.False(Validate("M0,0 X5,5").Ok);            // not a command
        Assert.True(Validate("F0 M0,0 L5,5 Z").Ok);
    }

    [Fact]
    public void No_two_toolbar_commands_share_an_icon()
    {
        var shapes = Toolbar.Select(l => (Label: l, Data: RibbonIcons.DataFor(l)!)).ToList();

        Assert.All(shapes.GroupBy(s => s.Data), g => Assert.True(g.Count() == 1, "the same icon for " + string.Join(" and ", g.Select(x => x.Label))));
    }

    [Theory]
    [InlineData("Save As", "Save")]
    [InlineData("Import", "Open")]
    [InlineData("Collapse Root", "Collapse All")]
    public void The_pairs_that_were_the_same_picture_are_now_different(string label, string other)
    {
        Assert.NotEqual(RibbonIcons.DataFor(other), RibbonIcons.DataFor(label));
    }

    [Fact]
    public void Save_As_puts_a_pencil_over_the_disk_with_an_even_odd_fill_so_the_overlap_is_a_gap()
    {
        var saveAs = RibbonIcons.DataFor("Save As")!;

        Assert.StartsWith("F0 ", saveAs);
        Assert.True(Validate(saveAs).Figures > Validate(RibbonIcons.DataFor("Save")!).Figures);       // the disk, and the pencil
    }

    [Fact]
    public void Labels_with_no_icon_keyword_get_none()
    {
        Assert.Null(RibbonIcons.DataFor("Something Unrelated"));
    }
}
