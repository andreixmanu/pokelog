using System.Collections.Concurrent;
using System.IO;
using System.Numerics;
using System.Text.Json;
using PKHeX.Core;
using PokeLog.Engine;
using PokeLog.Models;

namespace PokeLog.Services;

/// <summary>
/// Loads Generation I–VI Pokémon save files (.sav, .dsv, or 3DS main) via PKHeX.Core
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
        "x",
        "y",
        "omegaruby",
        "alphasapphire",
        "sun",
        "moon",
        "ultrasun",
        "ultramoon",
        "sword",
        "shield",
        "brilliantdiamond",
        "shiningpearl",
        "legendsarceus",
        "scarlet",
        "violet",
        "legendsza",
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
    /// Loads a .sav, .dsv, or 3DS main save file via PKHeX.Core SaveUtil and returns a PKHeX-free SaveAnalysisResult.
    /// Reads using FileShare.ReadWrite so saves held open by an emulator can be inspected safely.
    /// </summary>
    public SaveAnalysisResult LoadSave(string filePath, string? preferredGameId = null)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            throw new FileNotFoundException("The selected save file does not exist.", filePath);

        byte[] data = ReadAllBytesShared(filePath);
        return LoadSaveBytes(data, filePath, preferredGameId);
    }

    /// <summary>
    /// Analyzes raw save bytes (e.g. read from an Android Storage Access Framework content:// stream).
    /// </summary>
    public SaveAnalysisResult LoadSaveBytes(byte[] data, string fileName, string? preferredGameId = null)
    {
        if (data is null || data.Length == 0)
            throw new InvalidDataException("The selected save file is empty.");

        string safeName = string.IsNullOrWhiteSpace(fileName) ? "save.sav" : fileName;

        if (!SaveUtil.TryGetSaveFile(data, out SaveFile? sav, safeName) || sav is null)
        {
            string message = TryDescribeIncompleteSave(data)
                ?? "Unrecognized save format. Please select a valid Gen I–IX Pokémon (.sav, .dsv, or Switch/3DS main) save file.";
            throw new InvalidDataException(message);
        }

        string? gameId = ResolveGameId(sav, safeName);
        if (gameId is null)
        {
            string detected = sav.Version != GameVersion.Invalid ? sav.Version.ToString() : sav.GetType().Name;
            throw new NotSupportedException(
                $"Detected a {detected} save file. PokéLog supports Generation I–VIII mainline Pokémon saves.");
        }

        // A stored profile copy remembers which paired version it was imported as. Only honor the
        // preference when the save would resolve to it on its own given a matching filename hint.
        if (!string.IsNullOrWhiteSpace(preferredGameId)
            && !string.Equals(preferredGameId, gameId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(ResolveGameId(sav, $"{preferredGameId}.sav"), preferredGameId, StringComparison.OrdinalIgnoreCase))
        {
            gameId = preferredGameId.ToLowerInvariant();
        }

        return AnalyzeSave(sav, gameId, safeName);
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
        SAV6XY xy => xy.Version == GameVersion.Y ? "y" : "x",
        SAV6AO ao => ao.Version == GameVersion.AS ? "alphasapphire" : "omegaruby",
        SAV7SM sm => sm.Version == GameVersion.MN ? "moon" : "sun",
        SAV7USUM usum => usum.Version == GameVersion.UM ? "ultramoon" : "ultrasun",
        SAV8SWSH swsh => swsh.Version == GameVersion.SH ? "shield" : "sword",
        SAV8BS bs => bs.Version == GameVersion.SP ? "shiningpearl" : "brilliantdiamond",
        SAV8LA => "legendsarceus",
        SAV9SV sv => sv.Version == GameVersion.VL ? "violet" : "scarlet",
        SAV9ZA => "legendsza",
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
        var ballNames = strings.balllist;
        var itemNames = strings.GetItemStrings(sav.Context, sav.Version);

        var trainer = BuildTrainerProfile(sav, manifest, filePath);
        var pokedex = BuildPokedexProgress(sav, manifest, speciesNames, typeNames);
        var party = BuildParty(sav, speciesNames, typeNames, ballNames, itemNames);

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

        var (h1, h2) = BuildHighlightStats(sav, pokedex, singlesMax, doublesMax, towerBest, pokeathlonScore);

        return new SaveSnapshot
        {
            Trainer = trainer,
            Pokedex = pokedex,
            Party = party,
            PcPokemonCount = pcCount,
            OwnedPokemon = owned,
            Boxes = BuildBoxInfos(sav),
            BattleTowerSinglesMaxStreak = singlesMax,
            BattleTowerDoublesMaxStreak = doublesMax,
            PokeathlonGlobalScore = pokeathlonScore,
            PokeathlonPoints = pokeathlonPoints,
            HighlightStat1Label = h1.Label,
            HighlightStat1Value = h1.Value,
            HighlightStat1Tooltip = h1.Tooltip,
            HighlightStat1Current = h1.Current,
            HighlightStat1Target = h1.Target,
            HighlightStat1Subtitle = h1.Subtitle,
            HighlightStat1Icon = h1.Icon,
            HighlightStat2Label = h2.Label,
            HighlightStat2Value = h2.Value,
            HighlightStat2Tooltip = h2.Tooltip,
            HighlightStat2Current = h2.Current,
            HighlightStat2Target = h2.Target,
            HighlightStat2Subtitle = h2.Subtitle,
            HighlightStat2Icon = h2.Icon,
        };
    }

    private sealed record HighlightStatInfo(
        string Label,
        string Value,
        string Tooltip,
        int Current,
        int Target,
        string Subtitle,
        string Icon);

    private static (HighlightStatInfo Stat1, HighlightStatInfo Stat2) BuildHighlightStats(
        SaveFile sav,
        PokedexProgress pokedex,
        int singlesMax,
        int doublesMax,
        int towerBest,
        uint pokeathlonScore)
    {
        return sav switch
        {
            SAV4HGSS hgss => BuildHgssHighlights(hgss, singlesMax, doublesMax, towerBest, pokeathlonScore),

            SAV4Pt pt => (
                new HighlightStatInfo(
                    "Tower Streak",
                    $"{towerBest} / 100",
                    $"Battle Tower Best Streak — Singles: {singlesMax} · Doubles: {doublesMax}",
                    Math.Min(towerBest, 100),
                    100,
                    towerBest >= 100 ? "Complete" : towerBest > 0 ? "In Progress" : "Not Started",
                    "Trophy20"),
                new HighlightStatInfo(
                    "Underground",
                    $"{pt.UG_FlagsCaptured} / 50",
                    "Sinnoh Underground Secret Base flags captured (50 for Platinum Flag Star)",
                    (int)Math.Min(pt.UG_FlagsCaptured, 50u),
                    50,
                    pt.UG_FlagsCaptured >= 50 ? "Platinum Flag" : pt.UG_FlagsCaptured > 0 ? "In Progress" : "Not Started",
                    "Flag20")),

            SAV4DP dp => (
                new HighlightStatInfo(
                    "Tower Streak",
                    $"{towerBest} / 100",
                    $"Battle Tower Best Streak — Singles: {singlesMax} · Doubles: {doublesMax}",
                    Math.Min(towerBest, 100),
                    100,
                    towerBest >= 100 ? "Complete" : towerBest > 0 ? "In Progress" : "Not Started",
                    "Trophy20"),
                new HighlightStatInfo(
                    "Underground",
                    $"{dp.UG_FlagsCaptured} / 50",
                    "Sinnoh Underground Secret Base flags captured (50 for Platinum Flag Star)",
                    (int)Math.Min(dp.UG_FlagsCaptured, 50u),
                    50,
                    dp.UG_FlagsCaptured >= 50 ? "Platinum Flag" : dp.UG_FlagsCaptured > 0 ? "In Progress" : "Not Started",
                    "Flag20")),

            SAV3E emerald => BuildEmeraldHighlights(emerald, towerBest),

            SAV3RS rs => BuildRsHighlights(rs, towerBest),

            SAV3FRLG frlg => BuildFrlgHighlights(frlg, pokedex),

            SAV8SWSH swsh => BuildSwshHighlights(swsh),

            SAV8BS bs => BuildBdspHighlights(bs),

            SAV8LA la => BuildPlaHighlights(la),

            SAV9SV sv => BuildSvHighlights(sv),

            SAV9ZA za => BuildZaHighlights(za),

            SAV7SM sm => BuildSmHighlights(sm),

            SAV7USUM usum => BuildUsumHighlights(usum),

            SAV6XY xy => BuildXyHighlights(xy),

            SAV6AO ao => BuildOrasHighlights(ao),

            SAV5B2W2 b2w2 => BuildB2W2Highlights(b2w2, towerBest),

            SAV5BW bw => BuildBwHighlights(bw, singlesMax, doublesMax, towerBest),

            SAV2 sav2 when sav2.Version == GameVersion.C => BuildCrystalHighlights(sav2),

            SAV2 sav2 => BuildGsHighlights(sav2),

            SAV1 sav1 when sav1.Version == GameVersion.YW => (
                new HighlightStatInfo(
                    "Friendship",
                    $"{sav1.PikaFriendship} / 255",
                    "Starter Pikachu Friendship value (0x271C — 255 max)",
                    Math.Min((int)sav1.PikaFriendship, 255),
                    255,
                    sav1.PikaFriendship >= 255 ? "Maxed" : sav1.PikaFriendship > 0 ? "Growing" : "Not Started",
                    "Heart20"),
                new HighlightStatInfo(
                    "Beach Score",
                    $"{sav1.PikaBeachScore:N0}",
                    "Pikachu's Beach Surfing minigame high score (Route 19)",
                    sav1.PikaBeachScore > 0 ? 1 : 0,
                    1,
                    sav1.PikaBeachScore > 0 ? "Record Set" : "Not Started",
                    "Trophy20")),

            SAV1 sav1 => (
                new HighlightStatInfo(
                    "Hall of Fame",
                    $"{sav1.HallOfFameCount}",
                    "Indigo Plateau Hall of Fame clear count",
                    sav1.HallOfFameCount > 0 ? 1 : 0,
                    1,
                    sav1.HallOfFameCount > 0 ? "Champion" : "Not Cleared",
                    "Trophy20"),
                new HighlightStatInfo(
                    "Coins",
                    $"{sav1.Coin:N0}",
                    "Celadon Game Corner Coin Case balance",
                    (int)Math.Min(sav1.Coin, 9999),
                    9999,
                    sav1.Coin > 0 ? "Coin Case" : "Empty",
                    "Sparkle20")),

            _ => (
                new HighlightStatInfo("Tower Streak", $"{towerBest} / 100", string.Empty, Math.Min(towerBest, 100), 100, "Not Started", "Trophy20"),
                new HighlightStatInfo("PC Boxes", "0", string.Empty, 0, 1, string.Empty, "Box20")),
        };
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildHgssHighlights(
        SAV4HGSS hgss, int singlesMax, int doublesMax, int towerBest, uint pokeathlonScore)
    {
        int recordsBeaten = CompletionEvaluator.CountPokeathlonRecordsBeaten(hgss);
        return (
            new HighlightStatInfo(
                "Tower Streak",
                $"{towerBest} / 100",
                $"Battle Tower Best Streak — Singles: {singlesMax} · Doubles: {doublesMax}",
                Math.Min(towerBest, 100),
                100,
                towerBest >= 100 ? "Star Complete" : towerBest > 0 ? "In Progress" : "Not Started",
                "Trophy20"),
            new HighlightStatInfo(
                "Pokéathlon",
                $"{recordsBeaten} / 10",
                $"Pokéathlon 1st-Place Event Records: {recordsBeaten}/10 · Global Score: {pokeathlonScore:N0}",
                Math.Min(recordsBeaten, 10),
                10,
                recordsBeaten >= 10 ? "All Records" : recordsBeaten > 0 ? "In Progress" : "Not Started",
                "Ribbon20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildEmeraldHighlights(SAV3E emerald, int towerBest)
    {
        int symbols = CompletionEvaluator.CountEmeraldFrontierSymbols(emerald);
        int goldSymbols = CompletionEvaluator.CountEmeraldFrontierSymbols(emerald, goldOnly: true);
        int paintings = CompletionEvaluator.CountMuseumPaintings(emerald);
        return (
            new HighlightStatInfo(
                "Frontier",
                $"{symbols} / 14",
                $"Battle Frontier Symbols (Gold: {goldSymbols}/7 · Tower Best: {towerBest})",
                Math.Min(symbols, 14),
                14,
                symbols >= 14 ? "All Symbols" : symbols > 0 ? $"{goldSymbols} Gold" : "Not Started",
                "Trophy20"),
            new HighlightStatInfo(
                "Paintings",
                $"{paintings} / 5",
                "Lilycove Museum Master Contest portraits hung (5 for Star 3)",
                Math.Min(paintings, 5),
                5,
                paintings >= 5 ? "Gallery Full" : paintings > 0 ? "In Progress" : "Not Started",
                "Ribbon20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildRsHighlights(SAV3RS rs, int towerBest)
    {
        int paintings = CompletionEvaluator.CountMuseumPaintings(rs);
        return (
            new HighlightStatInfo(
                "Tower Streak",
                $"{towerBest} / 50",
                $"Battle Tower Best Streak: {towerBest} (50 for Star 4 · 100 for Gold Shield)",
                Math.Min(towerBest, 50),
                50,
                towerBest >= 50 ? "Star Complete" : towerBest > 0 ? "In Progress" : "Not Started",
                "Trophy20"),
            new HighlightStatInfo(
                "Paintings",
                $"{paintings} / 5",
                "Lilycove Museum Master Contest portraits hung (5 for Star 3)",
                Math.Min(paintings, 5),
                5,
                paintings >= 5 ? "Gallery Full" : paintings > 0 ? "In Progress" : "Not Started",
                "Ribbon20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildFrlgHighlights(SAV3FRLG frlg, PokedexProgress pokedex)
    {
        int miniDone = (frlg.SmallBlock.JoyfulJumpInRow >= 200 ? 1 : 0) + (frlg.SmallBlock.JoyfulBerriesInRow >= 200 ? 1 : 0);
        return (
            new HighlightStatInfo(
                "Kanto Dex",
                $"{pokedex.RegionalCaught} / 150",
                "Kanto Pokédex non-Mythical species caught (150 for Star 2)",
                Math.Min(pokedex.RegionalCaught, 150),
                150,
                pokedex.RegionalCaught >= 150 ? "Complete" : pokedex.RegionalCaught > 0 ? "In Progress" : "Not Started",
                "BookOpen20"),
            new HighlightStatInfo(
                "Mini-Games",
                $"{miniDone} / 2",
                $"Pokémon Jump: {frlg.SmallBlock.JoyfulJumpInRow}/200 · Dodrio Berry Picking: {frlg.SmallBlock.JoyfulBerriesInRow}/200",
                miniDone,
                2,
                miniDone >= 2 ? "Complete" : miniDone > 0 ? "1 Remaining" : "Not Started",
                "Trophy20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildSwshHighlights(SAV8SWSH swsh)
    {
        int diplomas = 0;
        int curry = 0;
        try
        {
            diplomas = (swsh.TrainerCard.PokeDexComplete ? 1 : 0)
                + (swsh.TrainerCard.ArmorDexComplete ? 1 : 0)
                + (swsh.TrainerCard.CrownDexComplete ? 1 : 0);
            curry = Math.Min((int)swsh.TrainerCard.CurryTypesOwned, 151);
        }
        catch
        {
            // Blank synthetic saves may lack TrainerCard SCBlocks.
        }
        return (
            new HighlightStatInfo(
                "Diplomas",
                $"{diplomas} / 3",
                "Galar, Isle of Armor, and Crown Tundra Pokédex Diplomas",
                diplomas,
                3,
                diplomas >= 3 ? "All Complete" : diplomas > 0 ? "In Progress" : "Not Started",
                "Ribbon20"),
            new HighlightStatInfo(
                "Curry Dex",
                $"{curry} / 151",
                "Unique Curry recipes cooked across Galar",
                curry,
                151,
                curry >= 151 ? "Golden Utensils" : $"{151 - curry} remaining",
                "Sparkle20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildBdspHighlights(SAV8BS bs)
    {
        int badges = Math.Clamp((int)bs.MyStatus.BadgeCount, 0, 8);
        return (
            new HighlightStatInfo(
                "Sinnoh Badges",
                $"{badges} / 8",
                "Sinnoh Pokémon League Gym Badges earned",
                badges,
                8,
                bs.MyStatus.GameClear ? "Champion" : badges >= 8 ? "League Ready" : "In Progress",
                "Trophy20"),
            new HighlightStatInfo(
                "Hall of Fame",
                bs.MyStatus.GameClear ? "Cleared" : "Not Cleared",
                "Sinnoh Elite Four & Champion Cynthia status",
                bs.MyStatus.GameClear ? 1 : 0,
                1,
                bs.MyStatus.GameClear ? "Star 1 Earned" : "Incomplete",
                "Ribbon20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildPlaHighlights(SAV8LA la)
    {
        int pts = 0;
        int lv10 = 0;
        try
        {
            pts = la.PokedexSave.GetTotalResearchPoint();
            lv10 = la.PokedexSave.GetCompletePokeNum();
        }
        catch
        {
            // Blank synthetic saves may lack Pokédex SCBlocks.
        }

        return (
            new HighlightStatInfo(
                "Research Pts",
                $"{pts:N0}",
                "Survey Corps Research Points (60,000 for 10-Star Rank)",
                Math.Min(pts, 60000),
                60000,
                pts >= 60000 ? "Rank 10" : "In Progress",
                "Ribbon20"),
            new HighlightStatInfo(
                "Dex Lv. 10",
                $"{lv10} / 240",
                "Hisui Pokédex entries at Research Level 10 (Shiny Charm)",
                Math.Min(lv10, 240),
                240,
                lv10 >= 240 ? "Complete" : $"{240 - lv10} remaining",
                "BookOpen20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildSvHighlights(SAV9SV sv)
    {
        int lp = 0;
        int bbqs = 0;
        try
        {
            lp = (int)Math.Min(sv.LeaguePoints, int.MaxValue);
            bbqs = (int)Math.Min((ulong)sv.BlueberryQuestRecord.QuestsDoneSolo + sv.BlueberryQuestRecord.QuestsDoneGroup, int.MaxValue);
        }
        catch
        {
            // Blank synthetic saves may lack SCBlocks.
        }

        return (
            new HighlightStatInfo(
                "League Points",
                $"{lp:N0}",
                "Paldea League Points (LP)",
                Math.Min(lp, 100000),
                100000,
                lp > 0 ? "Active" : "0 LP",
                "Star20"),
            new HighlightStatInfo(
                "Blueberry Quests",
                $"{bbqs}",
                "Total Solo & Group BBQs completed in Blueberry Academy",
                Math.Min(bbqs, 100),
                100,
                bbqs >= 10 ? "Active" : $"{bbqs} completed",
                "Ribbon20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildZaHighlights(SAV9ZA za)
    {
        int wins = 0;
        int medals = 0;
        try
        {
            wins = (int)Math.Min(za.InfiniteRoyale.Wins, int.MaxValue);
            medals = (int)Math.Min(za.InfiniteRoyale.PrizeMedals, int.MaxValue);
        }
        catch
        {
            // Blank synthetic saves may lack InfiniteRoyale SCBlocks.
        }

        return (
            new HighlightStatInfo(
                "Infinite Royale",
                $"{wins} wins",
                "Infinite Z-A Royale reward match wins (15 for full postgame)",
                Math.Min(wins, 15),
                15,
                wins >= 15 ? "Complete" : $"{15 - Math.Min(wins, 15)} remaining",
                "Trophy20"),
            new HighlightStatInfo(
                "Prize Medals",
                $"{medals}",
                "Infinite Z-A Royale Prize Medals earned",
                Math.Min(medals, 100),
                100,
                medals > 0 ? "Earned" : "None yet",
                "Ribbon20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildSmHighlights(SAV7SM sm)
    {
        int stamps = BitOperations.PopCount(sm.Misc.Stamps & 0x7FFFu);
        int cells = Math.Min((int)sm.EventWork.ZygardeCellTotal, 100);
        return (
            new HighlightStatInfo(
                "Passport Stamps",
                $"{stamps} / 15",
                "Official Alola Trainer Passport Stamps earned",
                stamps,
                15,
                stamps >= 15 ? "Complete" : stamps > 0 ? "In Progress" : "Not Started",
                "Ribbon20"),
            new HighlightStatInfo(
                "Zygarde Cube",
                $"{cells} / 100",
                "Zygarde Cells & Cores collected across Alola",
                cells,
                100,
                cells >= 100 ? "100% Forme Ready" : $"{100 - cells} remaining",
                "Sparkle20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildUsumHighlights(SAV7USUM usum)
    {
        int stamps = BitOperations.PopCount(usum.Misc.Stamps & 0x7FFFu);
        int bestTree = Math.Max(
            usum.BattleTree.GetTreeStreak(0, super: true, max: true),
            Math.Max(
                usum.BattleTree.GetTreeStreak(1, super: true, max: true),
                usum.BattleTree.GetTreeStreak(2, super: true, max: true)));
        return (
            new HighlightStatInfo(
                "Passport Stamps",
                $"{stamps} / 15",
                "Official Alola Trainer Passport Stamps earned",
                stamps,
                15,
                stamps >= 15 ? "Complete" : stamps > 0 ? "In Progress" : "Not Started",
                "Ribbon20"),
            new HighlightStatInfo(
                "Battle Tree",
                $"{bestTree} / 50",
                "Battle Tree best Super streak (50 for Stamp & Red/Blue)",
                Math.Min(bestTree, 50),
                50,
                bestTree >= 50 ? "50-Win Cleared" : bestTree > 0 ? "In Progress" : "Not Started",
                "Trophy20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildXyHighlights(SAV6XY xy)
    {
        int best = CompletionEvaluator.ReadMaisonBestSuperStreak(xy);
        int style = xy.Situation.Style;
        return (
            new HighlightStatInfo(
                "Battle Maison",
                $"{best} / 50",
                "Battle Maison Best Super Streak across all 5 modes (50 for Gold Trainer Card)",
                Math.Min(best, 50),
                50,
                best >= 50 ? "Chatelaine Beaten" : best > 0 ? "In Progress" : "Not Started",
                "Trophy20"),
            new HighlightStatInfo(
                "Lumiose Style",
                $"{style} / 255",
                $"Lumiose City Style (255 max) · Battle Chateau: {CompletionEvaluator.GetChateauRankName(xy.SUBE.ChateauRank)}",
                Math.Min(style, 255),
                255,
                style >= 255 ? "Max Style" : style > 0 ? CompletionEvaluator.GetChateauRankName(xy.SUBE.ChateauRank) : "Not Started",
                "Sparkle20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildOrasHighlights(SAV6AO ao)
    {
        int best = CompletionEvaluator.ReadMaisonBestSuperStreak(ao);
        int flags = Math.Max(0, ao.Records.GetRecord(80));
        return (
            new HighlightStatInfo(
                "Battle Maison",
                $"{best} / 50",
                "Battle Maison Best Super Streak across all 5 modes (50 for Gold Trainer Card)",
                Math.Min(best, 50),
                50,
                best >= 50 ? "Chatelaine Beaten" : best > 0 ? "In Progress" : "Not Started",
                "Trophy20"),
            new HighlightStatInfo(
                "Secret Base",
                $"{flags:N0} / 1,000",
                "Super-Secret Base flags collected (1,000 for Platinum Rank & Garchompite)",
                Math.Min(flags, 1000),
                1000,
                CompletionEvaluator.GetSecretBaseRankName(flags),
                "Flag20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildB2W2Highlights(SAV5B2W2 b2w2, int towerBest)
    {
        int medals = CompletionEvaluator.CountB2W2Medals(b2w2);
        int rank = b2w2.JoinAvenue.Settings.Rank;
        return (
            new HighlightStatInfo(
                "Medals",
                $"{medals} / 255",
                "Medal Rally medals obtained in the Medal Box (200 for Legend, 255 total)",
                Math.Min(medals, 255),
                255,
                medals >= 255 ? "All Medals" : medals > 0 ? "In Progress" : "Not Started",
                "Ribbon20"),
            new HighlightStatInfo(
                "Join Avenue",
                $"Lv. {rank} / 100",
                $"Join Avenue Rank (Max 100) · Battle Subway Best: {towerBest}",
                Math.Min(rank, 100),
                100,
                rank >= 100 ? "Max Rank" : rank > 0 ? "Active" : "Not Started",
                "Trophy20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildBwHighlights(SAV5BW bw, int singlesMax, int doublesMax, int towerBest)
    {
        int props = CompletionEvaluator.CountMusicalProps(bw);
        return (
            new HighlightStatInfo(
                "Subway",
                $"{towerBest} / 49",
                $"Battle Subway Best Streak — Super Single: {singlesMax} · Super Double: {doublesMax}",
                Math.Min(towerBest, 49),
                49,
                towerBest >= 49 ? "Super Clear" : towerBest > 0 ? "In Progress" : "Not Started",
                "Trophy20"),
            new HighlightStatInfo(
                "Musical",
                $"{props} / 100",
                "Pokémon Musical Props collected in Prop Case (100 for Trainer Card Upgrade)",
                Math.Min(props, 100),
                100,
                props >= 100 ? "Complete" : props > 0 ? "In Progress" : "Not Started",
                "Ribbon20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildCrystalHighlights(SAV2 sav2)
    {
        int unown = CompletionEvaluator.CountUnownForms(sav2);
        int blue = sav2.BlueCardPoints;
        return (
            new HighlightStatInfo(
                "Unown Dex",
                $"{unown} / 26",
                "Alphabetical Unown forms (A–Z) registered in the Ruins of Alph Unown Dex",
                Math.Min(unown, 26),
                26,
                unown >= 26 ? "Complete" : unown > 0 ? "In Progress" : "Not Started",
                "BookOpen20"),
            new HighlightStatInfo(
                "Blue Card",
                $"{blue} / 30",
                "Buena's Password Blue Card points (max 30)",
                Math.Min(blue, 30),
                30,
                blue >= 30 ? "Maxed" : blue > 0 ? "In Progress" : "Not Started",
                "Ribbon20"));
    }

    private static (HighlightStatInfo, HighlightStatInfo) BuildGsHighlights(SAV2 sav2)
    {
        int unown = CompletionEvaluator.CountUnownForms(sav2);
        return (
            new HighlightStatInfo(
                "Unown Dex",
                $"{unown} / 26",
                "Alphabetical Unown forms (A–Z) registered in the Ruins of Alph Unown Dex",
                Math.Min(unown, 26),
                26,
                unown >= 26 ? "Complete" : unown > 0 ? "In Progress" : "Not Started",
                "BookOpen20"),
            new HighlightStatInfo(
                "Coins",
                $"{sav2.Coin:N0}",
                "Goldenrod / Celadon Game Corner Coin Case balance",
                (int)Math.Min(sav2.Coin, 9999),
                9999,
                sav2.Coin > 0 ? "Coin Case" : "Empty",
                "Sparkle20"));
    }

    private static TrainerProfile BuildTrainerProfile(SaveFile sav, GameManifest manifest, string filePath)
    {
        var badgeDefs = manifest.Badges.Count > 0 ? manifest.Badges : [.. FallbackHgssBadges];

        byte primaryMask = sav switch
        {
            SAV8SWSH swsh => (byte)(swsh.Badges & 0xFF),
            SAV8BS bs => (byte)((1 << Math.Clamp((int)bs.MyStatus.BadgeCount, 0, 8)) - 1),
            SAV6 sav6 => (byte)(sav6.Badges & 0xFF),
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
            "x" => "X",
            "y" => "Y",
            "omegaruby" => "Omega Ruby",
            "alphasapphire" => "Alpha Sapphire",
            "sun" => "Sun",
            "moon" => "Moon",
            "ultrasun" => "Ultra Sun",
            "ultramoon" => "Ultra Moon",
            "sword" => "Sword",
            "shield" => "Shield",
            "brilliantdiamond" => "Brilliant Diamond",
            "shiningpearl" => "Shining Pearl",
            "legendsarceus" => "Legends: Arceus",
            "scarlet" => "Scarlet",
            "violet" => "Violet",
            "legendsza" => "Legends: Z-A",
            _ => manifest.Title,
        };

        string rivalName = sav switch
        {
            SAV8BS bs => bs.RivalName ?? string.Empty,
            SAV5B2W2 b2w2 => b2w2.RivalName ?? string.Empty,
            SAV4 sav4 => sav4.RivalName ?? string.Empty,
            SAV3FRLG frlg => frlg.RivalName ?? string.Empty,
            SAV2 sav2 => sav2.RivalName ?? string.Empty,
            SAV1 sav1 => sav1.RivalName ?? string.Empty,
            _ => string.Empty,
        };

        int bp = sav switch
        {
            SAV9SV sv => SafeGetBlueberryPoints(sv),
            SAV8SWSH swsh => SafeGetSwshBp(swsh),
            SAV7 sav7 => (int)sav7.Misc.BP,
            SAV6 sav6 => sav6.BP,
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
            SAV8BS bs => bs.Zukan.HasNationalDex,
            SAV6XY xy => xy.Zukan.IsNationalDexUnlocked,
            SAV6AO ao => ao.Zukan.IsNationalDexUnlocked,
            SAV5 sav5 => sav5.Zukan.IsNationalDexUnlocked,
            SAV4 sav4 => sav4.NationalDex,
            SAV3 sav3 => sav3.NationalDex,
            SAV2 => true,
            SAV1 => true,
            _ => false,
        };

        bool isGameClear = sav switch
        {
            SAV8BS bs => bs.MyStatus.GameClear,
            SAV8SWSH swsh => SafeIsSwshGameClear(swsh),
            SAV7 sav7 => (sav7.Misc.Stamps & (1u << (int)Stamp7.IslandChallengeCompletion)) != 0 || sav7.EventWork.Fame.First1 != 0 || sav7.SecondsToFame > 0,
            SAV6XY xy => xy.EventWork.GetEventFlag(2640) || xy.SecondsToFame > 0,
            SAV6AO ao => ao.EventWork.GetEventFlag(2720) || ao.SecondsToFame > 0,
            SAV5 sav5 => sav5.EventWork.GetEventFlag(2400) || sav5.AdventureInfo.SecondsToFame > 0,
            SAV4 sav4 => sav4.GameClear,
            SAV3 sav3 => sav3.GetRecord((int)RecID3RuSa.ENTERED_HOF) > 0,
            SAV2 sav2 => sav2.GetEventFlag(68),
            SAV1 sav1 => sav1.HallOfFameCount > 0,
            _ => false,
        };

        uint money = 0;
        try
        {
            money = sav.Money;
        }
        catch
        {
            // Blank synthetic SCBlock saves (e.g. uninitialized SAV8LA) may lack the Money block.
        }

        int playedHours = 0;
        int playedMinutes = 0;
        int playedSeconds = 0;
        try
        {
            playedHours = sav.PlayedHours;
            playedMinutes = sav.PlayedMinutes;
            playedSeconds = sav.PlayedSeconds;
        }
        catch
        {
            // Blank synthetic SCBlock saves (e.g. uninitialized SAV9ZA) may lack PlayTime blocks.
        }

        return new TrainerProfile
        {
            Name = string.IsNullOrWhiteSpace(sav.OT) ? "Trainer" : sav.OT,
            TrainerId = sav.TID16,
            SecretId = sav.SID16,
            GameId = manifest.GameId,
            Generation = manifest.Generation,
            MaxTrainerCardStars = manifest.MaxTrainerCardStars,
            GameVersionName = versionName,
            IsMale = sav.Gender == 0,
            RivalName = rivalName,
            PlayedHours = playedHours,
            PlayedMinutes = playedMinutes,
            PlayedSeconds = playedSeconds,
            Money = money,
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
        int regionalAllCaught = 0;
        int regionalSeen = 0;
        int johto256Caught = 0;
        int hoenn210Caught = 0;

        for (ushort species = 1; species <= maxSpecies; species++)
        {
            bool caught = CompletionEvaluator.IsSpeciesCaught(sav, species);
            bool seen = sav.GetSeen(species) || caught;
            bool isMythical = mythicals.Contains(species);
            bool isRegional = regionalSet.Contains(species);
            bool isJohto = species <= 251 || johtoExtras.Contains(species);

            if (caught)
            {
                nationalCaught++;
                if (!isMythical) officialNationalCaught++;
                if (isRegional)
                {
                    regionalAllCaught++;
                    if (!isMythical) regionalCaught++;
                }
                if (isJohto) johto256Caught++;
                if (isRegional && species != 385) hoenn210Caught++;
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

        // For HG/SS Johto (256) and Platinum Sinnoh (210), include regional Mythicals; for ORAS Hoenn (210), include Deoxys (#386) and exclude only Jirachi (#385).
        int regionalCaughtDisplay = manifest.RegionalDexName == "Johto" && manifest.RegionalDexTarget == 256
            ? johto256Caught
            : manifest.RegionalDexName == "Hoenn" && manifest.RegionalDexTarget == 210
                ? hoenn210Caught
                : manifest.RegionalDexTarget == regionalSet.Count
                    ? regionalAllCaught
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
            SupportsUnownForms = manifest.SupportsUnownForms,
            UnownFormsCaught = manifest.SupportsUnownForms ? CompletionEvaluator.CountUnownForms(sav) : 0,
        };
    }

    private static List<PartyMember> BuildParty(
        SaveFile sav,
        string[] speciesNames,
        string[] typeNames,
        string[] ballNames,
        string[] itemNames)
    {
        var members = new List<PartyMember>(6);
        var party = sav.PartyData;
        var personal = sav.Personal;

        for (int i = 0; i < party.Count; i++)
        {
            var pk = party[i];
            if (pk.Species == 0 || pk.Species > sav.MaxSpeciesID)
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

            string type1 = "Normal";
            string? type2 = null;
            if (!pk.IsEgg)
            {
                var info = personal.GetFormEntry(pk.Species, pk.Form);
                if (info.Type1 < typeNames.Length)
                    type1 = typeNames[info.Type1];
                if (info.Type2 != info.Type1 && info.Type2 < typeNames.Length)
                    type2 = typeNames[info.Type2];
            }
            else
            {
                type1 = "Egg";
            }

            int ballId = pk.Ball > 0 ? pk.Ball : 4;
            string ballName = ballId < ballNames.Length && !string.IsNullOrWhiteSpace(ballNames[ballId])
                ? ballNames[ballId]
                : "Poké Ball";

            members.Add(new PartyMember
            {
                Slot = i + 1,
                SpeciesId = pk.Species,
                SpeciesName = pk.IsEgg ? "Egg" : speciesName,
                Nickname = pk.Nickname ?? string.Empty,
                IsNicknamed = pk.IsNicknamed,
                Level = pk.CurrentLevel,
                Type1 = type1,
                Type2 = type2,
                BallId = ballId,
                BallName = ballName,
                IsShiny = pk.IsShiny,
                IsEgg = pk.IsEgg,
                IsPokerusActive = pk.IsPokerusInfected && !pk.IsPokerusCured,
                IsPokerusCured = pk.IsPokerusCured,
                HeldItemId = pk.HeldItem,
                HeldItemName = heldItem,
                ShinyLeafCount = leafCount,
                HasLeafCrown = hasCrown,
            });
        }

        return members;
    }

    private static List<BoxInfo> BuildBoxInfos(SaveFile sav)
    {
        var list = new List<BoxInfo>(sav.BoxCount);
        int slots = Math.Max(1, sav.BoxSlotCount);
        for (int b = 0; b < sav.BoxCount; b++)
        {
            string name = sav is IBoxDetailNameRead nr ? nr.GetBoxName(b) : string.Empty;
            if (string.IsNullOrWhiteSpace(name)) name = $"Box {b + 1}";
            int wall = sav is IBoxDetailWallpaper wp ? wp.GetBoxWallpaper(b) : b % 16;
            list.Add(new BoxInfo(b + 1, name.Trim(), wall, slots));
        }
        return list;
    }

    private static List<OwnedPokemon> BuildOwnedPokemon(SaveFile sav)
    {
        var strings = GameInfo.GetStrings("en");
        var itemNames = strings.GetItemStrings(sav.Context, sav.Version);
        var owned = new List<OwnedPokemon>();
        var party = sav.PartyData;
        for (int i = 0; i < party.Count; i++)
            AddOwned(owned, party[i], box: 0, slot: i, sav, strings, itemNames);

        int slotsPerBox = Math.Max(1, sav.BoxSlotCount);
        var boxData = sav.BoxData;
        for (int i = 0; i < boxData.Count; i++)
            AddOwned(owned, boxData[i], box: (i / slotsPerBox) + 1, slot: i % slotsPerBox, sav, strings, itemNames);

        return owned;
    }

    private static void AddOwned(List<OwnedPokemon> owned, PKM pk, int box, int slot, SaveFile sav, GameStrings s, string[] itemNames)
    {
        if (pk.Species == 0 || pk.Species > sav.MaxSpeciesID || pk.IsEgg)
            return;

        // Gen I/II PKMs don't store met Version, so fall back to the save's own version.
        var origin = pk.Version != GameVersion.Invalid ? pk.Version : sav.Version;
        string heldItem = pk.HeldItem > 0 && pk.HeldItem < itemNames.Length ? itemNames[pk.HeldItem] : string.Empty;
        var moves = pk.Moves.Where(m => m > 0 && m < s.movelist.Length).Select(m => s.movelist[m]).Where(m => !string.IsNullOrWhiteSpace(m)).ToList();

        int n = (int)pk.Nature;
        string nature = n >= 0 && n < s.natures.Length ? s.natures[n] : string.Empty;
        string ability = pk.Ability > 0 && pk.Ability < s.abilitylist.Length ? s.abilitylist[pk.Ability] : string.Empty;

        string metLocation = string.Empty, originGame = string.Empty, ballName = string.Empty;
        IReadOnlyList<string> ribbons = [];
        if (pk.IsShiny)
        {
            int gv = (int)origin;
            originGame = gv > 0 && gv < s.gamelist.Length ? s.gamelist[gv] : string.Empty;
            metLocation = GameInfo.GetLocationName(false, pk.MetLocation, pk.Generation, pk.Generation, origin);
            ballName = pk.Ball < s.balllist.Length ? s.balllist[pk.Ball] : string.Empty;
            var rs = new RibbonStrings(s.ribbons);
            ribbons = RibbonInfo.GetRibbonInfo(pk).Where(r => r.HasRibbon).Select(r => rs.GetName(r.Name)).Where(name => !string.IsNullOrWhiteSpace(name)).ToList();
        }

        owned.Add(new OwnedPokemon
        {
            SpeciesId = pk.Species,
            Nickname = pk.Nickname ?? string.Empty,
            IsNicknamed = pk.IsNicknamed,
            Level = pk.CurrentLevel,
            IsShiny = pk.IsShiny,
            IsHomeOrigin = IsHomeOrigin(pk.Species, origin),
            MetLocation = metLocation,
            OriginGame = originGame,
            BallName = ballName,
            Nature = nature,
            Ability = ability,
            Ribbons = ribbons,
            HeldItem = heldItem,
            HasPokerus = pk.IsPokerusInfected,
            Moves = moves,
            IvHp = pk.IV_HP,
            IvAtk = pk.IV_ATK,
            IvDef = pk.IV_DEF,
            IvSpA = pk.IV_SPA,
            IvSpD = pk.IV_SPD,
            IvSpe = pk.IV_SPE,
            EvHp = pk.EV_HP,
            EvAtk = pk.EV_ATK,
            EvDef = pk.EV_DEF,
            EvSpA = pk.EV_SPA,
            EvSpD = pk.EV_SPD,
            EvSpe = pk.EV_SPE,
            Box = box,
            Slot = slot,
        });
    }

    internal static bool IsHomeOrigin(int speciesId, GameVersion origin) =>
        LivingDexService.GenerationForSpecies(speciesId) switch
        {
            1 => origin is GameVersion.RD or GameVersion.BU or GameVersion.GN or GameVersion.YW or GameVersion.FR or GameVersion.LG,
            2 => origin is GameVersion.GD or GameVersion.SI or GameVersion.C or GameVersion.HG or GameVersion.SS,
            3 => origin is GameVersion.R or GameVersion.S or GameVersion.E or GameVersion.OR or GameVersion.AS,
            4 => origin is GameVersion.D or GameVersion.P or GameVersion.Pt,
            5 => origin is GameVersion.B or GameVersion.W or GameVersion.B2 or GameVersion.W2,
            6 => origin is GameVersion.X or GameVersion.Y,
            7 => origin is GameVersion.SN or GameVersion.MN or GameVersion.US or GameVersion.UM,
            8 => origin is GameVersion.SW or GameVersion.SH or GameVersion.PLA or GameVersion.BD or GameVersion.SP,
            9 => origin is GameVersion.SL or GameVersion.VL or GameVersion.ZA,
            _ => false,
        };

    private static string ReadManifestJson(string gameId)
    {
        string fileName = $"{gameId}.json";
        string resourceName = $"PokeLog.Data.{fileName}";
        using Stream? stream = typeof(PokemonSaveService).Assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
            throw new FileNotFoundException($"Could not locate Data/{fileName} manifest in embedded resources.");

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

    public const int MaxSaveFileBytes = 4 * 1024 * 1024;

    internal static byte[] ReadAllBytesShared(string filePath)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (fs.Length > MaxSaveFileBytes)
            throw new InvalidDataException($"The selected file is too large ({fs.Length / (1024 * 1024):N0} MB) to be a Gen I–IX Pokémon save file.");

        return ReadBoundedBytes(fs, MaxSaveFileBytes, "save file");
    }

    public static byte[] ReadBoundedBytes(Stream stream, int maxBytes, string label = "file")
    {
        using var ms = new MemoryStream();
        byte[] buffer = new byte[16 * 1024];
        int total = 0;
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > maxBytes)
                throw new InvalidDataException($"The selected {label} exceeds the maximum allowed size ({maxBytes / (1024 * 1024)} MB).");

            ms.Write(buffer, 0, read);
        }

        return ms.ToArray();
    }

    private static int SafeGetBlueberryPoints(SAV9SV sv)
    {
        try
        {
            return (int)Math.Min(sv.BlueberryPoints, int.MaxValue);
        }
        catch
        {
            return 0;
        }
    }

    private static int SafeGetSwshBp(SAV8SWSH swsh)
    {
        try
        {
            return swsh.Misc.BP;
        }
        catch
        {
            return 0;
        }
    }

    private static bool SafeIsSwshGameClear(SAV8SWSH swsh)
    {
        try
        {
            return swsh.Badges >= 0xFF && (swsh.TrainerCard.PokeDexComplete || swsh.Misc.BP > 0);
        }
        catch
        {
            return false;
        }
    }
}
