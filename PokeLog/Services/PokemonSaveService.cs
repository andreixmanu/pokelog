using System.Collections.Concurrent;
using System.IO;
using System.Numerics;
using System.Text.Json;
using PKHeX.Core;
using PokeLog.Engine;
using PokeLog.Models;

namespace PokeLog.Services;

/// <summary>
/// Loads Generation I–V Pokémon save files (.sav / .dsv) via PKHeX.Core
/// and translates them into PokéLog's clean SaveSnapshot and CompletionReport models.
/// </summary>
public sealed class PokemonSaveService
{
    public static readonly IReadOnlyList<string> SupportedGameIds =
    [
        "red",
        "blue",
        "yellow",
        "gold",
        "silver",
        "crystal",
        "ruby",
        "sapphire",
        "emerald",
        "firered",
        "leafgreen",
        "diamond",
        "pearl",
        "platinum",
        "heartgold",
        "soulsilver",
        "black",
        "white",
        "black2",
        "white2",
    ];

    private static readonly BadgeDefinition[] FallbackHgssBadges =
    [
        new() { Name = "Zephyr", Leader = "Falkner", Region = "Johto", ShortCode = "ZEP", BitIndex = 0 },
        new() { Name = "Hive", Leader = "Bugsy", Region = "Johto", ShortCode = "HIV", BitIndex = 1 },
        new() { Name = "Plain", Leader = "Whitney", Region = "Johto", ShortCode = "PLN", BitIndex = 2 },
        new() { Name = "Fog", Leader = "Morty", Region = "Johto", ShortCode = "FOG", BitIndex = 3 },
        new() { Name = "Storm", Leader = "Chuck", Region = "Johto", ShortCode = "STM", BitIndex = 4 },
        new() { Name = "Mineral", Leader = "Jasmine", Region = "Johto", ShortCode = "MIN", BitIndex = 5 },
        new() { Name = "Glacier", Leader = "Pryce", Region = "Johto", ShortCode = "GLC", BitIndex = 6 },
        new() { Name = "Rising", Leader = "Clair", Region = "Johto", ShortCode = "RIS", BitIndex = 7 },
        new() { Name = "Boulder", Leader = "Brock", Region = "Kanto", ShortCode = "BLD", BitIndex = 0, IsSecondary = true },
        new() { Name = "Cascade", Leader = "Misty", Region = "Kanto", ShortCode = "CSC", BitIndex = 1, IsSecondary = true },
        new() { Name = "Thunder", Leader = "Lt. Surge", Region = "Kanto", ShortCode = "THD", BitIndex = 2, IsSecondary = true },
        new() { Name = "Rainbow", Leader = "Erika", Region = "Kanto", ShortCode = "RNB", BitIndex = 3, IsSecondary = true },
        new() { Name = "Soul", Leader = "Janine", Region = "Kanto", ShortCode = "SOL", BitIndex = 4, IsSecondary = true },
        new() { Name = "Marsh", Leader = "Sabrina", Region = "Kanto", ShortCode = "MRH", BitIndex = 5, IsSecondary = true },
        new() { Name = "Volcano", Leader = "Blaine", Region = "Kanto", ShortCode = "VLC", BitIndex = 6, IsSecondary = true },
        new() { Name = "Earth", Leader = "Blue", Region = "Kanto", ShortCode = "ERT", BitIndex = 7, IsSecondary = true },
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly CompletionEvaluator _evaluator = new();
    private readonly ConcurrentDictionary<string, GameManifest> _manifestCache = new(StringComparer.OrdinalIgnoreCase);

    public GameManifest LoadManifest(string gameId = "heartgold")
    {
        string normalized = gameId.Trim().ToLowerInvariant();
        return _manifestCache.GetOrAdd(normalized, static id =>
        {
            string json = ReadManifestJson(id);
            return JsonSerializer.Deserialize<GameManifest>(json, JsonOptions)
                ?? throw new InvalidDataException($"Data/{id}.json could not be deserialized.");
        });
    }

    /// <summary>
    /// Loads a .sav or .dsv file via PKHeX.Core SaveUtil and returns a PKHeX-free SaveAnalysisResult.
    /// Reads using FileShare.ReadWrite so saves held open by an emulator can be inspected safely.
    /// </summary>
    public SaveAnalysisResult LoadSave(string filePath, string? preferredGameId = null)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            throw new FileNotFoundException("The selected save file does not exist.", filePath);

        byte[] data = ReadAllBytesShared(filePath);

        if (!SaveUtil.TryGetSaveFile(data, out SaveFile? sav, filePath) || sav is null)
        {
            string message = TryDescribeIncompleteSave(data)
                ?? "Unrecognized save format. Please select a valid Gen I–V Pokémon (.sav or .dsv) save file.";
            throw new InvalidDataException(message);
        }

        string? gameId = ResolveGameId(sav, filePath);
        if (gameId is null)
        {
            string detected = sav.Version != GameVersion.Invalid ? sav.Version.ToString() : sav.GetType().Name;
            throw new NotSupportedException(
                $"Detected a {detected} save file. PokéLog supports Generation I–V mainline Pokémon saves.");
        }

        // A stored profile copy remembers which paired version it was imported as. Only honor the
        // preference when the save would resolve to it on its own given a matching filename hint.
        if (!string.IsNullOrWhiteSpace(preferredGameId)
            && !string.Equals(preferredGameId, gameId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(ResolveGameId(sav, $"{preferredGameId}.sav"), preferredGameId, StringComparison.OrdinalIgnoreCase))
        {
            gameId = preferredGameId.ToLowerInvariant();
        }

        return AnalyzeSave(sav, gameId, filePath);
    }

    internal SaveAnalysisResult AnalyzeSave(SaveFile sav, string filePath)
    {
        string gameId = ResolveGameId(sav, filePath)
            ?? throw new NotSupportedException($"Unsupported save type: {sav.GetType().Name}");
        return AnalyzeSave(sav, gameId, filePath);
    }

    internal SaveAnalysisResult AnalyzeSave(SaveFile sav, string gameId, string filePath)
    {
        var manifest = LoadManifest(gameId);
        var snapshot = BuildSnapshot(sav, manifest, filePath);
        var report = _evaluator.Evaluate(sav, manifest);

        return new SaveAnalysisResult
        {
            Snapshot = snapshot,
            Report = report,
        };
    }

    public static string? ResolveGameId(SaveFile sav, string? filePath = null) => sav switch
    {
        SAV1 s1 => s1.Version == GameVersion.YW
            ? "yellow"
            : ResolveGen12Pair(s1, filePath, GameVersion.BU, "red", "blue", "blue"),
        SAV2 s2 => s2.Version == GameVersion.C
            ? "crystal"
            : ResolveGen12Pair(s2, filePath, GameVersion.SI, "gold", "silver", "silver"),
        SAV3RS rs => ResolvePairedVersion(rs, filePath, GameVersion.R, GameVersion.S, "ruby", "sapphire", "sapphire"),
        SAV3E => "emerald",
        SAV3FRLG frlg => ResolvePairedVersion(frlg, filePath, GameVersion.FR, GameVersion.LG, "firered", "leafgreen", "leaf"),
        SAV4DP dp => ResolvePairedVersion(dp, filePath, GameVersion.D, GameVersion.P, "diamond", "pearl", "pearl"),
        SAV4Pt => "platinum",
        SAV4HGSS hgss => ResolvePairedVersion(hgss, filePath, GameVersion.HG, GameVersion.SS, "heartgold", "soulsilver", "silver"),
        SAV5BW bw => ResolvePairedVersion(bw, filePath, GameVersion.B, GameVersion.W, "black", "white", "white"),
        SAV5B2W2 b2w2 => ResolvePairedVersion(b2w2, filePath, GameVersion.B2, GameVersion.W2, "black2", "white2", "white"),
        _ => null,
    };

    private static string ResolveGen12Pair(
        SaveFile sav,
        string? filePath,
        GameVersion secondaryVersion,
        string primaryId,
        string secondaryId,
        string secondaryFilenameHint)
    {
        if (sav.Version == secondaryVersion)
            return secondaryId;

        string name = Path.GetFileNameWithoutExtension(filePath ?? string.Empty);
        if (name.Contains(secondaryFilenameHint, StringComparison.OrdinalIgnoreCase))
            return secondaryId;

        return primaryId;
    }

    private static string ResolvePairedVersion(
        SaveFile sav,
        string? filePath,
        GameVersion primaryVersion,
        GameVersion secondaryVersion,
        string primaryId,
        string secondaryId,
        string secondaryFilenameHint)
    {
        if (sav.Version == secondaryVersion)
            return secondaryId;
        if (sav.Version == primaryVersion)
            return primaryId;

        // Paired Gen 3 (R/S, FR/LG) and Gen 4 (D/P) saves omit a cartridge version byte in the save header.
        // Infer version from Pokémon caught by this Trainer (matching TID16 & SID16).
        int primaryVotes = 0;
        int secondaryVotes = 0;
        foreach (var pk in sav.PartyData.Concat(sav.BoxData))
        {
            if (pk.Species == 0 || pk.TID16 != sav.TID16 || pk.SID16 != sav.SID16)
                continue;

            if (pk.Version == primaryVersion)
                primaryVotes++;
            else if (pk.Version == secondaryVersion)
                secondaryVotes++;
        }

        if (secondaryVotes > primaryVotes)
            return secondaryId;
        if (primaryVotes > secondaryVotes)
            return primaryId;

        // Fallback to filename hint (e.g. "Pokemon Pearl Version.sav") when no OT Pokémon exist yet.
        string name = Path.GetFileNameWithoutExtension(filePath ?? string.Empty);
        if (name.Contains(secondaryFilenameHint, StringComparison.OrdinalIgnoreCase))
            return secondaryId;

        return primaryId;
    }

    private static SaveSnapshot BuildSnapshot(SaveFile sav, GameManifest manifest, string filePath)
    {
        var strings = GameInfo.GetStrings("en");
        var speciesNames = strings.specieslist;
        var typeNames = strings.types;
        var itemNames = strings.GetItemStrings(sav.Context, sav.Version);

        var trainer = BuildTrainerProfile(sav, manifest, filePath);
        var pokedex = BuildPokedexProgress(sav, manifest, speciesNames, typeNames);
        var party = BuildParty(sav, speciesNames, itemNames);

        int pcCount = 0;
        foreach (var pk in sav.BoxData)
        {
            if (pk.Species > 0)
                pcCount++;
        }

        var owned = BuildOwnedPokemon(sav);

        var (singlesMax, _, doublesMax, _) = CompletionEvaluator.ReadBattleTowerStreaks(sav);
        int towerBest = Math.Max(singlesMax, doublesMax);

        uint pokeathlonScore = sav is SAV4HGSS hgss ? hgss.Pokeathlon.CalculateGlobalScore() : 0;
        uint pokeathlonPoints = sav is SAV4HGSS hgss2 ? hgss2.Pokeathlon.Points : 0;

        var (h1Label, h1Value, h1Tip, h2Label, h2Value, h2Tip) = BuildHighlightStats(sav, pokedex, singlesMax, doublesMax, towerBest, pokeathlonScore);

        return new SaveSnapshot
        {
            Trainer = trainer,
            Pokedex = pokedex,
            Party = party,
            PcPokemonCount = pcCount,
            OwnedPokemon = owned,
            BattleTowerSinglesMaxStreak = singlesMax,
            BattleTowerDoublesMaxStreak = doublesMax,
            PokeathlonGlobalScore = pokeathlonScore,
            PokeathlonPoints = pokeathlonPoints,
            HighlightStat1Label = h1Label,
            HighlightStat1Value = h1Value,
            HighlightStat1Tooltip = h1Tip,
            HighlightStat2Label = h2Label,
            HighlightStat2Value = h2Value,
            HighlightStat2Tooltip = h2Tip,
        };
    }

    private static (string L1, string V1, string T1, string L2, string V2, string T2) BuildHighlightStats(
        SaveFile sav,
        PokedexProgress pokedex,
        int singlesMax,
        int doublesMax,
        int towerBest,
        uint pokeathlonScore)
    {
        return sav switch
        {
            SAV4HGSS => (
                "Tower Streak",
                $"{towerBest}",
                $"Battle Tower Best Streak — Singles: {singlesMax} · Doubles: {doublesMax}",
                "Pokéathlon",
                $"{pokeathlonScore:N0}",
                "Pokéathlon Global Score (4,500 needed for all Friendship trophies)"),

            SAV4Pt pt => (
                "Tower Streak",
                $"{towerBest}",
                $"Battle Tower Best Streak — Singles: {singlesMax} · Doubles: {doublesMax}",
                "Underground",
                $"{pt.UG_FlagsCaptured} / 50",
                "Sinnoh Underground Secret Base flags captured (50 for Platinum Flag Star)"),

            SAV4DP dp => (
                "Tower Streak",
                $"{towerBest}",
                $"Battle Tower Best Streak — Singles: {singlesMax} · Doubles: {doublesMax}",
                "Underground",
                $"{dp.UG_FlagsCaptured} / 50",
                "Sinnoh Underground Secret Base flags captured (50 for Platinum Flag Star)"),

            SAV3E emerald => (
                "Frontier",
                $"{CompletionEvaluator.CountEmeraldFrontierSymbols(emerald)} / 14",
                $"Battle Frontier Symbols (Gold: {CompletionEvaluator.CountEmeraldFrontierSymbols(emerald, goldOnly: true)}/7 · Tower Best: {towerBest})",
                "Paintings",
                $"{CompletionEvaluator.CountMuseumPaintings(emerald)} / 5",
                "Lilycove Museum Master Contest portraits hung (5 for Star 3)"),

            SAV3RS rs => (
                "Tower Streak",
                $"{towerBest}",
                $"Battle Tower Best Streak: {towerBest} (50 for Star 4 · 100 for Gold Shield)",
                "Paintings",
                $"{CompletionEvaluator.CountMuseumPaintings(rs)} / 5",
                "Lilycove Museum Master Contest portraits hung (5 for Star 3)"),

            SAV3FRLG frlg => (
                "Kanto Dex",
                $"{pokedex.RegionalCaught} / 150",
                "Kanto Pokédex non-Mythical species caught (150 for Star 2)",
                "Mini-Games",
                $"{(frlg.SmallBlock.JoyfulJumpInRow >= 200 ? 1 : 0) + (frlg.SmallBlock.JoyfulBerriesInRow >= 200 ? 1 : 0)} / 2",
                $"Pokémon Jump: {frlg.SmallBlock.JoyfulJumpInRow}/200 · Dodrio Berry Picking: {frlg.SmallBlock.JoyfulBerriesInRow}/200"),

            SAV5B2W2 b2w2 => (
                "Medals",
                $"{CompletionEvaluator.CountB2W2Medals(b2w2)} / 255",
                "Medal Rally medals obtained in the Medal Box (200 for Legend, 255 total)",
                "Join Avenue",
                $"Lv.{b2w2.JoinAvenue.Settings.Rank}",
                $"Join Avenue Rank (Max 100) · Battle Subway Best: {towerBest}"),

            SAV5BW bw => (
                "Subway",
                $"{towerBest}",
                $"Battle Subway Best Streak — Super Single: {singlesMax} · Super Double: {doublesMax}",
                "Musical",
                $"{CompletionEvaluator.CountMusicalProps(bw)} / 100",
                "Pokémon Musical Props collected in Prop Case (100 for Trainer Card Upgrade)"),

            SAV2 sav2 when sav2.Version == GameVersion.C => (
                "Unown Dex",
                $"{CompletionEvaluator.CountUnownForms(sav2)} / 26",
                "Alphabetical Unown forms (A–Z) registered in the Ruins of Alph Unown Dex",
                "Blue Card",
                $"{sav2.BlueCardPoints} / 30",
                "Buena's Password Blue Card points (max 30)"),

            SAV2 sav2 => (
                "Unown Dex",
                $"{CompletionEvaluator.CountUnownForms(sav2)} / 26",
                "Alphabetical Unown forms (A–Z) registered in the Ruins of Alph Unown Dex",
                "Coins",
                $"{sav2.Coin:N0}",
                "Goldenrod / Celadon Game Corner Coin Case balance"),

            SAV1 sav1 when sav1.Version == GameVersion.YW => (
                "Friendship",
                $"{sav1.PikaFriendship} / 255",
                "Starter Pikachu Friendship value (0x271C — 255 max)",
                "Beach Score",
                $"{sav1.PikaBeachScore:N0}",
                "Pikachu's Beach Surfing minigame high score (Route 19)"),

            SAV1 sav1 => (
                "Hall of Fame",
                $"{sav1.HallOfFameCount}",
                "Indigo Plateau Hall of Fame clear count",
                "Coins",
                $"{sav1.Coin:N0}",
                "Celadon Game Corner Coin Case balance"),

            _ => (
                "Tower Streak",
                $"{towerBest}",
                string.Empty,
                "PC Boxes",
                "0",
                string.Empty),
        };
    }

    private static TrainerProfile BuildTrainerProfile(SaveFile sav, GameManifest manifest, string filePath)
    {
        var badgeDefs = manifest.Badges.Count > 0 ? manifest.Badges : [.. FallbackHgssBadges];

        byte primaryMask = sav switch
        {
            SAV5 sav5 => (byte)(sav5.Misc.Badges & 0xFF),
            SAV4 sav4 => sav4.Badges,
            SAV3 sav3 => (byte)(sav3.Badges & 0xFF),
            SAV2 sav2 => (byte)(sav2.Badges & 0xFF),
            SAV1 sav1 => (byte)(sav1.Badges & 0xFF),
            _ => 0,
        };
        byte secondaryMask = sav switch
        {
            SAV4HGSS hgss => (byte)hgss.Badges16,
            SAV2 sav2 => (byte)((sav2.Badges >> 8) & 0xFF),
            _ => 0,
        };

        var badges = badgeDefs.Select(def => new BadgeStatus
        {
            Name = def.Name,
            Leader = def.Leader,
            Region = def.Region,
            ShortCode = def.ShortCode,
            BitIndex = def.BitIndex,
            IsSecondary = def.IsSecondary,
            IsEarned = def.IsSecondary
                ? ((secondaryMask >> def.BitIndex) & 1) != 0
                : ((primaryMask >> def.BitIndex) & 1) != 0,
        }).ToList();

        string versionName = manifest.GameId switch
        {
            "red" => "Red",
            "blue" => "Blue",
            "yellow" => "Yellow",
            "gold" => "Gold",
            "silver" => "Silver",
            "crystal" => "Crystal",
            "ruby" => "Ruby",
            "sapphire" => "Sapphire",
            "emerald" => "Emerald",
            "firered" => "FireRed",
            "leafgreen" => "LeafGreen",
            "diamond" => "Diamond",
            "pearl" => "Pearl",
            "platinum" => "Platinum",
            "heartgold" => "HeartGold",
            "soulsilver" => "SoulSilver",
            "black" => "Black",
            "white" => "White",
            "black2" => "Black 2",
            "white2" => "White 2",
            _ => manifest.Title,
        };

        string rivalName = sav switch
        {
            SAV5B2W2 b2w2 => b2w2.RivalName ?? string.Empty,
            SAV4 sav4 => sav4.RivalName ?? string.Empty,
            SAV3FRLG frlg => frlg.RivalName ?? string.Empty,
            SAV2 sav2 => sav2.RivalName ?? string.Empty,
            SAV1 sav1 => sav1.RivalName ?? string.Empty,
            _ => string.Empty,
        };

        int bp = sav switch
        {
            SAV4 sav4 => sav4.BP,
            SAV3E e => e.SmallBlock.BP,
            _ => 0,
        };

        uint coins = sav switch
        {
            SAV4 sav4 => sav4.Coin,
            SAV3 sav3 => sav3.Coin,
            SAV2 sav2 => sav2.Coin,
            SAV1 sav1 => sav1.Coin,
            _ => 0,
        };

        bool hasNationalDex = sav switch
        {
            SAV5 sav5 => sav5.Zukan.IsNationalDexUnlocked,
            SAV4 sav4 => sav4.NationalDex,
            SAV3 sav3 => sav3.NationalDex,
            SAV2 => true,
            SAV1 => true,
            _ => false,
        };

        bool isGameClear = sav switch
        {
            SAV5 sav5 => sav5.EventWork.GetEventFlag(2400) || sav5.AdventureInfo.SecondsToFame > 0,
            SAV4 sav4 => sav4.GameClear,
            SAV3 sav3 => sav3.GetRecord((int)RecID3RuSa.ENTERED_HOF) > 0,
            SAV2 sav2 => sav2.GetEventFlag(68),
            SAV1 sav1 => sav1.HallOfFameCount > 0,
            _ => false,
        };

        return new TrainerProfile
        {
            Name = string.IsNullOrWhiteSpace(sav.OT) ? "Trainer" : sav.OT,
            TrainerId = sav.TID16,
            SecretId = sav.SID16,
            GameId = manifest.GameId,
            Generation = manifest.Generation,
            MaxTrainerCardStars = manifest.MaxTrainerCardStars,
            GameVersionName = versionName,
            IsHeartGold = manifest.GameId == "heartgold",
            IsMale = sav.Gender == 0,
            RivalName = rivalName,
            PlayedHours = sav.PlayedHours,
            PlayedMinutes = sav.PlayedMinutes,
            PlayedSeconds = sav.PlayedSeconds,
            Money = sav.Money,
            BattlePoints = bp,
            Coins = coins,
            HasNationalDex = hasNationalDex,
            IsGameClear = isGameClear,
            FilePath = filePath,
            FileName = Path.GetFileName(filePath),
            Badges = badges,
        };
    }

    private static PokedexProgress BuildPokedexProgress(
        SaveFile sav,
        GameManifest manifest,
        string[] speciesNames,
        string[] typeNames)
    {
        int maxSpecies = manifest.MaxSpeciesId;
        var mythicals = manifest.MythicalSpeciesIds.ToHashSet();
        var johtoExtras = manifest.JohtoDexExtraSpeciesIds.ToHashSet();
        var regionalSet = CompletionEvaluator.BuildRegionalSpeciesSet(manifest, johtoExtras);
        var personal = sav.Personal;

        var entries = new List<DexEntry>(maxSpecies);
        int nationalCaught = 0;
        int nationalSeen = 0;
        int officialNationalCaught = 0;
        int regionalCaught = 0;
        int regionalSeen = 0;
        int johto256Caught = 0;
        int johto254Caught = 0;

        for (ushort species = 1; species <= maxSpecies; species++)
        {
            bool caught = sav.GetCaught(species);
            bool seen = sav.GetSeen(species) || caught;
            bool isMythical = mythicals.Contains(species);
            bool isRegional = regionalSet.Contains(species);
            bool isJohto = species <= 251 || johtoExtras.Contains(species);

            if (caught)
            {
                nationalCaught++;
                if (!isMythical) officialNationalCaught++;
                if (isRegional && !isMythical) regionalCaught++;
                if (isJohto)
                {
                    johto256Caught++;
                    if (species is not (151 or 251))
                        johto254Caught++;
                }
            }

            if (seen)
            {
                nationalSeen++;
                if (isRegional) regionalSeen++;
            }

            var info = personal.GetFormEntry(species, 0);
            string type1 = info.Type1 < typeNames.Length ? typeNames[info.Type1] : "Normal";
            string? type2 = info.Type2 != info.Type1 && info.Type2 < typeNames.Length ? typeNames[info.Type2] : null;

            entries.Add(new DexEntry
            {
                SpeciesId = species,
                Name = species < speciesNames.Length ? speciesNames[species] : $"Species #{species}",
                Status = caught ? DexEntryStatus.Caught : seen ? DexEntryStatus.SeenOnly : DexEntryStatus.Missing,
                IsSeen = seen,
                IsCaught = caught,
                IsRegional = isRegional,
                IsJohto = isRegional,
                IsMythical = isMythical,
                RegionalName = manifest.RegionalDexName,
                Type1 = type1,
                Type2 = type2,
            });
        }

        // For HG/SS Johto (256), RegionalCaught includes Mew/Celebi; otherwise non-mythical count.
        int regionalCaughtDisplay = manifest.RegionalDexName == "Johto" && manifest.RegionalDexTarget == 256
            ? johto256Caught
            : regionalCaught;

        return new PokedexProgress
        {
            Entries = entries,
            MaxSpeciesId = maxSpecies,
            RegionalDexName = manifest.RegionalDexName,
            RegionalCaught = regionalCaughtDisplay,
            RegionalSeen = regionalSeen,
            RegionalTotal = manifest.RegionalDexTarget,
            NationalCaught = nationalCaught,
            NationalSeen = nationalSeen,
            Official484Caught = officialNationalCaught,
            Official484Total = manifest.OfficialNationalTarget > 0
                ? manifest.OfficialNationalTarget
                : maxSpecies - mythicals.Count,
            Johto256Caught = johto256Caught,
            Johto254Caught = johto254Caught,
            SupportsUnownForms = manifest.SupportsUnownForms,
            UnownFormsCaught = manifest.SupportsUnownForms ? CompletionEvaluator.CountUnownForms(sav) : 0,
        };
    }

    private static List<PartyMember> BuildParty(SaveFile sav, string[] speciesNames, string[] itemNames)
    {
        var members = new List<PartyMember>(6);
        var party = sav.PartyData;

        for (int i = 0; i < party.Count; i++)
        {
            var pk = party[i];
            if (pk.Species == 0)
                continue;

            int leafCount = 0;
            bool hasCrown = false;
            if (sav is SAV4HGSS && pk is PK4 pk4)
            {
                int rawLeaf = pk4.ShinyLeaf;
                hasCrown = (rawLeaf & 0x20) != 0;
                leafCount = hasCrown ? 5 : BitOperations.PopCount((uint)(rawLeaf & 0x1F));
            }

            string speciesName = pk.Species < speciesNames.Length ? speciesNames[pk.Species] : $"#{pk.Species:D3}";
            string heldItem = pk.HeldItem > 0 && pk.HeldItem < itemNames.Length
                ? itemNames[pk.HeldItem]
                : "No Item";

            members.Add(new PartyMember
            {
                Slot = i + 1,
                SpeciesId = pk.Species,
                SpeciesName = pk.IsEgg ? "Egg" : speciesName,
                Nickname = pk.Nickname ?? string.Empty,
                IsNicknamed = pk.IsNicknamed,
                Level = pk.CurrentLevel,
                IsShiny = pk.IsShiny,
                IsEgg = pk.IsEgg,
                IsPokerusActive = pk.IsPokerusInfected && !pk.IsPokerusCured,
                IsPokerusCured = pk.IsPokerusCured,
                HeldItemName = heldItem,
                ShinyLeafCount = leafCount,
                HasLeafCrown = hasCrown,
            });
        }

        return members;
    }

    private static List<OwnedPokemon> BuildOwnedPokemon(SaveFile sav)
    {
        var owned = new List<OwnedPokemon>();

        foreach (var pk in sav.PartyData)
            AddOwned(owned, pk, box: 0, sav.MaxSpeciesID);

        int slotsPerBox = Math.Max(1, sav.BoxSlotCount);
        var boxData = sav.BoxData;
        for (int i = 0; i < boxData.Count; i++)
            AddOwned(owned, boxData[i], box: (i / slotsPerBox) + 1, sav.MaxSpeciesID);

        return owned;
    }

    private static void AddOwned(List<OwnedPokemon> owned, PKM pk, int box, int maxSpecies)
    {
        if (pk.Species == 0 || pk.Species > maxSpecies || pk.IsEgg)
            return;

        owned.Add(new OwnedPokemon
        {
            SpeciesId = pk.Species,
            Nickname = pk.Nickname ?? string.Empty,
            IsNicknamed = pk.IsNicknamed,
            Level = pk.CurrentLevel,
            IsShiny = pk.IsShiny,
            Box = box,
        });
    }

    private static string ReadManifestJson(string gameId)
    {
        string fileName = $"{gameId}.json";
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "Data", fileName),
            Path.Combine(Directory.GetCurrentDirectory(), "Data", fileName),
        ];

