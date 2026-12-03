using CityHelper.Services.Powers;
using CityHelper.ViewModels;
using Xunit;

namespace CityHelper.Tests;

/// <summary>The built-in table of extra powers (Assets\powers_table.csv) and the Type filter that lists its types.</summary>
public class PowerExtrasTests
{
    private const string Header = "category,powerset,powerset_display_name,power_name,power_display_name\n";

    // ------------------------------------------------------------ reading the table

    [Fact]
    public void Rows_are_read_with_lowercase_names_the_set_key_and_the_type()
    {
        var extras = PowerExtras.Parse(Header +
            "Epic,Blaster Mace Mastery,Mace Mastery,Epic.Blaster_Mace_Mastery.Power_Boost,Summon Spiderlings\n" +
            "Temporary_Powers,Accolades,Accolades,Temporary_Powers.Accolades.Atlas_Medallion,Atlas Medallion\n");

        Assert.Equal(new PowerExtra("Epic", "epic.blaster_mace_mastery", "Mace Mastery", "epic.blaster_mace_mastery.power_boost", "Summon Spiderlings"), extras[0]);
        Assert.Equal("Temporary Powers", extras[1].Group);                       // the underscore becomes a space
        Assert.Equal("temporary_powers.accolades", extras[1].SetKey);
    }

    [Fact]
    public void A_blank_set_display_name_falls_back_to_the_set_column()
    {
        var extras = PowerExtras.Parse(Header + "Temporary_Powers,Phasing,,Temporary_Powers.Phasing.Phase_Shift,Phase Shift\n");

        Assert.Equal("Phasing", extras.Single().SetDisplay);
    }

    [Fact]
    public void Quoted_fields_may_hold_commas_and_quotes_and_other_line_endings_work()
    {
        var extras = PowerExtras.Parse(Header.Replace("\n", "\r\n") +
            "Prestige,Fun,\"Just, for \"\"Fun\"\"\",Prestige.Fun.Bubbles,\"Bubbles, Bubbles\"\r\n");

        Assert.Equal("Just, for \"Fun\"", extras.Single().SetDisplay);
        Assert.Equal("Bubbles, Bubbles", extras.Single().Display);
    }

    [Fact]
    public void Rows_that_are_short_or_have_no_set_in_the_power_name_are_left_out()
    {
        var extras = PowerExtras.Parse(Header + "Epic,A,B,only_one_part,Name\nEpic,A,B\n\nEpic,A,B,Epic.A.Ok,Fine\n");

        Assert.Equal("epic.a.ok", extras.Single().Name);
    }

    // ------------------------------------------------------------ merging into the list

    private static PowerData Data() => new()
    {
        Sets = { new PowerSetInfo { Key = "epic.x_mastery", Display = "X Mastery", Powers = { new PowerInfo { Name = "epic.x_mastery.one", Display = "One" } } } },
        Archetypes =
        {
            new PowerArchetypeInfo { Name = "blaster", Display = "Blaster", Groups = { ["Epic"] = new List<string> { "epic.x_mastery" } } },
            new PowerArchetypeInfo { Name = "tanker", Display = "Tanker" },
        },
    };

    [Fact]
    public void A_new_set_goes_to_every_archetype_under_its_type()
    {
        var data = Data();

        PowerExtras.Apply(data, new[] { new PowerExtra("Incarnate", "incarnate.alpha", "Alpha", "incarnate.alpha.boost", "Boost") });

        Assert.Contains(data.Sets, s => s.Key == "incarnate.alpha" && s.Powers.Single().Display == "Boost");
        Assert.All(data.Archetypes, a => Assert.Equal(new[] { "incarnate.alpha" }, a.Groups["Incarnate"]));
    }

    [Fact]
    public void A_set_that_is_there_only_gets_the_powers_it_is_missing_and_keeps_its_archetypes()
    {
        var data = Data();

        PowerExtras.Apply(data, new[]
        {
            new PowerExtra("Epic", "epic.x_mastery", "X Mastery", "epic.x_mastery.one", "One"),        // already there
            new PowerExtra("Epic", "epic.x_mastery", "X Mastery", "epic.x_mastery.two", "Two"),        // new
        });

        var set = data.Sets.Single(s => s.Key == "epic.x_mastery");
        Assert.Equal(new[] { "epic.x_mastery.one", "epic.x_mastery.two" }, set.Powers.Select(p => p.Name));
        Assert.Equal(new[] { "epic.x_mastery" }, data.Archetypes[0].Groups["Epic"]);
        Assert.False(data.Archetypes[1].Groups.ContainsKey("Epic"));                                    // not given to tanker
    }

    [Fact]
    public void Merging_twice_adds_nothing_the_second_time()
    {
        var data = Data();
        var extras = new[] { new PowerExtra("Prestige", "prestige.fun", "Fun", "prestige.fun.bubbles", "Bubbles") };

        PowerExtras.Apply(data, extras);
        PowerExtras.Apply(data, extras);

        Assert.Single(data.Sets, s => s.Key == "prestige.fun");
        Assert.Single(data.Sets.Single(s => s.Key == "prestige.fun").Powers);
        Assert.Single(data.Archetypes[0].Groups["Prestige"]);
    }

