using System.Text.Json.Serialization;

namespace PokeLog.Models;

/// <summary>
/// Root declarative completion manifest loaded from Data/{gameId}.json.
/// </summary>
public sealed class GameManifest
{
    [JsonPropertyName("gameId")]
    public string GameId { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("version")]
    public string Version { get; set; } = "1.0.0";

    [JsonPropertyName("generation")]
    public int Generation { get; set; } = 4;

    [JsonPropertyName("maxSpeciesId")]
    public int MaxSpeciesId { get; set; } = 493;

    [JsonPropertyName("maxTrainerCardStars")]
    public int MaxTrainerCardStars { get; set; } = 5;

    [JsonPropertyName("regionalDexName")]
    public string RegionalDexName { get; set; } = "Johto";

    [JsonPropertyName("regionalDexTarget")]
    public int RegionalDexTarget { get; set; } = 256;

    [JsonPropertyName("officialNationalTarget")]
    public int OfficialNationalTarget { get; set; } = 484;

    [JsonPropertyName("supportsUnownForms")]
    public bool SupportsUnownForms { get; set; } = true;

    [JsonPropertyName("regionalSpeciesIds")]
    public List<int> RegionalSpeciesIds { get; set; } = [];

    [JsonPropertyName("mythicalSpeciesIds")]
    public List<int> MythicalSpeciesIds { get; set; } = [];

    [JsonPropertyName("johtoDexExtraSpeciesIds")]
    public List<int> JohtoDexExtraSpeciesIds { get; set; } = [];

    [JsonPropertyName("badges")]
    public List<BadgeDefinition> Badges { get; set; } = [];

    [JsonPropertyName("tiers")]
    public List<CompletionTier> Tiers { get; set; } = [];

    [JsonPropertyName("categories")]
    public List<CategoryDefinition> Categories { get; set; } = [];
}

/// <summary>
/// Declarative Gym Badge definition used to render the Trainer Card header badge strip.
/// </summary>
public sealed class BadgeDefinition
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("leader")]
    public string Leader { get; set; } = string.Empty;

    [JsonPropertyName("region")]
    public string Region { get; set; } = string.Empty;

    [JsonPropertyName("shortCode")]
    public string ShortCode { get; set; } = string.Empty;

    [JsonPropertyName("bitIndex")]
    public int BitIndex { get; set; }

    [JsonPropertyName("isSecondary")]
    public bool IsSecondary { get; set; }
}

/// <summary>
/// Completion tier definition (e.g., official_100, absolute_100).
/// </summary>
public sealed class CompletionTier
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("subtitle")]
    public string Subtitle { get; set; } = string.Empty;

    [JsonPropertyName("includesTiers")]
    public List<string> IncludesTiers { get; set; } = [];
}

/// <summary>
/// Logical milestone group displayed on the Milestones page.
/// </summary>
public sealed class CategoryDefinition
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("icon")]
    public string Icon { get; set; } = "Trophy24";

    [JsonPropertyName("items")]
    public List<ChecklistItem> Items { get; set; } = [];
}

/// <summary>
/// Single declarative completion requirement evaluated against a save file.
/// </summary>
public sealed class ChecklistItem
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("tier")]
    public string Tier { get; set; } = "official_100";

    [JsonPropertyName("group")]
    public string Group { get; set; } = string.Empty;

    [JsonPropertyName("isTrainerCardStar")]
    public bool IsTrainerCardStar { get; set; }

    [JsonPropertyName("starIndex")]
    public int? StarIndex { get; set; }

    [JsonPropertyName("unverified")]
    public bool Unverified { get; set; }

    [JsonPropertyName("unverifiedReason")]
    public string? UnverifiedReason { get; set; }

    [JsonPropertyName("spriteSpeciesId")]
    public int? SpriteSpeciesId { get; set; }

    [JsonPropertyName("spriteShiny")]
    public bool SpriteShiny { get; set; }

    [JsonPropertyName("badgeSprite")]
    public string? BadgeSprite { get; set; }

    [JsonPropertyName("itemSprite")]
    public string? ItemSprite { get; set; }

    [JsonPropertyName("rule")]
    public CheckRule? Rule { get; set; }
}

/// <summary>
/// Declarative rule primitive evaluated by CompletionEvaluator across Gen 3 &amp; Gen 4 saves.
/// </summary>
public sealed class CheckRule
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    // event_flag / hall_of_fame
    [JsonPropertyName("flagId")]
    public int? FlagId { get; set; }

    [JsonPropertyName("expected")]
    public bool? Expected { get; set; }

    // event_work
    [JsonPropertyName("workId")]
    public int? WorkId { get; set; }

    [JsonPropertyName("op")]
    public string? Op { get; set; }

    [JsonPropertyName("value")]
    public int? Value { get; set; }

    // badge
    [JsonPropertyName("region")]
    public string? Region { get; set; }

    [JsonPropertyName("bitIndex")]
    public int? BitIndex { get; set; }

    // pokedex_count / pokedex_species / pokemon_scan
    [JsonPropertyName("scope")]
    public string? Scope { get; set; }

    [JsonPropertyName("mode")]
    public string? Mode { get; set; }

    [JsonPropertyName("speciesId")]
    public int? SpeciesId { get; set; }

    [JsonPropertyName("speciesIds")]
    public List<int>? SpeciesIds { get; set; }

    [JsonPropertyName("predicate")]
    public string? Predicate { get; set; }

    // battle_frontier / pokeathlon / joyful_minigames / underground / poketch / villa_furniture / trainer_hill
    [JsonPropertyName("metric")]
    public string? Metric { get; set; }

    [JsonPropertyName("facility")]
    public string? Facility { get; set; }

    [JsonPropertyName("eventName")]
    public string? EventName { get; set; }

    // game_record (Gen 3 RecID3*)
    [JsonPropertyName("recordId")]
    public int? RecordId { get; set; }

    // decoration (Gen 3 Decoration3) / medal (Gen 5 MedalList5)
    [JsonPropertyName("decorationId")]
    public int? DecorationId { get; set; }

    [JsonPropertyName("medalIndex")]
    public int? MedalIndex { get; set; }

    // bag_item
    [JsonPropertyName("pouch")]
    public string? Pouch { get; set; }

    [JsonPropertyName("itemId")]
    public int? ItemId { get; set; }

    [JsonPropertyName("itemIds")]
    public List<int>? ItemIds { get; set; }

    [JsonPropertyName("rangeStart")]
    public int? RangeStart { get; set; }

    [JsonPropertyName("rangeEnd")]
    public int? RangeEnd { get; set; }

    // shared progress metadata
    [JsonPropertyName("target")]
    public int? Target { get; set; }

    [JsonPropertyName("unit")]
    public string? Unit { get; set; }

    // composite
    [JsonPropertyName("operator")]
    public string? Operator { get; set; }

    [JsonPropertyName("minCount")]
    public int? MinCount { get; set; }

    [JsonPropertyName("rules")]
    public List<CheckRule>? Rules { get; set; }
}
