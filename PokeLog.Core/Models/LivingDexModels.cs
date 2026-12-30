namespace PokeLog.Models;

/// <summary>
/// A single Pokémon physically stored in a save (party or PC box).
/// </summary>
public sealed class OwnedPokemon
{
    public int SpeciesId { get; init; }
    public string Nickname { get; init; } = string.Empty;
    public bool IsNicknamed { get; init; }
    public int Level { get; init; }
    public bool IsShiny { get; init; }
    public bool IsHomeOrigin { get; init; }
    public string MetLocation { get; init; } = string.Empty;
    public string OriginGame { get; init; } = string.Empty;
    public string BallName { get; init; } = string.Empty;
    public string Nature { get; init; } = string.Empty;
    public string Ability { get; init; } = string.Empty;
    public IReadOnlyList<string> Ribbons { get; init; } = [];
    public string HeldItem { get; init; } = string.Empty;
    public bool HasPokerus { get; init; }
    public IReadOnlyList<string> Moves { get; init; } = [];

    public int IvHp { get; init; }
    public int IvAtk { get; init; }
    public int IvDef { get; init; }
    public int IvSpA { get; init; }
    public int IvSpD { get; init; }
    public int IvSpe { get; init; }

    public int EvHp { get; init; }
    public int EvAtk { get; init; }
    public int EvDef { get; init; }
    public int EvSpA { get; init; }
    public int EvSpD { get; init; }
    public int EvSpe { get; init; }

    /// <summary>0 = party, otherwise 1-based PC box number.</summary>
    public int Box { get; init; }
    /// <summary>0-based slot index within the party or PC box.</summary>
    public int Slot { get; init; }

    public bool IsInParty => Box == 0;
    public string LocationDisplay => IsInParty ? "Party" : $"Box {Box}";
    public string LevelDisplay => $"Lv.{Level}";
    public int IvTotal => IvHp + IvAtk + IvDef + IvSpA + IvSpD + IvSpe;
    public int EvTotal => EvHp + EvAtk + EvDef + EvSpA + EvSpD + EvSpe;
    public string MovesDisplay => Moves.Count > 0 ? string.Join(" · ", Moves) : "—";
    public bool HasAbility => !string.IsNullOrWhiteSpace(Ability);
    public bool HasNature => !string.IsNullOrWhiteSpace(Nature);
    public bool HasHeldItem => !string.IsNullOrWhiteSpace(HeldItem);

    public string Summary =>
        $"{LocationDisplay} · {LevelDisplay}" +
        (IsNicknamed && !string.IsNullOrWhiteSpace(Nickname) ? $" · \"{Nickname}\"" : string.Empty) +
        (IsShiny ? " · Shiny" : string.Empty) +
        (IsHomeOrigin ? " · Home" : string.Empty);
}

/// <summary>
/// How a single profile save contributes to a Living Dex species.
/// </summary>
public sealed class LivingDexSource
{
    public required string GameId { get; init; }
    public required string GameName { get; init; }
    public string TrainerName { get; init; } = string.Empty;
    public DexEntryStatus Status { get; init; }
    public IReadOnlyList<OwnedPokemon> Specimens { get; init; } = [];

    public string GameLogoUri => $"logos/{GameId.ToLowerInvariant()}.png";
    public bool IsCaught => Status == DexEntryStatus.Caught;
    public bool IsSeenOnly => Status == DexEntryStatus.SeenOnly;
    public bool HasSpecimens => Specimens.Count > 0;
    public bool HasShinySpecimen => Specimens.Any(s => s.IsShiny);

    public string StatusLabel => Status switch
    {
        DexEntryStatus.Caught => "Caught",
        DexEntryStatus.SeenOnly => "Seen",
        _ => "Missing",
    };

    public string SpecimenSummary => Specimens.Count switch
    {
        0 => IsCaught ? "Registered, not currently stored" : "Seen only",
        1 => "1 stored",
        _ => $"{Specimens.Count} stored",
    };
}