    // ------------------------------------------------------------ the real table

    [Fact]
    public void The_built_in_table_has_all_its_types_and_its_rows()
    {
        var types = PowerExtras.All.Select(e => e.Group).Distinct().OrderBy(g => g).ToList();

        Assert.Equal(new[] { "Epic", "Incarnate", "Inherent", "Inspirations", "Pool", "Prestige", "Temporary Powers" }, types);
        Assert.Equal(3349, PowerExtras.All.Count);
        Assert.Equal(PowerExtras.All.Count, PowerExtras.All.Select(e => e.Name).Distinct().Count());     // no power twice
    }

    [Fact]
    public void The_loaded_list_has_the_extra_powers_and_the_raw_copies_stay_as_they_were()
    {
        var raw = PowerCache.LoadBundled()!;
        var merged = PowerCache.Load()!;
        int Powers(PowerData d) => d.Sets.Sum(s => s.Powers.Count);

        Assert.True(Powers(merged) > Powers(raw) + 3000);                       // about 3,000 powers the site data lacks
        Assert.DoesNotContain(raw.Sets, s => s.Key.StartsWith("incarnate."));     // the Update grid counts the copies as they are
        Assert.Contains(merged.Sets, s => s.Key == "incarnate.alpha");
        Assert.Equal("Summon Spiderlings", merged.Sets.Single(s => s.Key == "epic.blaster_mace_mastery").Powers
            .Single(p => p.Name == "epic.blaster_mace_mastery.power_boost").Display);

        var all = merged.Sets.SelectMany(s => s.Powers).Select(p => p.Name).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());                          // merged without doubling anything
    }

    [Fact]
    public void Every_archetype_gets_the_incarnate_inspirations_prestige_and_temporary_sets()
    {
        var merged = PowerCache.Load()!;
        var keys = merged.Sets.Select(s => s.Key).ToHashSet();

        foreach (var archetype in merged.Archetypes)
        {
            foreach (var type in new[] { "Incarnate", "Inspirations", "Prestige", "Temporary Powers" })
                Assert.NotEmpty(archetype.Groups[type]);
            Assert.All(archetype.Groups.Values.SelectMany(k => k), key => Assert.Contains(key, keys));
        }
    }

    // ------------------------------------------------------------ the category filter

    [Fact]
    public void The_first_level_lists_archetype_and_the_types_that_belong_to_no_archetype()
    {
        var vm = new PowerPickerViewModel();

        // Primary and Secondary are not here: they come after an archetype is chosen
        Assert.Equal(new[] { "All categories", "Archetype", "Pool", "Epic", "Inherent", "Incarnate", "Inspirations", "Prestige", "Temporary Powers" },
                     vm.Categories.Select(c => c.Display));
    }

    [Theory]
    [InlineData("Incarnate")]
    [InlineData("Inspirations")]
    [InlineData("Prestige")]
    [InlineData("Temporary Powers")]
    [InlineData("Epic")]
    [InlineData("Inherent")]
    [InlineData("Pool")]
    public void Choosing_a_category_lists_only_that_type_and_its_power_sets(string category)
    {
        var vm = new PowerPickerViewModel();

        vm.SelectedCategory = vm.Categories.Single(c => c.Display == category);

        Assert.NotEmpty(vm.Rows);
        Assert.All(vm.Rows, r => Assert.Equal(category, r.Group));
        Assert.True(vm.ShowPowerSets);                          // the last level shows at once
        Assert.False(vm.ShowArchetype);
        Assert.False(vm.ShowKind);
        Assert.True(vm.PowerSets.Count > 1);
    }

    [Fact]
    public void An_incarnate_power_is_not_tied_to_an_archetype()
    {
        var vm = new PowerPickerViewModel();
        vm.SelectedCategory = vm.Categories.Single(c => c.Display == "Incarnate");
        vm.Search = "alpha";

        Assert.Contains(vm.Rows, r => r.Name.StartsWith("incarnate.alpha."));
        Assert.All(vm.Rows, r => Assert.Equal("All archetypes", r.ArchetypeText));
    }

    // ------------------------------------------------------------ the archetype levels

    [Fact]
    public void The_archetype_filter_shows_for_the_archetype_category_and_primary_and_secondary_only_once_one_is_chosen()
    {
        var vm = new PowerPickerViewModel();

        Assert.False(vm.ShowArchetype);                         // all categories: nothing below the first level
        Assert.False(vm.ShowKind);
        Assert.False(vm.ShowPowerSets);

        vm.SelectedCategory = vm.Categories.Single(c => c.Display == "Archetype");
        Assert.True(vm.ShowArchetype);
        Assert.False(vm.ShowKind);                              // no archetype chosen yet
        Assert.False(vm.ShowPowerSets);

        vm.SelectedArchetype = vm.Archetypes.Single(a => a.Key == "blaster");
        Assert.True(vm.ShowKind);                               // now Primary / Secondary, and the last level
        Assert.True(vm.ShowPowerSets);
    }

    [Fact]
    public void The_archetype_category_lists_only_primary_and_secondary_powers()
    {
        var vm = new PowerPickerViewModel();
        vm.SelectedCategory = vm.Categories.Single(c => c.Display == "Archetype");

        Assert.NotEmpty(vm.Rows);
        Assert.All(vm.Rows, r => Assert.Contains(r.Group, new[] { "Primary", "Secondary" }));

        vm.SelectedArchetype = vm.Archetypes.Single(a => a.Key == "blaster");
        Assert.All(vm.Rows, r => Assert.Equal("Blaster", r.ArchetypeText));
        Assert.Contains(vm.Rows, r => r.Group == "Primary");
        Assert.Contains(vm.Rows, r => r.Group == "Secondary");

        vm.SelectedKind = vm.Kinds.Single(k => k.Key == "Primary");
        Assert.All(vm.Rows, r => Assert.Equal("Primary", r.Group));
        Assert.Contains("Archery", vm.PowerSets.Select(s => s.Display));
        Assert.DoesNotContain("Devices", vm.PowerSets.Select(s => s.Display));        // a secondary set
    }

    [Fact]
    public void The_power_set_is_the_last_level()
    {
        var vm = new PowerPickerViewModel();
        vm.SelectedCategory = vm.Categories.Single(c => c.Display == "Archetype");
        vm.SelectedArchetype = vm.Archetypes.Single(a => a.Key == "blaster");
        vm.SelectedKind = vm.Kinds.Single(k => k.Key == "Primary");

        vm.SelectedPowerSet = vm.PowerSets.Single(s => s.Display == "Archery");

        Assert.NotEmpty(vm.Rows);
        Assert.All(vm.Rows, r => Assert.StartsWith("blaster_ranged.archery.", r.Name));
    }

    [Fact]
    public void Choosing_at_one_level_clears_the_levels_below_it()
    {
        var vm = new PowerPickerViewModel();
        vm.SelectedCategory = vm.Categories.Single(c => c.Display == "Archetype");
        vm.SelectedArchetype = vm.Archetypes.Single(a => a.Key == "blaster");
        vm.SelectedKind = vm.Kinds.Single(k => k.Key == "Primary");
        vm.SelectedPowerSet = vm.PowerSets.Single(s => s.Display == "Archery");

        vm.SelectedArchetype = vm.Archetypes.Single(a => a.Key == "tanker");          // another archetype
        Assert.Equal("Primary and Secondary", vm.SelectedKind!.Display);
        Assert.Null(vm.SelectedPowerSet!.Key);

        vm.SelectedCategory = vm.Categories.Single(c => c.Display == "Epic");           // another category
        Assert.Null(vm.SelectedArchetype!.Key);
        Assert.Null(vm.SelectedPowerSet.Key);
        Assert.False(vm.ShowKind);
    }

    [Fact]
    public void Epic_sets_with_the_same_name_are_one_entry_with_the_powers_of_all_of_them()
    {
        var vm = new PowerPickerViewModel();
        vm.SelectedCategory = vm.Categories.Single(c => c.Display == "Epic");

        var names = vm.PowerSets.Select(s => s.Display).ToList();

        Assert.Single(names, n => n == "Dark Mastery");
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.DoesNotContain(names, n => n.Contains('('));

        vm.SelectedPowerSet = vm.PowerSets.Single(s => s.Display == "Dark Mastery");
        var sets = vm.Rows.Select(r => string.Join('.', r.Name.Split('.').Take(2))).Distinct().ToList();
        Assert.True(sets.Count > 1, "the powers of every set called Dark Mastery are listed");
        Assert.Contains(sets, k => k.EndsWith("dark_mastery"));
    }

    // ------------------------------------------------------------ hidden sets

    [Fact]
    public void Sets_with_silent_in_their_name_are_hidden()
    {
        var vm = new PowerPickerViewModel();
        vm.SelectedCategory = vm.Categories.Single(c => c.Display == "Incarnate");

        var sets = vm.PowerSets.Where(s => s.Key is not null).Select(s => s.Key!).ToList();

        Assert.Contains("Alpha", sets);                                                // the normal set is there...
        Assert.DoesNotContain(sets, k => k.Contains("Silent", StringComparison.OrdinalIgnoreCase));   // ...its silent copy is not
        Assert.DoesNotContain(vm.Rows, r => r.Name.Contains("_silent"));

        vm.SelectedCategory = vm.Categories[0];
        vm.Search = "silent";
        Assert.DoesNotContain(vm.Rows, r => r.Name.Contains("_silent."));              // not in a search of everything either
    }
}
