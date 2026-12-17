namespace PokeLog.Models;

/// <summary>
/// Clean, PKHeX-free snapshot of a loaded Pokémon HeartGold/SoulSilver save file.
/// </summary>
public sealed class SaveSnapshot
{
    public required TrainerProfile Trainer { get; init; }
    public required PokedexProgress Pokedex { get; init; }
    public required IReadOnlyList<PartyMember> Party { get; init; }
    public int PcPokemonCount { get; init; }
    public int BattleTowerSinglesMaxStreak { get; init; }
    public int BattleTowerDoublesMaxStreak { get; init; }
    public uint PokeathlonGlobalScore { get; init; }
    public uint PokeathlonPoints { get; init; }
}

/// <summary>
/// High-level Trainer Card data displayed in the persistent header.
/// </summary>
public sealed class TrainerProfile
{
    public required string Name { get; init; }
    public ushort TrainerId { get; init; }
    public ushort SecretId { get; init; }
    public string FormattedTrainerId => TrainerId.ToString("D5");

    public required string GameVersionName { get; init; }
    public bool IsHeartGold { get; init; }
    public bool IsMale { get; init; }
    public string RivalName { get; init; } = string.Empty;

    public int PlayedHours { get; init; }
    public int PlayedMinutes { get; init; }
    public int PlayedSeconds { get; init; }
    public string PlaytimeDisplay => $"{PlayedHours}:{PlayedMinutes:D2}";

    public uint Money { get; init; }
    public string MoneyDisplay => $"₽{Money:N0}";

    public int BattlePoints { get; init; }
    public uint Coins { get; init; }

    public bool HasNationalDex { get; init; }
    public bool IsGameClear { get; init; }

    public required string FilePath { get; init; }
    public required string FileName { get; init; }

    public required IReadOnlyList<BadgeStatus> Badges { get; init; }
    public IReadOnlyList<BadgeStatus> JohtoBadges => Badges.Where(b => b.Region == "Johto").ToList();
    public IReadOnlyList<BadgeStatus> KantoBadges => Badges.Where(b => b.Region == "Kanto").ToList();

    public int JohtoBadgeCount => Badges.Count(b => b.Region == "Johto" && b.IsEarned);
    public int KantoBadgeCount => Badges.Count(b => b.Region == "Kanto" && b.IsEarned);
    public int TotalBadgeCount => Badges.Count(b => b.IsEarned);
}

/// <summary>
/// Individual Gym Badge state for the Trainer Card badge strip.
/// </summary>
public sealed class BadgeStatus
{
    public required string Name { get; init; }
    public required string Leader { get; init; }
    public required string Region { get; init; }
    public required string ShortCode { get; init; }
    public int BitIndex { get; init; }
    public bool IsEarned { get; init; }
    public bool IsKanto => Region == "Kanto";
    public string BadgeSpriteUri => $"pack://application:,,,/Assets/Sprites/badges/{Name.ToLowerInvariant()}.png";
    public double BadgeOpacity => IsEarned ? 1.0 : 0.18;
    public string TooltipText => $"{Name} Badge — {Leader} ({Region}) · {(IsEarned ? "Earned" : "Not Earned")}";
}

/// <summary>
/// Pokédex registration state for a species.
/// </summary>
public enum DexEntryStatus
{
    Missing = 0,
    SeenOnly = 1,
    Caught = 2,
}

/// <summary>
/// Single National Pokédex entry (#001–#493).
/// </summary>
public sealed class DexEntry
{
    public int SpeciesId { get; init; }
    public string DexNumberDisplay => $"#{SpeciesId:D3}";
    public required string Name { get; init; }
    public DexEntryStatus Status { get; init; }
    public bool IsSeen { get; init; }
    public bool IsCaught { get; init; }
    public bool IsJohto { get; init; }
    public bool IsMythical { get; init; }
    public bool IsRequiredForOfficial484 => !IsMythical;
    public required string Type1 { get; init; }
    public string? Type2 { get; init; }

    public string TypeDisplay => string.IsNullOrEmpty(Type2) || Type2 == Type1 ? Type1 : $"{Type1} / {Type2}";

    public string IconSpriteUri => SpeciesId is >= 1 and <= 493
        ? $"pack://application:,,,/Assets/Sprites/regular/{SpeciesId:D3}.png"
        : "pack://application:,,,/Assets/Sprites/egg.png";

    public string IconShinySpriteUri => SpeciesId is >= 1 and <= 493
        ? $"pack://application:,,,/Assets/Sprites/shiny/{SpeciesId:D3}.png"
        : "pack://application:,,,/Assets/Sprites/egg.png";

