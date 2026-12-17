using PokeLog.Services;
using Xunit;

namespace PokeLog.Tests;

public sealed class ManifestValidationTests
{
    private static readonly HashSet<string> SupportedRuleTypes =
    [
        "event_flag",
        "event_work",
        "badge",
        "pokedex_count",
        "pokedex_species",
        "pokemon_scan",
        "battle_frontier",
        "pokeathlon",
        "bag_item",
        "composite",
    ];

    [Fact]
    public void Manifest_Loads_AndHasValidStructure()
    {
        var service = new HeartGoldSaveService();
        var manifest = service.LoadManifest();

        Assert.Equal("heartgold", manifest.GameId);
        Assert.Equal(9, manifest.MythicalSpeciesIds.Count);
        Assert.Equal(5, manifest.JohtoDexExtraSpeciesIds.Count);
        Assert.Contains(manifest.Tiers, t => t.Id == "official_100");
        Assert.Contains(manifest.Tiers, t => t.Id == "absolute_100");
        Assert.NotEmpty(manifest.Categories);

        var allItems = manifest.Categories.SelectMany(c => c.Items).ToList();
        Assert.Equal(allItems.Count, allItems.Select(i => i.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var stars = allItems.Where(i => i.IsTrainerCardStar).OrderBy(i => i.StarIndex).ToList();
        Assert.Equal(5, stars.Count);
        Assert.Equal([1, 2, 3, 4, 5], stars.Select(s => s.StarIndex ?? 0).ToArray());

        foreach (var item in allItems)
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Id));
            Assert.False(string.IsNullOrWhiteSpace(item.Title));
            Assert.True(item.Tier is "official_100" or "absolute_100", $"Invalid tier on '{item.Id}'.");

            if (item.Unverified)
            {
                Assert.False(string.IsNullOrWhiteSpace(item.UnverifiedReason), $"Unverified item '{item.Id}' must include a reason.");
            }
            else
            {
                Assert.NotNull(item.Rule);
                AssertValidRule(item.Rule!);
            }
        }
    }

    [Fact]
    public void EmbeddedManifestResource_IsPresent()
    {
        using var stream = typeof(HeartGoldSaveService).Assembly
            .GetManifestResourceStream("PokeLog.Data.heartgold.json");
        Assert.NotNull(stream);
        Assert.True(stream!.Length > 1000);
    }

    private static void AssertValidRule(PokeLog.Models.CheckRule rule)
    {
        Assert.Contains(rule.Type, SupportedRuleTypes);
        if (rule.Type == "composite")
        {
            Assert.NotNull(rule.Rules);
            Assert.NotEmpty(rule.Rules!);
            foreach (var child in rule.Rules!)
                AssertValidRule(child);
        }
    }
}
