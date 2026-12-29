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
        "hall_of_fame",
        "pokedex_count",
        "pokedex_species",
        "pokemon_scan",
        "battle_frontier",
        "pokeathlon",
        "bag_item",
        "game_record",
        "museum_paintings",
        "joyful_minigames",
        "trainer_hill",
        "decoration",
        "underground",
        "poketch",
        "villa_furniture",
        "battle_subway",
        "musical_props",
        "entralink",
        "medal",
        "pwt",
        "join_avenue",
        "key_system",
        "gen1_misc",
        "gen2_misc",
        "battle_maison",
        "opowers",
        "super_training",
        "gen6_misc",
        "composite",
    ];

    private static readonly HashSet<string> SupportedBadgeSprites =
    [
        // Johto (8)
        "zephyr", "hive", "plain", "fog", "storm", "mineral", "glacier", "rising",
        // Kanto (8)
        "boulder", "cascade", "thunder", "rainbow", "soul", "marsh", "volcano", "earth",
        // Hoenn (8)
        "stone", "knuckle", "dynamo", "heat", "balance", "feather", "mind", "rain",
        // Sinnoh (8)
        "coal", "forest", "cobble", "fen", "relic", "mine", "icicle", "beacon",
        // Unova (10)
        "trio", "basic", "toxic", "insect", "bolt", "quake", "jet", "freeze", "legend", "wave",
        // Kalos (8)
        "bug", "cliff", "rumble", "plant", "voltage", "fairy", "psychic", "iceberg",
    ];

    private static readonly HashSet<string> SupportedItemSprites =
    [
        "choice-scarf", "dowsing-machine", "explorer-kit", "fashion-case",
        "gracidea", "hall-of-fame", "journal", "master-ball",
        "mystery-egg", "oran-berry", "pal-pad", "poffin-case",
        "poke-radar", "pokeblock-case", "pokedex", "rare-candy",
        "tm-case", "town-map", "vs-recorder", "vs-seeker",
    ];

    [Theory]
    [InlineData("red", 1, 151, 4, 8)]
    [InlineData("blue", 1, 151, 4, 8)]
    [InlineData("yellow", 1, 151, 4, 8)]
    [InlineData("gold", 2, 251, 4, 16)]
    [InlineData("silver", 2, 251, 4, 16)]
    [InlineData("crystal", 2, 251, 4, 16)]
    [InlineData("ruby", 3, 386, 4, 8)]
    [InlineData("sapphire", 3, 386, 4, 8)]
    [InlineData("emerald", 3, 386, 4, 8)]
    [InlineData("firered", 3, 386, 4, 8)]
    [InlineData("leafgreen", 3, 386, 4, 8)]
    [InlineData("diamond", 4, 493, 5, 8)]
    [InlineData("pearl", 4, 493, 5, 8)]
    [InlineData("platinum", 4, 493, 5, 8)]
    [InlineData("heartgold", 4, 493, 5, 16)]
    [InlineData("soulsilver", 4, 493, 5, 16)]
    [InlineData("black", 5, 649, 5, 8)]
    [InlineData("white", 5, 649, 5, 8)]
    [InlineData("black2", 5, 649, 5, 8)]
    [InlineData("white2", 5, 649, 5, 8)]
    [InlineData("x", 6, 721, 3, 8)]
    [InlineData("y", 6, 721, 3, 8)]
    [InlineData("omegaruby", 6, 721, 3, 8)]
    [InlineData("alphasapphire", 6, 721, 3, 8)]
    public void AllManifests_Load_AndHaveValidStructureAndSprites(
        string gameId,
        int expectedGen,
        int expectedMaxSpecies,
        int expectedStars,
        int expectedBadges)
    {
        var service = new PokemonSaveService();
        var manifest = service.LoadManifest(gameId);

        Assert.Equal(gameId, manifest.GameId);
        Assert.Equal(expectedGen, manifest.Generation);
        Assert.Equal(expectedMaxSpecies, manifest.MaxSpeciesId);
        Assert.Equal(expectedStars, manifest.MaxTrainerCardStars);
        Assert.Equal(expectedBadges, manifest.Badges.Count);
        Assert.Contains(manifest.Tiers, t => t.Id == "official_100");
        Assert.Contains(manifest.Tiers, t => t.Id == "absolute_100");
        Assert.NotEmpty(manifest.Categories);

        foreach (var b in manifest.Badges)
            Assert.Contains(b.Name.ToLowerInvariant(), SupportedBadgeSprites);

        var allItems = manifest.Categories.SelectMany(c => c.Items).ToList();
        Assert.Equal(allItems.Count, allItems.Select(i => i.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var stars = allItems.Where(i => i.IsTrainerCardStar).OrderBy(i => i.StarIndex).ToList();
        Assert.Equal(expectedStars, stars.Count);
        Assert.Equal(Enumerable.Range(1, expectedStars).ToArray(), stars.Select(s => s.StarIndex ?? 0).ToArray());

        foreach (var item in allItems)
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Id));
            Assert.False(string.IsNullOrWhiteSpace(item.Title));
            Assert.True(item.Tier is "official_100" or "absolute_100", $"Invalid tier on '{gameId}:{item.Id}'.");

            if (item.SpriteSpeciesId is int speciesId)
                Assert.InRange(speciesId, 1, expectedMaxSpecies);

            if (!string.IsNullOrWhiteSpace(item.BadgeSprite))
                Assert.Contains(item.BadgeSprite.ToLowerInvariant(), SupportedBadgeSprites);

            if (!string.IsNullOrWhiteSpace(item.ItemSprite))
                Assert.Contains(item.ItemSprite.ToLowerInvariant(), SupportedItemSprites);

            if (item.Unverified)
            {
                Assert.False(string.IsNullOrWhiteSpace(item.UnverifiedReason), $"Unverified item '{gameId}:{item.Id}' must include a reason.");
            }
            else
            {
                Assert.NotNull(item.Rule);
                AssertValidRule(item.Rule!);
            }
        }
    }

    [Theory]
    [InlineData("red")]
    [InlineData("blue")]
    [InlineData("yellow")]
    [InlineData("gold")]
    [InlineData("silver")]
    [InlineData("crystal")]
    [InlineData("ruby")]
    [InlineData("sapphire")]
    [InlineData("emerald")]
    [InlineData("firered")]
    [InlineData("leafgreen")]
    [InlineData("diamond")]
    [InlineData("pearl")]
    [InlineData("platinum")]
    [InlineData("heartgold")]
    [InlineData("soulsilver")]
    [InlineData("black")]
    [InlineData("white")]
    [InlineData("black2")]
    [InlineData("white2")]
    [InlineData("x")]
    [InlineData("y")]
    [InlineData("omegaruby")]
    [InlineData("alphasapphire")]
    public void EmbeddedManifestResources_ArePresentForAllSupportedGames(string gameId)
    {
        using var stream = typeof(PokemonSaveService).Assembly
            .GetManifestResourceStream($"PokeLog.Data.{gameId}.json");
        Assert.NotNull(stream);
        Assert.True(stream!.Length > 1000);
    }

    [Fact]
    public void AllManifests_HaveConsistentOfficialNationalTargets()
    {
        var service = new PokemonSaveService();
        foreach (string gameId in PokemonSaveService.SupportedGameIds)
        {
            var manifest = service.LoadManifest(gameId);
            if (manifest.OfficialNationalTarget > 0)
            {
                Assert.Equal(
                    manifest.MaxSpeciesId - manifest.MythicalSpeciesIds.Count,
                    manifest.OfficialNationalTarget);
            }
        }
    }

    [Fact]
    public void AllManifests_SpritesExistOnDisk_AndTiersAreConsistent()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string spritesDir = Path.Combine(repoRoot, "PokeLog", "Assets", "Sprites");
        string dataDir = Path.Combine(repoRoot, "PokeLog.Core", "Data");

        Assert.Equal(
            Directory.GetFiles(dataDir, "*.json").Length,
            PokemonSaveService.SupportedGameIds.Count);

        var service = new PokemonSaveService();
        foreach (string gameId in PokemonSaveService.SupportedGameIds)
        {
            Assert.True(File.Exists(Path.Combine(spritesDir, "logos", $"{gameId}.png")), $"Missing logo for {gameId}");

            var manifest = service.LoadManifest(gameId);
            var abs = manifest.Tiers.FirstOrDefault(t => t.Id == "absolute_100");
            Assert.NotNull(abs);
            Assert.Contains("official_100", abs!.IncludesTiers);
            Assert.Contains("absolute_100", abs.IncludesTiers);

            foreach (var badge in manifest.Badges)
            {
                string badgeFile = Path.Combine(spritesDir, "badges", $"{badge.Name.ToLowerInvariant()}.png");
                Assert.True(File.Exists(badgeFile), $"Missing badge sprite {badgeFile} in {gameId}");
            }

            foreach (var item in manifest.Categories.SelectMany(c => c.Items))
            {
                if (!string.IsNullOrWhiteSpace(item.BadgeSprite))
                    Assert.True(File.Exists(Path.Combine(spritesDir, "badges", $"{item.BadgeSprite}.png")), $"Missing badge {item.BadgeSprite} in {gameId}");
                if (!string.IsNullOrWhiteSpace(item.ItemSprite))
                    Assert.True(File.Exists(Path.Combine(spritesDir, "items", $"{item.ItemSprite}.png")), $"Missing item {item.ItemSprite} in {gameId}");
                if (item.SpriteSpeciesId is int sp)
                {
                    string folder = item.SpriteShiny ? "shiny" : "regular";
                    Assert.True(File.Exists(Path.Combine(spritesDir, "battle", folder, $"{sp:D3}.png")), $"Missing battle sprite {sp:D3} in {gameId}");
                }
            }
        }
    }

    private static void AssertValidRule(PokeLog.Models.CheckRule rule)
    {
        Assert.Contains(rule.Type, SupportedRuleTypes);
        if (rule.Type == "bag_item" && rule.Target is int target)
        {
            int available = rule.ItemIds?.Count
                ?? (rule.RangeStart is int s && rule.RangeEnd is int e && e >= s ? e - s + 1 : rule.ItemId.HasValue ? 1 : 0);
            Assert.True(target <= available, $"bag_item target {target} exceeds available item count {available}.");
        }
        if (rule.Type == "composite")
        {
            Assert.Contains((rule.Operator ?? "all_of").ToLowerInvariant(), new[] { "all_of", "any_of", "count_at_least" });
            Assert.NotNull(rule.Rules);
            Assert.NotEmpty(rule.Rules!);
            foreach (var child in rule.Rules!)
                AssertValidRule(child);
        }
    }
}
