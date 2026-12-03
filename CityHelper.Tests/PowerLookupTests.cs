using CityHelper.Tools.References.ViewModels;
using CityHelper.ViewModels;
using Xunit;

namespace CityHelper.Tests;

/// <summary>The player power search as the References > Powers tab, and as PopMenu Hero's Lookup window.</summary>
public class PowerLookupTests
{
    [Fact]
    public void As_a_tab_it_copies_names_and_as_the_window_it_selects_them()
    {
        var tab = new PowerPickerViewModel();
        var window = new PowerPickerViewModel { IsPicker = true };

        Assert.False(tab.IsPicker);
        Assert.True(tab.IsLookup);
        Assert.StartsWith("Copy Name", tab.HelpText);
        Assert.Contains("Copy System Name", tab.HelpText);          // the tab has both copy buttons

        Assert.True(window.IsPicker);
        Assert.False(window.IsLookup);
        Assert.StartsWith("Select", window.HelpText);
    }

    [Fact]
    public void The_search_finds_a_power_by_name_and_the_count_is_the_status_bar_line()
    {
        var vm = new PowerPickerViewModel();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.Search = "blazing arrow";

        Assert.Contains(vm.Rows, r => r.Name == "blaster_ranged.archery.blazing_arrow");

        // Copy Name copies the display name; Copy System Name copies the full name
        var row = vm.Rows.Single(r => r.Name == "blaster_ranged.archery.blazing_arrow");
        Assert.Equal("Blazing Arrow", row.Display);
        Assert.Equal(vm.CountText, vm.StatusBarText);
        Assert.Contains("StatusBarText", changed);                // the tool's status bar follows the count
        Assert.NotEqual("", vm.StatusBarText);
    }

    [Fact]
    public void The_filters_narrow_the_list_by_category_archetype_primary_or_secondary_and_power_set()
    {
        var vm = new PowerPickerViewModel();
        vm.SelectedCategory = vm.Categories.Single(c => c.Display == "Archetype");
        vm.SelectedArchetype = vm.Archetypes.Single(a => a.Key == "blaster");
        vm.SelectedKind = vm.Kinds.Single(k => k.Key == "Primary");
        vm.SelectedPowerSet = vm.PowerSets.Single(s => s.Display == "Archery");

        Assert.NotEmpty(vm.Rows);
        Assert.All(vm.Rows, r => Assert.StartsWith("blaster_ranged.archery.", r.Name));
        Assert.All(vm.Rows, r => Assert.Equal("Primary", r.Group));
    }

    [Fact]
    public void Refresh_reads_the_list_again_and_keeps_it_working()
    {
        var vm = new PowerPickerViewModel();
        vm.Search = "aim";
        var before = vm.Rows.Count;

        vm.RefreshCommand.Execute(null);

        Assert.True(vm.HasData);
        Assert.NotEmpty(vm.Archetypes.Skip(1));                    // the archetypes are listed again
    }

    [Fact]
    public void References_has_a_powers_tab_that_follows_the_selected_tab_for_status_and_refresh()
    {
        var references = new ReferencesViewModel();
        references.SelectedTab = 3;                                // Powers

        references.Powers.Search = "blazing arrow";
        Assert.Equal(references.Powers.CountText, references.StatusBarText);
        Assert.NotEqual("", references.StatusBarText);

        references.RefreshCommand.Execute(null);                   // F5 refreshes the powers tab without touching the others
        Assert.True(references.Powers.HasData);

        references.SelectedTab = 0;
        Assert.NotEqual(references.Powers.CountText, references.StatusBarText);       // the other tabs show their own line
    }
}