        string? onDisk = candidates.FirstOrDefault(File.Exists);
        if (onDisk is not null)
            return File.ReadAllText(onDisk);

        string resourceName = $"PokeLog.Data.{fileName}";
        using Stream? stream = typeof(PokemonSaveService).Assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
            throw new FileNotFoundException($"Could not locate Data/{fileName} manifest on disk or in embedded resources.");

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static string? TryDescribeIncompleteSave(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0)
            return "The selected save file is empty (0 bytes).";

        if (data.Length >= 0x8000 && IsAllFilledWith(data, 0x00, 0xFF))
            return "The selected save file is completely blank (no in-game save has been written yet). Save your game in-game at least once and try again.";

        // Standard 512 KB DS save (.sav) or DeSmuME save (.dsv = 512 KB + 122-byte footer).
        if (data.Length is 0x80000 or 0x8007A)
        {
            byte versionByte = data[0x1941F];
            string? gen5Game = versionByte switch
            {
                (byte)GameVersion.W => "Pokémon White",
                (byte)GameVersion.B => "Pokémon Black",
                (byte)GameVersion.W2 => "Pokémon White 2",
                (byte)GameVersion.B2 => "Pokémon Black 2",
                _ => null,
            };

            if (gen5Game is not null)
            {
                int checksumBlockOffset = versionByte is (byte)GameVersion.B2 or (byte)GameVersion.W2
                    ? 0x25F00
                    : 0x23F00;
                int checksumBlockLength = versionByte is (byte)GameVersion.B2 or (byte)GameVersion.W2
                    ? 0x94
                    : 0x8C;

                if (IsAllFilledWith(data.Slice(checksumBlockOffset, checksumBlockLength), 0x00, 0xFF))
                {
                    return $"This {gen5Game} save file is empty or incomplete (no in-game save has been written yet — its Pokédex and checksum blocks are unwritten). Open the game, save in-game at least once, and try loading the file again.";
                }
            }
        }

        return null;
    }

    private static bool IsAllFilledWith(ReadOnlySpan<byte> span, byte a, byte b)
    {
        foreach (byte value in span)
        {
            if (value != a && value != b)
                return false;
        }

        return true;
    }

    private static byte[] ReadAllBytesShared(string filePath)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var ms = new MemoryStream((int)Math.Min(fs.Length, int.MaxValue));
        fs.CopyTo(ms);
        return ms.ToArray();
    }
}