    public string BattleSpriteUri => SpeciesId is >= 1 and <= 493
        ? $"pack://application:,,,/Assets/Sprites/battle/regular/{SpeciesId:D3}.png"
        : "pack://application:,,,/Assets/Sprites/egg.png";

    public string BattleShinySpriteUri => SpeciesId is >= 1 and <= 493
        ? $"pack://application:,,,/Assets/Sprites/battle/shiny/{SpeciesId:D3}.png"
        : "pack://application:,,,/Assets/Sprites/egg.png";

    public bool IsSeenOnly => Status == DexEntryStatus.SeenOnly;
    public bool IsMissing => Status == DexEntryStatus.Missing;

    public string TooltipText =>
        $"{DexNumberDisplay} {Name} · {TypeDisplay} · {StatusLabel}" +
        (IsMythical ? " · Mythical (493 only)" : IsJohto ? " · Johto" : string.Empty);

    public string StatusLabel => Status switch
    {
        DexEntryStatus.Caught => "Caught",
        DexEntryStatus.SeenOnly => "Seen",
        _ => "Missing",
    };
}

/// <summary>
/// Aggregate Pokédex statistics and full 493-entry catalog.
/// </summary>
public sealed class PokedexProgress
{
    public required IReadOnlyList<DexEntry> Entries { get; init; }
    public int NationalCaught { get; init; }
    public int NationalSeen { get; init; }
    public int Official484Caught { get; init; }
    public int Official484Total { get; init; } = 484;
    public int Johto256Caught { get; init; }
    public int Johto254Caught { get; init; }
    public int UnownFormsCaught { get; init; }
}

/// <summary>
/// Summary of an active party Pokémon (decrypted PK4 mapped to clean model).
/// </summary>
public sealed class PartyMember
{
    public int Slot { get; init; }
    public int SpeciesId { get; init; }
    public string DexNumberDisplay => $"#{SpeciesId:D3}";
    public required string SpeciesName { get; init; }
    public required string Nickname { get; init; }
    public bool IsNicknamed { get; init; }
    public string DisplayName => IsNicknamed && !string.IsNullOrWhiteSpace(Nickname) ? Nickname : SpeciesName;
    public string SubtitleName => IsNicknamed && !string.Equals(Nickname, SpeciesName, StringComparison.OrdinalIgnoreCase)
        ? SpeciesName
        : DexNumberDisplay;

    public int Level { get; init; }
    public string LevelDisplay => IsEgg ? "EGG" : $"Lv.{Level}";
    public bool IsShiny { get; init; }
    public bool IsEgg { get; init; }
    public string HeldItemName { get; init; } = string.Empty;
    public bool HasHeldItem => !string.IsNullOrWhiteSpace(HeldItemName) && !string.Equals(HeldItemName, "No Item", StringComparison.OrdinalIgnoreCase);
    public int ShinyLeafCount { get; init; }
    public bool HasLeafCrown { get; init; }

    public string IconSpriteUri => IsEgg
        ? "pack://application:,,,/Assets/Sprites/egg.png"
        : SpeciesId is >= 1 and <= 493
            ? $"pack://application:,,,/Assets/Sprites/{(IsShiny ? "shiny" : "regular")}/{SpeciesId:D3}.png"
            : "pack://application:,,,/Assets/Sprites/egg.png";

    public string BattleSpriteUri => IsEgg
        ? "pack://application:,,,/Assets/Sprites/egg.png"
        : SpeciesId is >= 1 and <= 493
            ? $"pack://application:,,,/Assets/Sprites/battle/{(IsShiny ? "shiny" : "regular")}/{SpeciesId:D3}.png"
            : "pack://application:,,,/Assets/Sprites/egg.png";

    public string ShinyLeafDisplay =>
        HasLeafCrown ? "Leaf Crown (5/5)" :
        ShinyLeafCount > 0 ? $"{ShinyLeafCount}/5 Shiny Leaves" :
        string.Empty;

    public bool HasAnyShinyLeaves => HasLeafCrown || ShinyLeafCount > 0;
    public bool HasShinyLeavesOnly => !HasLeafCrown && ShinyLeafCount > 0;

    public string TooltipText =>
        $"{DisplayName} ({SpeciesName} {DexNumberDisplay}) · {LevelDisplay}" +
        (HasHeldItem ? $" · @ {HeldItemName}" : string.Empty) +
        (IsShiny ? " · Shiny" : string.Empty) +
        (HasAnyShinyLeaves ? $" · {ShinyLeafDisplay}" : string.Empty);
}

/// <summary>
/// Combined output returned by HeartGoldSaveService when loading a save file.
/// </summary>
public sealed class SaveAnalysisResult
{
    public required SaveSnapshot Snapshot { get; init; }
    public required CompletionReport Report { get; init; }
}
