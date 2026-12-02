using System.Linq;
using CityHelper.Services.Powers;
using Xunit;

namespace CityHelper.Tests;

/// <summary>The power list built into the program (Assets\Powers.json): the lookup works without a download.</summary>
public class PowerCacheTests
{
    [Fact]
    public void Built_in_list_has_the_player_archetypes_and_their_power_sets()
    {
        var data = PowerCache.LoadBundled();

        Assert.NotNull(data);
        Assert.Equal(15, data!.Archetypes.Count);
        var blaster = data.Archetypes.Single(a => a.Name == "blaster");
        foreach (var group in new[] { "Primary", "Secondary", "Pool", "Epic", "Inherent" })
            Assert.NotEmpty(blaster.Groups[group]);
    }

    [Fact]
    public void Built_in_list_holds_lowercase_full_power_names()
    {
        var data = PowerCache.LoadBundled()!;
        var powers = data.Sets.SelectMany(s => s.Powers).ToList();

        var blazing = powers.Single(p => p.Name == "blaster_ranged.archery.blazing_arrow");
        Assert.Equal("Blazing Arrow", blazing.Display);
        Assert.All(powers, p => Assert.Equal(p.Name.ToLowerInvariant(), p.Name));
    }

    [Fact]
    public void Every_power_set_an_archetype_uses_is_in_the_list()
    {
        var data = PowerCache.LoadBundled()!;
        var keys = data.Sets.Select(s => s.Key).ToHashSet();

        Assert.All(data.Archetypes.SelectMany(a => a.Groups.Values).SelectMany(k => k), key => Assert.Contains(key, keys));
    }
}