/// <summary>
/// Cross-save Living Dex state for one species.
/// </summary>
public sealed class LivingDexEntry
{
    public int SpeciesId { get; init; }
    public required string Name { get; init; }
    public required string Type1 { get; init; }
    public string? Type2 { get; init; }
    public int Generation { get; init; }
    public DexEntryStatus Status { get; init; }
    public IReadOnlyList<LivingDexSource> Sources { get; init; } = [];

    public string DexNumberDisplay => $"#{SpeciesId:D3}";
    public string TypeDisplay => string.IsNullOrEmpty(Type2) || Type2 == Type1 ? Type1 : $"{Type1} / {Type2}";

    public bool IsCaught => Status == DexEntryStatus.Caught;
    public bool IsSeenOnly => Status == DexEntryStatus.SeenOnly;
    public bool IsMissing => Status == DexEntryStatus.Missing;

    public int OwnedCount => Sources.Sum(s => s.Specimens.Count);
    public bool IsOwned => OwnedCount > 0;
    public bool HasShiny => Sources.Any(s => s.HasShinySpecimen);
    public bool HasHomeOrigin => Sources.Any(s => s.Specimens.Any(p => p.IsHomeOrigin));
    public bool IsCaughtNonOrigin => IsCaught && !HasHomeOrigin;
    public int CaughtInSaves => Sources.Count(s => s.IsCaught);

    public string StatusLabel => Status switch
    {
        DexEntryStatus.Caught => "Caught",
        DexEntryStatus.SeenOnly => "Seen",
        _ => "Missing",
    };

    public string IconSpriteUri => $"regular/{SpeciesId:D3}.png";
    public string BattleSpriteUri => $"battle/regular/{SpeciesId:D3}.png";
    public string BattleShinySpriteUri => $"battle/shiny/{SpeciesId:D3}.png";

    public string TooltipText =>
        $"{DexNumberDisplay} {Name} · {TypeDisplay} · {StatusLabel}" +
        (Sources.Count > 0 ? $" · {Sources.Count} save(s)" : string.Empty);

    public string BulbapediaUrl => BuildBulbapediaUrl(Name);

    public static string BuildBulbapediaUrl(string speciesName)
    {
        string normalized = speciesName.Trim()
            .Replace('\u2019', '\'')
            .Replace(' ', '_');
        return $"https://bulbapedia.bulbagarden.net/wiki/{Uri.EscapeDataString(normalized)}_(Pok%C3%A9mon)";
    }
}

/// <summary>
/// Aggregated Living Dex (#001–#721) across every save stored in a profile.
/// </summary>
public sealed class LivingDexReport
{
    public const int NationalTotal = 1025;

    public required IReadOnlyList<LivingDexEntry> Entries { get; init; }
    public int SaveCount { get; init; }

    public int CaughtCount => Entries.Count(e => e.IsCaught);
    public int SeenOnlyCount => Entries.Count(e => e.IsSeenOnly);
    public int SeenCount => Entries.Count(e => !e.IsMissing);
    public int MissingCount => Entries.Count(e => e.IsMissing);
    public int OwnedCount => Entries.Count(e => e.IsOwned);
    public int Total => Entries.Count;

    public double CaughtPercent => Total == 0 ? 0.0 : (double)CaughtCount / Total * 100.0;

    public static LivingDexReport Empty { get; } = new() { Entries = [], SaveCount = 0 };
}

public sealed record CatchGuideInfo(
    IReadOnlyList<string> ProfileGames,
    bool IsVersionExclusive,
    bool IsTradeEvolution)
{
    public string ProfileGamesDisplay => ProfileGames.Count > 0
        ? string.Join("\n", ProfileGames)
        : "Not obtainable in your current profile saves.";
}

public sealed record ShinyShowcaseEntry(
    int SpeciesId,
    string SpeciesName,
    string Nickname,
    bool IsNicknamed,
    int Level,
    int Box,
    string SaveGameName,
    string SaveTrainerName,
    string OriginGame,
    string MetLocation,
    string BallName,
    string Nature,
    IReadOnlyList<string> Ribbons)
{
    public string DisplayName => IsNicknamed && !string.IsNullOrWhiteSpace(Nickname) ? Nickname : SpeciesName;
    public string DexNumberDisplay => $"#{SpeciesId:D3}";
    public string ShinySpriteUri => $"battle/shiny/{SpeciesId:D3}.png";
    public string LocationSummary => $"{(Box == 0 ? "Party" : $"Box {Box}")} · Lv.{Level}";
    public string StoredInDisplay => $"{SaveGameName} · {SaveTrainerName}";
    public string OriginDisplay => string.IsNullOrWhiteSpace(OriginGame) ? "Unknown" : OriginGame;
    public string MetLocationDisplay => string.IsNullOrWhiteSpace(MetLocation) ? "Unknown" : MetLocation;
    public string RibbonsDisplay => Ribbons.Count > 0 ? string.Join(", ", Ribbons) : "None";
}

public sealed record BoxSearchItem(
    int SpeciesId,
    string SpeciesName,
    string Nickname,
    bool IsNicknamed,
    int Level,
    int Box,
    int Slot,
    bool IsShiny,
    bool HasPokerus,
    string HeldItem,
    IReadOnlyList<string> Moves,
    string SaveGameName,
    string SaveTrainerName)
{
    public string Ability { get; init; } = string.Empty;
    public string Nature { get; init; } = string.Empty;
    public int IvHp { get; init; }
    public int IvAtk { get; init; }
    public int IvDef { get; init; }
    public int IvSpA { get; init; }
    public int IvSpD { get; init; }
    public int IvSpe { get; init; }
    public int EvHp { get; init; }
    public int EvAtk { get; init; }
    public int EvDef { get; init; }
    public int EvSpA { get; init; }
    public int EvSpD { get; init; }
    public int EvSpe { get; init; }

    public int IvTotal => IvHp + IvAtk + IvDef + IvSpA + IvSpD + IvSpe;
    public int EvTotal => EvHp + EvAtk + EvDef + EvSpA + EvSpD + EvSpe;
    public string InspectorSpriteUri => $"battle/{(IsShiny ? "shiny" : "regular")}/{SpeciesId:D3}.png";
    public string InspectorSubtitle
    {
        get
        {
            var parts = new List<string>(3);
            if (!string.IsNullOrWhiteSpace(Ability)) parts.Add(Ability);
            if (!string.IsNullOrWhiteSpace(Nature)) parts.Add(Nature);
            if (!string.IsNullOrWhiteSpace(HeldItem)) parts.Add(HeldItem);
            return parts.Count > 0 ? string.Join(" · ", parts) : $"{SaveGameName} · {SaveTrainerName}";
        }
    }

    public string DisplayName => IsNicknamed && !string.IsNullOrWhiteSpace(Nickname) ? Nickname : SpeciesName;
    public string DexNumberDisplay => $"#{SpeciesId:D3}";
    public string SpriteUri => $"{(IsShiny ? "shiny" : "regular")}/{SpeciesId:D3}.png";
    public string LocationSummary => $"{(Box == 0 ? "Party" : $"Box {Box}")} · Lv.{Level}";
    public string StoredInDisplay => $"{SaveGameName} · {SaveTrainerName}";
    public bool HasHeldItem => !string.IsNullOrWhiteSpace(HeldItem);
    public string MovesDisplay => Moves.Count > 0 ? string.Join(", ", Moves) : "—";
    public string TooltipText =>
        $"{DexNumberDisplay} {DisplayName} · Lv.{Level}" +
        (HasHeldItem ? $" · @ {HeldItem}" : "") +
        (IsShiny ? " · Shiny" : "") +
        (HasPokerus ? " · Pokérus" : "") +
        (Moves.Count > 0 ? $"\nMoves: {MovesDisplay}" : "");
}

public sealed record BoxInfo(int Index, string Name, int WallpaperId, int SlotCount);

public sealed record BoxSlotView(int SlotIndex, BoxSearchItem? Pokemon)
{
    public bool IsOccupied => Pokemon is not null;
}
