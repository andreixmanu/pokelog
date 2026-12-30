using System.Buffers.Binary;
using System.Numerics;
using PKHeX.Core;
using PokeLog.Models;

namespace PokeLog.Engine;

/// <summary>
/// Evaluates declarative completion manifests (Data/{gameId}.json) against any supported
/// PKHeX.Core Generation I–VI SaveFile.
/// PKHeX.Core access is strictly encapsulated inside Engine/ and Services/.
/// </summary>
public sealed class CompletionEvaluator
{
    // Verified Gen 4 Battle Frontier Print work offsets (from PKHeX SAV_Misc4):
    // Order: Tower (+0), Factory (+1), Hall (+2), Castle (+3), Arcade (+4)
    private const int PrintWorkStartPt = 79;
    private const int PrintWorkStartHgss = 77;

    // Verified Gen 4 Battle Tower streak offsets inside General block (from PKHeX SAV_Misc4):
    // Format at base: [0]=SinglesMax, [+2]=SinglesCurrent, [+4]=DoublesMax, [+6]=DoublesCurrent
    private const int TowerOffsetDp = 0x5FCA;
    private const int TowerOffsetPt = 0x68E0;
    private const int TowerOffsetHgss = 0x5264;

    private static readonly int[] TrustRoomThresholds = [1, 2, 5, 10, 25, 50, 75, 100, 150, 200];

    private static readonly (PokeathlonEvent4 Event, string Name, int FirstRecord, int MasteryRecord, bool UseAthletePoints)[] PokeathlonEvents =
    [
        (PokeathlonEvent4.HurdleDash, "Hurdle Dash", 115, 143, true),
        (PokeathlonEvent4.PennantCapture, "Pennant Capture", 35, 50, false),
        (PokeathlonEvent4.CirclePush, "Circle Push", 40, 60, false),
        (PokeathlonEvent4.BlockSmash, "Block Smash", 80, 130, false),
        (PokeathlonEvent4.DiscCatch, "Disc Catch", 40, 70, false),
        (PokeathlonEvent4.LampJump, "Lamp Jump", 350, 500, false),
        (PokeathlonEvent4.RelayRun, "Relay Run", 120, 160, true),
        (PokeathlonEvent4.RingDrop, "Ring Drop", 70, 100, false),
        (PokeathlonEvent4.SnowThrow, "Snow Throw", 30, 55, false),
        (PokeathlonEvent4.GoalRoll, "Goal Roll", 3, 9, false),
    ];

    private sealed record RuleEval(bool IsDone, int Current, int Target, string DisplayProgress, string? DetailNote = null);

    public CompletionReport Evaluate(SaveFile sav, GameManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(sav);
        ArgumentNullException.ThrowIfNull(manifest);

        var mythicalSet = manifest.MythicalSpeciesIds.ToHashSet();
        var johtoExtras = manifest.JohtoDexExtraSpeciesIds.ToHashSet();
        var regionalSet = BuildRegionalSpeciesSet(manifest, johtoExtras);
        var allPokemon = CollectPokemon(sav);
        var strings = GameInfo.GetStrings("en");
        var itemStrings = strings.GetItemStrings(sav.Context, sav.Version);

        var ctx = new EvalContext(sav, manifest, mythicalSet, johtoExtras, regionalSet, allPokemon, strings.specieslist, itemStrings);

        var resultsById = new Dictionary<string, EvaluationResult>(StringComparer.OrdinalIgnoreCase);

        foreach (var category in manifest.Categories)
        {
            foreach (var item in category.Items)
            {
                var result = EvaluateItem(ctx, category, item);
                resultsById[item.Id] = result;
            }
        }

        string defaultOfficialSub = manifest.MaxTrainerCardStars switch
        {
            3 => "Gold Trainer Card (3 Upgrades)",
            4 => "4-Star Gold Trainer Card",
            _ => "5-Star Black Trainer Card",
        };

        var officialDef = manifest.Tiers.FirstOrDefault(t => t.Id == "official_100")
            ?? new CompletionTier { Id = "official_100", Name = "Official 100%", Subtitle = defaultOfficialSub, IncludesTiers = ["official_100"] };
        var absoluteDef = manifest.Tiers.FirstOrDefault(t => t.Id == "absolute_100")
            ?? new CompletionTier { Id = "absolute_100", Name = "Absolute 100%", Subtitle = "Full Mastery", IncludesTiers = ["official_100", "absolute_100"] };

        var officialTier = BuildTierEvaluation(officialDef, manifest, resultsById);
        var absoluteTier = BuildTierEvaluation(absoluteDef, manifest, resultsById);

        return new CompletionReport
        {
            GameTitle = manifest.Title,
            ManifestVersion = manifest.Version,
            OfficialTier = officialTier,
            AbsoluteTier = absoluteTier,
            ResultsById = resultsById,
        };
    }

    public static bool IsSpeciesCaught(SaveFile sav, ushort species) =>
        sav is SAV6XY xy
            ? xy.GetCaught(species) || (species <= 649 && xy.Zukan.GetForeignFlag(species))
            : sav.GetCaught(species);

    public static int ReadMaisonBestSuperStreak(SaveFile sav)
    {
        MaisonBlock? maison = sav switch
        {
            SAV6XY xy => xy.Maison,
            SAV6AO ao => ao.Maison,
            _ => null,
        };
        if (maison is null)
            return 0;

        int best = 0;
        for (int i = 0; i < 5; i++)
        {
            int streak = maison.GetMaisonStat((BattleStyle6)i, streak: true, super: true);
            if (streak > best)
                best = streak;
        }

        return best;
    }

    public static string GetChateauRankName(ushort rank) => rank switch
    {
        0 => "Baron / Baroness",
        1 => "Viscount / Viscountess",
        2 => "Earl / Countess",
        3 => "Marquis / Marchioness",
        4 => "Duke / Duchess",
        >= 5 => "Grand Duke / Grand Duchess",
    };

    public static string GetSecretBaseRankName(int flags) => flags switch
    {
        >= 1000 => "Platinum Rank",
        >= 500 => "Gold Rank",
        >= 100 => "Silver Rank",
        >= 30 => "Bronze Rank",
        > 0 => "Normal Rank",
        _ => "Not Started",
    };

    public static (int SinglesMax, int SinglesCurrent, int DoublesMax, int DoublesCurrent) ReadBattleTowerStreaks(SaveFile sav)
    {
        switch (sav)
        {
            case SAV6XY xy:
                return (
                    xy.Maison.GetMaisonStat(BattleStyle6.Single, streak: true, super: true),
                    xy.Maison.GetMaisonStat(BattleStyle6.Single, streak: false, super: true),
                    xy.Maison.GetMaisonStat(BattleStyle6.Double, streak: true, super: true),
                    xy.Maison.GetMaisonStat(BattleStyle6.Double, streak: false, super: true));
            case SAV6AO ao:
                return (
                    ao.Maison.GetMaisonStat(BattleStyle6.Single, streak: true, super: true),
                    ao.Maison.GetMaisonStat(BattleStyle6.Single, streak: false, super: true),
                    ao.Maison.GetMaisonStat(BattleStyle6.Double, streak: true, super: true),
                    ao.Maison.GetMaisonStat(BattleStyle6.Double, streak: false, super: true));
            case SAV5 sav5:
                return (
                    sav5.BattleSubway.SuperSingleRecord,
                    sav5.BattleSubway.SuperSinglePast,
                    sav5.BattleSubway.SuperDoubleRecord,
                    sav5.BattleSubway.SuperDoublePast);
            case SAV4HGSS hgss:
                return ReadGen4TowerStreaks(hgss.General, TowerOffsetHgss);
            case SAV4Pt pt:
                return ReadGen4TowerStreaks(pt.General, TowerOffsetPt);
            case SAV4DP dp:
                return ReadGen4TowerStreaks(dp.General, TowerOffsetDp);
            case SAV3E emerald:
            {
                var bf = emerald.SmallBlock.BattleFrontier;
                int s50 = bf.GetStat(BattleFrontierFacility3.Tower, BattleFrontierBattleMode3.Singles, BattleFrontierRecordType3.Level50, BattleFrontierStatType3.RecordStreak);
                int sOpen = bf.GetStat(BattleFrontierFacility3.Tower, BattleFrontierBattleMode3.Singles, BattleFrontierRecordType3.OpenLevel, BattleFrontierStatType3.RecordStreak);
                int d50 = bf.GetStat(BattleFrontierFacility3.Tower, BattleFrontierBattleMode3.Doubles, BattleFrontierRecordType3.Level50, BattleFrontierStatType3.RecordStreak);
                int dOpen = bf.GetStat(BattleFrontierFacility3.Tower, BattleFrontierBattleMode3.Doubles, BattleFrontierRecordType3.OpenLevel, BattleFrontierStatType3.RecordStreak);
                int sCur = Math.Max(
                    bf.GetStat(BattleFrontierFacility3.Tower, BattleFrontierBattleMode3.Singles, BattleFrontierRecordType3.Level50, BattleFrontierStatType3.CurrentStreak),
                    bf.GetStat(BattleFrontierFacility3.Tower, BattleFrontierBattleMode3.Singles, BattleFrontierRecordType3.OpenLevel, BattleFrontierStatType3.CurrentStreak));
                int dCur = Math.Max(
                    bf.GetStat(BattleFrontierFacility3.Tower, BattleFrontierBattleMode3.Doubles, BattleFrontierRecordType3.Level50, BattleFrontierStatType3.CurrentStreak),
                    bf.GetStat(BattleFrontierFacility3.Tower, BattleFrontierBattleMode3.Doubles, BattleFrontierRecordType3.OpenLevel, BattleFrontierStatType3.CurrentStreak));
                int sRec = (int)Math.Min(9999, emerald.GetRecord((int)RecID3Emerald.BATTLE_TOWER_BEST_STREAK));
                return (Math.Max(Math.Max(s50, sOpen), sRec), sCur, Math.Max(d50, dOpen), dCur);
            }
            case SAV3RS rs:
            {
                int best = (int)Math.Min(9999, rs.GetRecord((int)RecID3RuSa.BATTLE_TOWER_BEST_STREAK));
                return (best, 0, 0, 0);
            }
            default:
                return (0, 0, 0, 0);
        }
    }

    private static (int SinglesMax, int SinglesCurrent, int DoublesMax, int DoublesCurrent) ReadGen4TowerStreaks(Span<byte> general, int baseOffset)
    {
        if (general.Length < baseOffset + 8)
            return (0, 0, 0, 0);

        int singlesMax = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(general[baseOffset..]), 9999);
        int singlesCur = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(general[(baseOffset + 2)..]), 9999);
        int doublesMax = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(general[(baseOffset + 4)..]), 9999);
        int doublesCur = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(general[(baseOffset + 6)..]), 9999);
        return (singlesMax, singlesCur, doublesMax, doublesCur);
    }

    public static int CountMusicalProps(SAV5 sav)
    {
        int count = 0;
        for (int i = 0; i < 100; i++)
        {
            if (sav.Musical.GetHasProp(i))
                count++;
        }

        return count;
    }

    public static int CountB2W2Medals(SAV5B2W2 sav)
    {
        int count = 0;
        for (int i = 0; i < 255; i++)
        {
            if (sav.Medals[i].IsObtained)
                count++;
        }

        return count;
    }

    public static int CountUnownForms(SaveFile sav)
    {
        if (sav is SAV2 sav2)
        {
            var ofs = new SAV2Offsets(sav2);
            var seen = new HashSet<byte>();
            int baseOfs = ofs.PokedexSeen + 0x1F;
            if (baseOfs + 26 < sav2.Data.Length)
            {
                for (int i = 1; i <= 26; i++)
                {
                    byte v = sav2.Data[baseOfs + i];
                    if (v is >= 1 and <= 26)
                        seen.Add(v);
                }
            }

            return seen.Count;
        }

        if (sav is SAV5 sav5)
        {
            var (startIndex, formCount) = sav5.Zukan.GetFormIndex(201);
            int seen = 0;
            for (int f = 0; f < formCount; f++)
            {
                if (sav5.Zukan.GetFormSeen(startIndex + f, false) || sav5.Zukan.GetFormSeen(startIndex + f, true))
                    seen++;
            }

            return seen;
        }

        if (sav is SAV4 sav4)
        {
            if (!sav4.GetSeen(201) && !sav4.GetCaught(201))
                return 0;

            var forms = sav4.Dex.GetForms(201);
            var seen = new HashSet<byte>();
            foreach (var f in forms)
            {
                if (f < 28)
                    seen.Add(f);
            }

            return seen.Count;
        }

        // Gen 3 (FireRed / LeafGreen) does not store a 28-form Dex array; scan owned Unown in party & PC boxes.
        var ownedForms = new HashSet<byte>();
        foreach (var pk in sav.PartyData)
        {
            if (pk.Species == 201 && !pk.IsEgg && pk.Form < 28)
                ownedForms.Add(pk.Form);
        }

        foreach (var pk in sav.BoxData)
        {
            if (pk.Species == 201 && !pk.IsEgg && pk.Form < 28)
                ownedForms.Add(pk.Form);
        }

        return ownedForms.Count;
    }

    public static int CountMuseumPaintings(SaveFile sav)
    {
        int count = 0;
        if (sav is SAV3RS rs)
        {
            for (int i = 0; i < 5; i++)
            {
                if (rs.LargeBlock.GetPainting(i, rs.Japanese).Species > 0)
                    count++;
            }
        }
        else if (sav is SAV3E emerald)
        {
            for (int i = 0; i < 5; i++)
            {
                if (emerald.LargeBlock.GetPainting(i, emerald.Japanese).Species > 0)
                    count++;
            }
        }

        return count;
    }

    public static int CountEmeraldFrontierSymbols(SAV3E emerald, bool goldOnly = false)
    {
        int count = 0;
        for (int i = 0; i < 7; i++)
        {
            var fac = (BattleFrontierFacility3)i;
            if (!goldOnly && emerald.GetEventFlag(BattleFrontier3.GetSymbolSilverFlagIndex(fac)))
                count++;
            if (emerald.GetEventFlag(BattleFrontier3.GetSymbolGoldFlagIndex(fac)))
                count++;
        }

        return count;
    }

    public static HashSet<int> BuildRegionalSpeciesSet(GameManifest manifest, HashSet<int>? johtoExtras = null)
    {
        if (manifest.RegionalSpeciesIds.Count > 0)
            return manifest.RegionalSpeciesIds.ToHashSet();

        if (string.Equals(manifest.RegionalDexName, "Kanto", StringComparison.OrdinalIgnoreCase))
            return Enumerable.Range(1, 151).ToHashSet();

        // Default Johto (HG/SS): #001-#251 + 5 Gen 4 Johto evolutions
        var set = Enumerable.Range(1, 251).ToHashSet();
        var extras = johtoExtras ?? manifest.JohtoDexExtraSpeciesIds.ToHashSet();
        foreach (int id in extras)
            set.Add(id);
        return set;
    }

    private static EvaluationResult EvaluateItem(EvalContext ctx, CategoryDefinition category, ChecklistItem item)
    {
        if (item.Unverified || item.Rule is null)
        {
            return new EvaluationResult
            {
                ItemId = item.Id,
                Title = item.Title,
                Description = item.Description,
                CategoryId = category.Id,
                CategoryName = category.Name,
                Tier = item.Tier,
                Group = item.Group,
                IsTrainerCardStar = item.IsTrainerCardStar,
                StarIndex = item.StarIndex,
                IsDone = false,
                IsUnverified = true,
                UnverifiedReason = item.UnverifiedReason ?? "Save offset or flag cannot be verified directly from PKHeX.Core metadata.",
                Current = 0,
                Target = 1,
                DisplayProgress = "Unverified",
                DetailNote = item.UnverifiedReason,
                SpriteSpeciesId = item.SpriteSpeciesId,
                SpriteShiny = item.SpriteShiny,
                BadgeSprite = item.BadgeSprite,
                ItemSprite = item.ItemSprite,
            };
        }

        var eval = EvaluateRule(ctx, item.Rule);

        return new EvaluationResult
        {
            ItemId = item.Id,
            Title = item.Title,
            Description = item.Description,
            CategoryId = category.Id,
            CategoryName = category.Name,
            Tier = item.Tier,
            Group = item.Group,
            IsTrainerCardStar = item.IsTrainerCardStar,
            StarIndex = item.StarIndex,
            IsDone = eval.IsDone,
            IsUnverified = false,
            Current = eval.Current,
            Target = eval.Target,
            DisplayProgress = eval.DisplayProgress,
            DetailNote = eval.DetailNote,
            SpriteSpeciesId = item.SpriteSpeciesId,
            SpriteShiny = item.SpriteShiny,
            BadgeSprite = item.BadgeSprite,
            ItemSprite = item.ItemSprite,
        };
    }

    private static RuleEval EvaluateRule(EvalContext ctx, CheckRule rule)
    {
        return rule.Type.ToLowerInvariant() switch
        {
            "event_flag" => EvalEventFlag(ctx, rule),
            "event_work" => EvalEventWork(ctx, rule),
            "badge" => EvalBadge(ctx, rule),
            "hall_of_fame" => EvalHallOfFame(ctx, rule),
            "pokedex_count" => EvalPokedexCount(ctx, rule),
            "pokedex_species" => EvalPokedexSpecies(ctx, rule),
            "pokemon_scan" => EvalPokemonScan(ctx, rule),
            "battle_frontier" => EvalBattleFrontier(ctx, rule),
            "pokeathlon" => EvalPokeathlon(ctx, rule),
            "bag_item" => EvalBagItem(ctx, rule),
            "game_record" => EvalGameRecord(ctx, rule),
            "museum_paintings" => EvalMuseumPaintings(ctx, rule),
            "joyful_minigames" => EvalJoyfulMinigames(ctx, rule),
            "trainer_hill" => EvalTrainerHill(ctx, rule),
            "decoration" => EvalDecoration(ctx, rule),
            "underground" => EvalUnderground(ctx, rule),
            "poketch" => EvalPoketch(ctx, rule),
            "villa_furniture" => EvalVillaFurniture(ctx, rule),
            "battle_subway" => EvalBattleSubway(ctx, rule),
            "musical_props" => EvalMusicalProps(ctx, rule),
            "entralink" => EvalEntralink(ctx, rule),
            "medal" => EvalMedal(ctx, rule),
            "pwt" => EvalPwt(ctx, rule),
            "join_avenue" => EvalJoinAvenue(ctx, rule),
            "key_system" => EvalKeySystem(ctx, rule),
            "gen1_misc" => EvalGen1Misc(ctx, rule),
            "gen2_misc" => EvalGen2Misc(ctx, rule),
            "battle_maison" => EvalBattleMaison(ctx, rule),
            "opowers" => EvalOPowers(ctx, rule),
            "super_training" => EvalSuperTraining(ctx, rule),
            "gen6_misc" => EvalGen6Misc(ctx, rule),
            "passport_stamp" => EvalPassportStamp(ctx, rule),
            "mega_unlocked" => EvalMegaUnlocked(ctx),
            "battle_tree" => EvalBattleTree(ctx, rule),
            "poke_finder" => EvalPokeFinder(ctx, rule),
            "zygarde_cells" => EvalZygardeCells(ctx, rule),
            "festival_plaza" => EvalFestivalPlaza(ctx, rule),
            "mantine_surf" => EvalMantineSurf(ctx, rule),
            "swsh_card" => EvalSwshCard(ctx, rule),
            "pla_research_points" => EvalPlaResearchPoints(ctx, rule),
            "pla_dex_complete" => EvalPlaDexComplete(ctx, rule),
            "pla_dex_perfect" => EvalPlaDexPerfect(ctx, rule),
            "pla_solitude" => EvalPlaSolitude(ctx, rule),
            "sv_bbq" => EvalSvBbq(ctx, rule),
            "za_royale" => EvalZaRoyale(ctx, rule),
            "composite" => EvalComposite(ctx, rule),
            _ => new RuleEval(false, 0, 1, "Unsupported rule", $"Unknown rule type '{rule.Type}'"),
        };
    }

    private static RuleEval EvalEventFlag(EvalContext ctx, CheckRule rule)
    {
        int flagId = rule.FlagId ?? -1;
        bool expected = rule.Expected ?? true;

        bool actual;
        if (ctx.Sav is SAV7 sav7)
        {
            if (flagId < 0 || flagId >= sav7.EventWork.EventFlagCount)
                return new RuleEval(false, 0, 1, "Invalid flag", $"Flag {flagId} out of range");
            actual = sav7.EventWork.GetEventFlag(flagId);
        }
        else if (ctx.Sav is SAV6 sav6)
        {
            if (flagId < 0 || flagId >= sav6.EventWork.EventFlagCount)
                return new RuleEval(false, 0, 1, "Invalid flag", $"Flag {flagId} out of range");
            actual = sav6.EventWork.GetEventFlag(flagId);
        }
        else if (ctx.Sav is SAV5 sav5)
        {
            if (flagId < 0 || flagId >= sav5.EventWork.EventFlagCount)
                return new RuleEval(false, 0, 1, "Invalid flag", $"Flag {flagId} out of range");
            actual = sav5.EventWork.GetEventFlag(flagId);
        }
        else if (ctx.Sav is SAV4 sav4)
        {
            if (flagId < 0 || flagId >= sav4.EventFlagCount)
                return new RuleEval(false, 0, 1, "Invalid flag", $"Flag {flagId} out of range");
            actual = sav4.GetEventFlag(flagId);
        }
        else if (ctx.Sav is SAV3 sav3)
        {
            if (flagId < 0 || flagId >= sav3.EventFlagCount)
                return new RuleEval(false, 0, 1, "Invalid flag", $"Flag {flagId} out of range");
            actual = sav3.GetEventFlag(flagId);
        }
        else if (ctx.Sav is SAV2 sav2)
        {
            if (flagId < 0 || flagId >= sav2.EventFlagCount)
                return new RuleEval(false, 0, 1, "Invalid flag", $"Flag {flagId} out of range");
            actual = sav2.GetEventFlag(flagId);
        }
        else if (ctx.Sav is SAV1 sav1)
        {
            if (flagId < 0 || flagId >= sav1.EventFlagCount)
                return new RuleEval(false, 0, 1, "Invalid flag", $"Flag {flagId} out of range");
            actual = sav1.GetEventFlag(flagId);
        }
        else
        {
            return new RuleEval(false, 0, 1, "Unsupported");
        }

        bool done = actual == expected;
        return new RuleEval(done, done ? 1 : 0, 1, done ? "Done" : "Not Done");
    }

    private static RuleEval EvalEventWork(EvalContext ctx, CheckRule rule)
    {
        int workId = rule.WorkId ?? -1;
        int actual;

        if (ctx.Sav is SAV7 sav7)
        {
            if (workId < 0 || workId >= sav7.EventWork.EventWorkCount)
                return new RuleEval(false, 0, 1, "Invalid work", $"Work {workId} out of range");
            actual = sav7.EventWork.GetWork(workId);
        }
        else if (ctx.Sav is SAV6 sav6)
        {
            if (workId < 0 || workId >= sav6.EventWork.EventWorkCount)
                return new RuleEval(false, 0, 1, "Invalid work", $"Work {workId} out of range");
            actual = sav6.EventWork.GetWork(workId);
        }
        else if (ctx.Sav is SAV5 sav5)
        {
            if (workId < 0 || workId >= sav5.EventWork.EventWorkCount)
                return new RuleEval(false, 0, 1, "Invalid work", $"Work {workId} out of range");
            actual = sav5.EventWork.GetWork(workId);
        }
        else if (ctx.Sav is SAV4 sav4)
        {
            if (workId < 0 || workId >= sav4.EventWorkCount)
                return new RuleEval(false, 0, 1, "Invalid work", $"Work {workId} out of range");
            actual = sav4.GetWork(workId);
        }
        else if (ctx.Sav is SAV3 sav3)
        {
            if (workId < 0 || workId >= sav3.EventWorkCount)
                return new RuleEval(false, 0, 1, "Invalid work", $"Work {workId} out of range");
            actual = sav3.GetWork(workId);
        }
        else if (ctx.Sav is SAV2 sav2)
        {
            if (workId < 0 || workId >= sav2.EventWorkCount)
                return new RuleEval(false, 0, 1, "Invalid work", $"Work {workId} out of range");
            actual = sav2.GetWork(workId);
        }
        else if (ctx.Sav is SAV1 sav1)
        {
            if (workId < 0 || workId >= sav1.EventWorkCount)
                return new RuleEval(false, 0, 1, "Invalid work", $"Work {workId} out of range");
            actual = sav1.GetWork(workId);
        }
        else
        {
            return new RuleEval(false, 0, 1, "Unsupported");
        }

        int expected = rule.Value ?? 1;
        string op = (rule.Op ?? "eq").ToLowerInvariant();

        bool done = op switch
        {
            "eq" or "==" => actual == expected,
            "neq" or "!=" => actual != expected,
            "gte" or ">=" => actual >= expected,
            "gt" or ">" => actual > expected,
            "lte" or "<=" => actual <= expected,
            "lt" or "<" => actual < expected,
            _ => actual == expected,
        };

        int target = Math.Max(1, rule.Target ?? expected);
        int current = done ? target : Math.Clamp(actual, 0, target);
        string display = target == 1
            ? (done ? "Done" : "Not Done")
            : FormatRatio(current, target, rule.Unit);

        return new RuleEval(done, current, target, display);
    }

    private static RuleEval EvalHallOfFame(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is SAV8BS bs)
        {
            bool cleared = bs.MyStatus.GameClear;
            return new RuleEval(cleared, cleared ? 1 : 0, 1, cleared ? "Entered" : "Not Entered");
        }

        if (ctx.Sav is SAV7 sav7)
        {
            bool cleared = (sav7.Misc.Stamps & (1u << (int)Stamp7.IslandChallengeCompletion)) != 0
                || sav7.EventWork.Fame.First1 != 0
                || sav7.SecondsToFame > 0;
            if (!cleared && rule.FlagId is int fid && fid >= 0 && fid < sav7.EventWork.EventFlagCount)
                cleared = sav7.EventWork.GetEventFlag(fid);

            return new RuleEval(cleared, cleared ? 1 : 0, 1, cleared ? "Entered" : "Not Entered");
        }

        if (ctx.Sav is SAV6 sav6)
        {
            bool cleared = sav6.SecondsToFame > 0;
            if (!cleared && rule.FlagId is int fid && fid >= 0 && fid < sav6.EventWork.EventFlagCount)
                cleared = sav6.EventWork.GetEventFlag(fid);

            return new RuleEval(cleared, cleared ? 1 : 0, 1, cleared ? "Entered" : "Not Entered");
        }

        if (ctx.Sav is SAV5 sav5)
        {
            bool cleared = sav5.AdventureInfo.SecondsToFame > 0;
            if (!cleared && rule.FlagId is int fid && fid >= 0 && fid < sav5.EventWork.EventFlagCount)
                cleared = sav5.EventWork.GetEventFlag(fid);

            return new RuleEval(cleared, cleared ? 1 : 0, 1, cleared ? "Entered" : "Not Entered");
        }

        if (ctx.Sav is SAV4 sav4)
        {
            bool cleared = sav4.GameClear;
            if (!cleared && rule.FlagId is int fid && fid >= 0 && fid < sav4.EventFlagCount)
                cleared = sav4.GetEventFlag(fid);

            return new RuleEval(cleared, cleared ? 1 : 0, 1, cleared ? "Entered" : "Not Entered");
        }

        if (ctx.Sav is SAV3 sav3)
        {
            bool cleared = false;
            if (rule.FlagId is int fid && fid >= 0 && fid < sav3.EventFlagCount && sav3.GetEventFlag(fid))
                cleared = true;

            if (!cleared && sav3.GetRecord((int)RecID3RuSa.ENTERED_HOF) > 0)
                cleared = true;

            if (!cleared)
            {
                try
                {
                    var entries = HallFame3Entry.GetEntries(sav3);
                    cleared = entries.Any(e => e.Team.Any(m => m.Species > 0));
                }
                catch
                {
                    // Ignore malformed HoF sector on synthetic test saves.
                }
            }

            return new RuleEval(cleared, cleared ? 1 : 0, 1, cleared ? "Entered" : "Not Entered");
        }

        if (ctx.Sav is SAV2 sav2)
        {
            bool cleared = rule.FlagId is int fid && fid >= 0 && fid < sav2.EventFlagCount && sav2.GetEventFlag(fid);
            return new RuleEval(cleared, cleared ? 1 : 0, 1, cleared ? "Entered" : "Not Entered");
        }

        if (ctx.Sav is SAV1 sav1)
        {
            bool cleared = sav1.HallOfFameCount > 0;
            return new RuleEval(cleared, cleared ? 1 : 0, 1, cleared ? "Entered" : "Not Entered");
        }

        return new RuleEval(false, 0, 1, "Not Entered");
    }

    private static RuleEval EvalBadge(EvalContext ctx, CheckRule rule)
    {
        string region = (rule.Region ?? "all").ToLowerInvariant();

        if (ctx.Sav is SAV4HGSS or SAV2)
        {
            byte johtoMask = ctx.Sav is SAV4HGSS hgss ? hgss.Badges : (byte)(((SAV2)ctx.Sav).Badges & 0xFF);
            byte kantoMask = ctx.Sav is SAV4HGSS hgss2 ? (byte)hgss2.Badges16 : (byte)((((SAV2)ctx.Sav).Badges >> 8) & 0xFF);

            if (rule.BitIndex is int bit)
            {
                bool earned = region switch
                {
                    "johto" => bit is >= 0 and < 8 && ((johtoMask >> bit) & 1) != 0,
                    "kanto" => bit is >= 0 and < 8 && ((kantoMask >> bit) & 1) != 0,
                    _ => bit switch
                    {
                        >= 0 and < 8 => ((johtoMask >> bit) & 1) != 0,
                        >= 8 and < 16 => ((kantoMask >> (bit - 8)) & 1) != 0,
                        _ => false,
                    },
                };

                return new RuleEval(earned, earned ? 1 : 0, 1, earned ? "Earned" : "Missing");
            }

            int count = region switch
            {
                "johto" => BitOperations.PopCount(johtoMask),
                "kanto" => BitOperations.PopCount(kantoMask),
                _ => BitOperations.PopCount(johtoMask) + BitOperations.PopCount(kantoMask),
            };
            int target = rule.Target ?? (region == "all" ? 16 : 8);
            bool done = count >= target;
            return new RuleEval(done, Math.Min(count, target), target, FormatRatio(count, target, rule.Unit ?? "badges"));
        }

        byte mask = ctx.Sav switch
        {
            SAV8SWSH swsh => (byte)(swsh.Badges & 0xFF),
            SAV8BS bs => (byte)((1 << Math.Clamp((int)bs.MyStatus.BadgeCount, 0, 8)) - 1),
            SAV6 sav6 => (byte)(sav6.Badges & 0xFF),
            SAV5 sav5 => (byte)(sav5.Misc.Badges & 0xFF),
            SAV4 sav4 => sav4.Badges,
            SAV3 sav3 => (byte)(sav3.Badges & 0xFF),
            SAV1 sav1 => (byte)(sav1.Badges & 0xFF),
            _ => 0,
        };

        if (rule.BitIndex is int singleBit)
        {
            bool earned = singleBit is >= 0 and < 8 && ((mask >> singleBit) & 1) != 0;
            return new RuleEval(earned, earned ? 1 : 0, 1, earned ? "Earned" : "Missing");
        }

        int badgeCount = BitOperations.PopCount(mask);
        int badgeTarget = rule.Target ?? 8;
        bool allDone = badgeCount >= badgeTarget;
        return new RuleEval(allDone, Math.Min(badgeCount, badgeTarget), badgeTarget, FormatRatio(badgeCount, badgeTarget, rule.Unit ?? "badges"));
    }

    private static RuleEval EvalPokedexCount(EvalContext ctx, CheckRule rule)
    {
        string scope = (rule.Scope ?? "national_all").ToLowerInvariant();
        bool checkSeen = string.Equals(rule.Mode, "seen", StringComparison.OrdinalIgnoreCase);

        if (scope == "unown_forms")
        {
            int forms = CountUnownForms(ctx.Sav);
            int target = rule.Target ?? 28;
            bool done = forms >= target;
            string? unownNote = ctx.Sav is SAV3
                ? "Counts distinct Unown forms stored in Party & PC Boxes"
                : null;
            return new RuleEval(done, forms, target, FormatRatio(forms, target, rule.Unit ?? "forms"), unownNote);
        }

        if (scope == "seasonal_forms")
        {
            int forms = 0;
            if (ctx.Sav is SAV5 sav5)
            {
                foreach (ushort sp in new ushort[] { 585, 586 })
                {
                    var (startIndex, formCount) = sav5.Zukan.GetFormIndex(sp);
                    for (int f = 0; f < formCount; f++)
                    {
                        if (sav5.Zukan.GetFormSeen(startIndex + f, false) || sav5.Zukan.GetFormSeen(startIndex + f, true))
                            forms++;
                    }
                }
            }

            int target = rule.Target ?? 8;
            bool done = forms >= target;
            return new RuleEval(done, Math.Min(forms, target), target, FormatRatio(forms, target, rule.Unit ?? "forms"), "Spring, Summer, Autumn, Winter for Deerling & Sawsbuck");
        }

        if (rule.SpeciesIds is { Count: > 0 } customIds)
        {
            int customCount = 0;
            foreach (int spId in customIds)
            {
                if (spId < 1 || spId > ctx.Manifest.MaxSpeciesId)
                    continue;
                ushort sp = (ushort)spId;
                bool caught = IsSpeciesCaught(ctx.Sav, sp);
                bool matched = checkSeen ? (ctx.Sav.GetSeen(sp) || caught) : caught;
                if (matched)
                    customCount++;
            }

            int customTarget = rule.Target ?? customIds.Count;
            bool customDone = customCount >= customTarget;
            int customRemaining = customTarget - Math.Min(customCount, customTarget);
            string customNote = customDone ? "Complete" : $"{customRemaining} remaining";
            return new RuleEval(customDone, Math.Min(customCount, customTarget), customTarget, FormatRatio(customCount, customTarget, rule.Unit), customNote);
        }

        int maxSpecies = ctx.Manifest.MaxSpeciesId;
        int count = 0;
        int defaultTarget = 0;

        for (ushort species = 1; species <= maxSpecies; species++)
        {
            bool inScope = scope switch
            {
                "national_official" or "national_705" or "national_636" or "national_484" or "national_380" => !ctx.Mythicals.Contains(species),
                "national_all" or "national_721" or "national_649" or "national_493" or "national_386" => true,
                "regional" or "regional_official" or "regional_non_mythical" => ctx.RegionalSpecies.Contains(species) && !ctx.Mythicals.Contains(species),
                "regional_all" => ctx.RegionalSpecies.Contains(species),
                "hoenn_oras_210" => ctx.RegionalSpecies.Contains(species) && species != 385,
                "kanto_150" => species <= 150,
                "kanto_151" => species <= 151,
                "johto_256" => species <= 251 || ctx.JohtoExtras.Contains(species),
                "johto_254" => (species <= 251 || ctx.JohtoExtras.Contains(species)) && species is not (151 or 251),
                _ => true,
            };

            if (!inScope)
                continue;

            defaultTarget++;
            bool caught = IsSpeciesCaught(ctx.Sav, species);
            bool matched = checkSeen
                ? (ctx.Sav.GetSeen(species) || caught)
                : caught;
            if (matched)
                count++;
        }

        int finalTarget = rule.Target ?? defaultTarget;
        bool isDone = count >= finalTarget;
        int remaining = finalTarget - Math.Min(count, finalTarget);
        string note = isDone
            ? "Complete"
            : scope is "national_official" or "national_705" or "national_636" or "national_484" or "national_380" or "regional" or "regional_official" or "regional_non_mythical"
                ? $"{remaining} non-Mythical remaining"
                : $"{remaining} remaining";

        return new RuleEval(isDone, Math.Min(count, finalTarget), finalTarget, FormatRatio(count, finalTarget, rule.Unit), note);
    }

    private static RuleEval EvalPokedexSpecies(EvalContext ctx, CheckRule rule)
    {
        int id = rule.SpeciesId ?? 0;
        if (id < 1 || id > ctx.Manifest.MaxSpeciesId)
            return new RuleEval(false, 0, 1, "Invalid species");

        ushort species = (ushort)id;
        bool checkSeen = string.Equals(rule.Mode, "seen", StringComparison.OrdinalIgnoreCase);
        bool caught = IsSpeciesCaught(ctx.Sav, species);
        bool seen = ctx.Sav.GetSeen(species);
        bool done = checkSeen ? (seen || caught) : caught;

        string status = caught ? "Caught" : seen ? "Seen Only" : "Missing";
        return new RuleEval(done, done ? 1 : 0, 1, status);
    }

    private static RuleEval EvalPokemonScan(EvalContext ctx, CheckRule rule)
    {
        string scope = (rule.Scope ?? "party_and_boxes").ToLowerInvariant();
        string predicate = (rule.Predicate ?? "leaf_crown").ToLowerInvariant();

        IEnumerable<(PKM Pk, string Location)> pool = scope switch
        {
            "party" => ctx.AllPokemon.Where(p => p.IsParty).Select(p => (p.Pk, p.Location)),
            "boxes" => ctx.AllPokemon.Where(p => !p.IsParty).Select(p => (p.Pk, p.Location)),
            _ => ctx.AllPokemon.Select(p => (p.Pk, p.Location)),
        };

        switch (predicate)
        {
            case "leaf_crown" or "shiny_leaves_5":
            {
                int target = rule.Target ?? 5;
                int bestLeaves = 0;
                bool anyCrown = false;
                string? bestHolder = null;

                foreach (var (mon, loc) in pool)
                {
                    if (mon is not PK4 pk)
                        continue;

                    int raw = pk.ShinyLeaf;
                    bool hasCrown = (raw & 0x20) != 0;
                    int leaves = BitOperations.PopCount((uint)(raw & 0x1F));
                    int effectiveLeaves = hasCrown ? 5 : leaves;

                    if (hasCrown && !anyCrown)
                    {
                        anyCrown = true;
                        bestLeaves = 5;
                        bestHolder = $"{GetPokemonDisplayName(ctx, pk)} ({loc})";
                    }
                    else if (!anyCrown && effectiveLeaves > bestLeaves)
                    {
                        bestLeaves = effectiveLeaves;
                        bestHolder = $"{GetPokemonDisplayName(ctx, pk)} ({loc})";
                    }
                }

                bool done = predicate == "leaf_crown"
                    ? (anyCrown || bestLeaves >= target)
                    : bestLeaves >= target;

                string display = anyCrown
                    ? $"5 / {target} (Crown)"
                    : FormatRatio(bestLeaves, target, rule.Unit ?? "leaves");

                string? note = bestHolder is not null
                    ? (anyCrown ? $"Crown holder: {bestHolder}" : $"Closest: {bestHolder} ({bestLeaves}/5 leaves)")
                    : "No Pokémon with Shiny Leaves found yet";

                return new RuleEval(done, bestLeaves, target, display, note);
            }

            case "shiny_any" or "shiny_count":
            {
                int count = pool.Count(p => p.Pk.IsShiny);
                int target = rule.Target ?? 1;
                bool done = count >= target;
                return new RuleEval(done, Math.Min(count, target), target, FormatRatio(count, target, rule.Unit ?? "shiny"));
            }

            case "level_100":
            {
                int count = pool.Count(p => p.Pk.CurrentLevel >= 100);
                int target = rule.Target ?? 1;
                bool done = count >= target;
                return new RuleEval(done, Math.Min(count, target), target, FormatRatio(count, target, rule.Unit ?? "Lv.100"));
            }

            case "legend_ribbon":
            {
                int count = pool.Count(p => p.Pk is PK4 pk4 && pk4.RibbonLegend);
                int target = rule.Target ?? 1;
                bool done = count >= target;
                return new RuleEval(done, Math.Min(count, target), target, done ? "Earned" : "Not Earned");
            }

            case "g3_contest_ribbons":
            {
                // Max rank (0..4) per category across all owned Gen 3 Pokémon (20 total ribbons).
                int cool = 0, beauty = 0, cute = 0, smart = 0, tough = 0;
                foreach (var (mon, _) in pool)
                {
                    if (mon is not PK3 pk3) continue;
                    cool = Math.Max(cool, Math.Min(4, (int)pk3.RibbonCountG3Cool));
                    beauty = Math.Max(beauty, Math.Min(4, (int)pk3.RibbonCountG3Beauty));
                    cute = Math.Max(cute, Math.Min(4, (int)pk3.RibbonCountG3Cute));
                    smart = Math.Max(smart, Math.Min(4, (int)pk3.RibbonCountG3Smart));
                    tough = Math.Max(tough, Math.Min(4, (int)pk3.RibbonCountG3Tough));
                }

                int total = cool + beauty + cute + smart + tough;
                int target = rule.Target ?? 20;
                bool done = total >= target;
                string note = $"Cool {cool}/4 · Beauty {beauty}/4 · Cute {cute}/4 · Smart {smart}/4 · Tough {tough}/4";
                return new RuleEval(done, Math.Min(total, target), target, FormatRatio(total, target, rule.Unit ?? "ribbons"), note);
            }

            case "g3_artist_ribbon":
            {
                int count = pool.Count(p => p.Pk is PK3 pk3 && pk3.RibbonArtist);
                int target = rule.Target ?? 1;
                bool done = count >= target;
                return new RuleEval(done, Math.Min(count, target), target, done ? "Earned" : "Not Earned");
            }

            case "g4_contest_ribbons":
            {
                // Track unique Super Contest ribbons across Cool/Beauty/Cute/Smart/Tough x Normal/Great/Ultra/Master (20 total).
                var earned = new HashSet<string>();
                foreach (var (mon, _) in pool)
                {
                    if (mon is not PK4 pk4) continue;
                    if (pk4.RibbonG4Cool) earned.Add("Cool1");
                    if (pk4.RibbonG4CoolGreat) earned.Add("Cool2");
                    if (pk4.RibbonG4CoolUltra) earned.Add("Cool3");
                    if (pk4.RibbonG4CoolMaster) earned.Add("Cool4");
                    if (pk4.RibbonG4Beauty) earned.Add("Beauty1");
                    if (pk4.RibbonG4BeautyGreat) earned.Add("Beauty2");
                    if (pk4.RibbonG4BeautyUltra) earned.Add("Beauty3");
                    if (pk4.RibbonG4BeautyMaster) earned.Add("Beauty4");
                    if (pk4.RibbonG4Cute) earned.Add("Cute1");
                    if (pk4.RibbonG4CuteGreat) earned.Add("Cute2");
                    if (pk4.RibbonG4CuteUltra) earned.Add("Cute3");
                    if (pk4.RibbonG4CuteMaster) earned.Add("Cute4");
                    if (pk4.RibbonG4Smart) earned.Add("Smart1");
                    if (pk4.RibbonG4SmartGreat) earned.Add("Smart2");
                    if (pk4.RibbonG4SmartUltra) earned.Add("Smart3");
                    if (pk4.RibbonG4SmartMaster) earned.Add("Smart4");
                    if (pk4.RibbonG4Tough) earned.Add("Tough1");
                    if (pk4.RibbonG4ToughGreat) earned.Add("Tough2");
                    if (pk4.RibbonG4ToughUltra) earned.Add("Tough3");
                    if (pk4.RibbonG4ToughMaster) earned.Add("Tough4");
                }

                int target = rule.Target ?? 20;
                bool done = earned.Count >= target;
                return new RuleEval(done, Math.Min(earned.Count, target), target, FormatRatio(earned.Count, target, rule.Unit ?? "ribbons"));
            }

            case "g4_master_contest_any" or "g4_master_contest_all":
            {
                var cats = new HashSet<string>();
                foreach (var (mon, _) in pool)
                {
                    if (mon is not PK4 pk4) continue;
                    if (pk4.RibbonG4CoolMaster) cats.Add("Cool");
                    if (pk4.RibbonG4BeautyMaster) cats.Add("Beauty");
                    if (pk4.RibbonG4CuteMaster) cats.Add("Cute");
                    if (pk4.RibbonG4SmartMaster) cats.Add("Smart");
                    if (pk4.RibbonG4ToughMaster) cats.Add("Tough");
                }

                int target = rule.Target ?? (predicate == "g4_master_contest_any" ? 1 : 5);
                bool done = cats.Count >= target;
                return new RuleEval(done, Math.Min(cats.Count, target), target, FormatRatio(cats.Count, target, rule.Unit ?? "master"));
            }

            case "ribbon_syndicate_10":
            {
                int best = 0;
                string? bestName = null;
                foreach (var (mon, loc) in pool)
                {
                    if (mon is not PK4 pk4) continue;
                    int rCount = pk4.RibbonCount;
                    if (rCount > best)
                    {
                        best = rCount;
                        bestName = $"{GetPokemonDisplayName(ctx, pk4)} ({loc})";
                    }
                }

                int target = rule.Target ?? 10;
                bool done = best >= target;
                string note = bestName is not null ? $"Most ribbons: {bestName} ({best})" : "No Pokémon with ribbons yet";
                return new RuleEval(done, Math.Min(best, target), target, FormatRatio(best, target, rule.Unit ?? "ribbons"), note);
            }

            case "gorgeous_royal_ribbons":
            {
                bool g = false, r = false, gr = false;
                foreach (var (mon, _) in pool)
                {
                    if (mon is not PK4 pk4) continue;
                    if (pk4.RibbonGorgeous) g = true;
                    if (pk4.RibbonRoyal) r = true;
                    if (pk4.RibbonGorgeousRoyal) gr = true;
                }

                int total = (g ? 1 : 0) + (r ? 1 : 0) + (gr ? 1 : 0);
                int target = rule.Target ?? 3;
                bool done = total >= target;
                return new RuleEval(done, total, target, FormatRatio(total, target, rule.Unit ?? "ribbons"));
            }

            case "footprint_ribbon":
            {
                bool any = pool.Any(p => p.Pk is PK4 pk4 && pk4.RibbonFootprint);
                return new RuleEval(any, any ? 1 : 0, 1, any ? "Earned" : "Not Earned");
            }

            case "ability_ribbon_21":
            {
                bool any = pool.Any(p => p.Pk is PK4 pk4 && pk4.RibbonAbility);
                return new RuleEval(any, any ? 1 : 0, 1, any ? "Earned" : "Not Earned");
            }

            case "great_ability_ribbon_49":
            {
                bool any = pool.Any(p => p.Pk is PK4 pk4 && pk4.RibbonAbilityGreat);
                return new RuleEval(any, any ? 1 : 0, 1, any ? "Earned" : "Not Earned");
            }

            case "g6_contest_star":
            {
                bool hasStar = false;
                string? starHolder = null;
                var cats = new HashSet<string>();
                foreach (var (mon, loc) in pool)
                {
                    if (mon is not PK6 pk6) continue;
                    if (pk6.RibbonMasterCoolness) cats.Add("Coolness");
                    if (pk6.RibbonMasterBeauty) cats.Add("Beauty");
                    if (pk6.RibbonMasterCuteness) cats.Add("Cuteness");
                    if (pk6.RibbonMasterCleverness) cats.Add("Cleverness");
                    if (pk6.RibbonMasterToughness) cats.Add("Toughness");

                    bool monAll5 = pk6.RibbonMasterCoolness && pk6.RibbonMasterBeauty && pk6.RibbonMasterCuteness
                        && pk6.RibbonMasterCleverness && pk6.RibbonMasterToughness;
                    if ((pk6.RibbonContestStar || monAll5) && !hasStar)
                    {
                        hasStar = true;
                        starHolder = $"{GetPokemonDisplayName(ctx, pk6)} ({loc})";
                    }
                }

                int target = rule.Target ?? 5;
                int current = hasStar ? target : Math.Min(cats.Count, target);
                bool done = hasStar || cats.Count >= target;
                string display = hasStar ? "Contest Star" : FormatRatio(cats.Count, target, rule.Unit ?? "master");
                string? note = starHolder is not null
                    ? $"Contest Star: {starHolder}"
                    : cats.Count > 0 ? $"Master ribbons: {string.Join(", ", cats)}" : "No Master Contest ribbons yet";
                return new RuleEval(done, current, target, display, note);
            }

            default:
                return new RuleEval(false, 0, 1, "Unknown predicate");
        }
    }

    private static RuleEval EvalBattleFrontier(EvalContext ctx, CheckRule rule)
    {
        string metric = (rule.Metric ?? string.Empty).ToLowerInvariant();
        string facility = (rule.Facility ?? "tower").ToLowerInvariant();

        if (metric is "tower_100_streak" or "tower_50_streak" or "tower_streak" or "tower_singles_streak" or "tower_doubles_streak")
        {
            var (singlesMax, singlesCur, doublesMax, doublesCur) = ReadBattleTowerStreaks(ctx.Sav);
            int singlesBest = Math.Max(singlesMax, singlesCur);
            int doublesBest = Math.Max(doublesMax, doublesCur);

            int best = metric switch
            {
                "tower_singles_streak" => singlesBest,
                "tower_doubles_streak" => doublesBest,
                _ => Math.Max(singlesBest, doublesBest),
            };

            int target = rule.Target ?? (metric == "tower_50_streak" ? 50 : 100);
            bool done = best >= target;
            string note = doublesMax > 0
                ? $"Singles max: {singlesMax} · Doubles max: {doublesMax}"
                : $"Best streak: {singlesBest}";
            return new RuleEval(done, Math.Min(best, target), target, FormatRatio(best, target, rule.Unit ?? "wins"), note);
        }

        // Gen 3 Emerald Battle Frontier Symbols (7 Silver + 7 Gold)
        if (ctx.Sav is SAV3E emerald)
        {
            if (metric is "symbol_silver" or "symbol_gold")
            {
                var fac = ParseEmeraldFacility(facility);
                if (fac is null)
                    return new RuleEval(false, 0, 1, "Unknown facility");

                int flagIdx = metric == "symbol_gold"
                    ? BattleFrontier3.GetSymbolGoldFlagIndex(fac.Value)
                    : BattleFrontier3.GetSymbolSilverFlagIndex(fac.Value);
                bool earned = emerald.GetEventFlag(flagIdx);
                string label = earned
                    ? (metric == "symbol_gold" ? "Gold Earned" : "Silver Earned")
                    : "Not Earned";
                return new RuleEval(earned, earned ? 1 : 0, 1, label);
            }

            if (metric is "symbols_gold_total" or "symbols_silver_total" or "symbols_total")
            {
                int count = 0;
                for (int i = 0; i < 7; i++)
                {
                    var fac = (BattleFrontierFacility3)i;
                    if (metric is "symbols_silver_total" or "symbols_total" && emerald.GetEventFlag(BattleFrontier3.GetSymbolSilverFlagIndex(fac)))
                        count++;
                    if (metric is "symbols_gold_total" or "symbols_total" && emerald.GetEventFlag(BattleFrontier3.GetSymbolGoldFlagIndex(fac)))
                        count++;
                }

                int target = rule.Target ?? (metric == "symbols_total" ? 14 : 7);
                bool done = count >= target;
                return new RuleEval(done, Math.Min(count, target), target, FormatRatio(count, target, rule.Unit ?? "symbols"));
            }
        }

        // Gen 4 Platinum / HGSS Battle Frontier Prints (5 Silver + 5 Gold)
        if (ctx.Sav is SAV4 sav4 && (sav4 is SAV4Pt or SAV4HGSS))
        {
            int printWorkStart = sav4 is SAV4Pt ? PrintWorkStartPt : PrintWorkStartHgss;

            if (metric is "print_silver" or "print_gold")
            {
                int offset = facility switch
                {
                    "tower" => 0,
                    "factory" => 1,
                    "hall" => 2,
                    "castle" => 3,
                    "arcade" => 4,
                    _ => -1,
                };

                if (offset < 0)
                    return new RuleEval(false, 0, 1, "Unknown facility");

                var status = (BattleFrontierPrintStatus4)sav4.GetWork(printWorkStart + offset);
                bool wantGold = metric == "print_gold";
                bool earned = wantGold
                    ? status >= BattleFrontierPrintStatus4.SecondReceived
                    : status >= BattleFrontierPrintStatus4.FirstReceived;

                string statusText = status switch
                {
                    BattleFrontierPrintStatus4.SecondReceived => "Gold Print Earned",
                    BattleFrontierPrintStatus4.SecondReady => "Silver Earned · Gold Ready",
                    BattleFrontierPrintStatus4.FirstReceived => "Silver Print Earned",
                    BattleFrontierPrintStatus4.FirstReady => "Silver Match Ready",
                    _ => "Not Earned",
                };

                string display = earned
                    ? (wantGold ? "Gold Earned" : "Silver Earned")
                    : (wantGold && status == BattleFrontierPrintStatus4.SecondReady ? "Challenge Ready" :
                       !wantGold && status == BattleFrontierPrintStatus4.FirstReady ? "Challenge Ready" : "Not Earned");

                return new RuleEval(earned, earned ? 1 : 0, 1, display, statusText);
            }

            if (metric == "prints_total")
            {
                int count = 0;
                for (int i = 0; i < 5; i++)
                {
                    var status = (BattleFrontierPrintStatus4)sav4.GetWork(printWorkStart + i);
                    if (status >= BattleFrontierPrintStatus4.FirstReceived) count++;
                    if (status >= BattleFrontierPrintStatus4.SecondReceived) count++;
                }

                int target = rule.Target ?? 10;
                bool done = count >= target;
                return new RuleEval(done, count, target, FormatRatio(count, target, rule.Unit ?? "prints"));
            }
        }

        return new RuleEval(false, 0, 1, "Unknown metric");
    }

    private static BattleFrontierFacility3? ParseEmeraldFacility(string name) => name switch
    {
        "tower" => BattleFrontierFacility3.Tower,
        "dome" => BattleFrontierFacility3.Dome,
        "palace" => BattleFrontierFacility3.Palace,
        "arena" => BattleFrontierFacility3.Arena,
        "factory" => BattleFrontierFacility3.Factory,
        "pike" => BattleFrontierFacility3.Pike,
        "pyramid" => BattleFrontierFacility3.Pyramid,
        _ => null,
    };

    private static RuleEval EvalPokeathlon(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV4HGSS hgss)
            return new RuleEval(false, 0, 1, "Unsupported");

        var pa = hgss.Pokeathlon;
        string metric = (rule.Metric ?? string.Empty).ToLowerInvariant();

        switch (metric)
        {
            case "records_10_beaten":
            {
                int beaten = 0;
                var missing = new List<string>();
                foreach (var evt in PokeathlonEvents)
                {
                    if (HasBeatenFirstPlaceRecord(pa, evt))
                        beaten++;
                    else
                        missing.Add(evt.Name);
                }

                int target = rule.Target ?? 10;
                bool done = beaten >= target;
                string note = done
                    ? "All 10 event 1st-place records beaten"
                    : $"Remaining ({missing.Count}): {string.Join(", ", missing.Take(4))}{(missing.Count > 4 ? "…" : "")}";
                return new RuleEval(done, beaten, target, FormatRatio(beaten, target, rule.Unit ?? "events"), note);
            }

            case "solidarity_trophies":
            {
                int trophies = 0;
                var courseNotes = new List<string>(5);
                for (PokeathlonStat4 stat = 0; stat < PokeathlonStat4.Count; stat++)
                {
                    ushort best = pa.GetCourseRecord(stat).ScoreMax;
                    if (best >= 420) trophies++;
                    if (best >= 450) trophies++;
                    courseNotes.Add($"{stat}:{best}");
                }

                int target = rule.Target ?? 10;
                bool done = trophies >= target;
                return new RuleEval(done, trophies, target, FormatRatio(trophies, target, rule.Unit ?? "trophies"), string.Join(" · ", courseNotes));
            }

            case "trust_trophies":
            {
                int medalists = CountMedalistSpecies(pa, ctx.Manifest.MaxSpeciesId);
                int trophies = TrustRoomThresholds.Count(t => medalists >= t);
                int target = rule.Target ?? 10;
                bool done = trophies >= target;
                int? next = TrustRoomThresholds.FirstOrDefault(t => medalists < t);
                string note = done
                    ? $"{medalists} Medalist species (all 10 Trust trophies earned)"
                    : $"{medalists} Medalist species · next trophy at {next}";
                return new RuleEval(done, trophies, target, FormatRatio(trophies, target, rule.Unit ?? "trophies"), note);
            }

            case "potential_trophies":
            {
                int trophies = 0;
                var missing = new List<string>();
                foreach (var evt in PokeathlonEvents)
                {
                    if (HasEarnedMasteryTrophy(pa, evt))
                        trophies++;
                    else
                        missing.Add(evt.Name);
                }

                int target = rule.Target ?? 10;
                bool done = trophies >= target;
                string note = done
                    ? "All 10 Mastery records achieved"
                    : $"Remaining ({missing.Count}): {string.Join(", ", missing.Take(4))}{(missing.Count > 4 ? "…" : "")}";
                return new RuleEval(done, trophies, target, FormatRatio(trophies, target, rule.Unit ?? "trophies"), note);
            }

            case "friendship_trophies":
            {
                uint globalScore = pa.CalculateGlobalScore();
                int trophies = Pokeathlon4.CalculateFriendshipTrophyCount(globalScore);
                int target = rule.Target ?? 10;
                bool done = trophies >= target;
                string note = $"Global Pokéathlon Score: {globalScore:N0} / 4,500";
                return new RuleEval(done, trophies, target, FormatRatio(trophies, target, rule.Unit ?? "trophies"), note);
            }

            case "total_trophies":
            {
                int solidarity = EvalPokeathlon(ctx, new CheckRule { Type = "pokeathlon", Metric = "solidarity_trophies" }).Current;
                int trust = EvalPokeathlon(ctx, new CheckRule { Type = "pokeathlon", Metric = "trust_trophies" }).Current;
                int potential = EvalPokeathlon(ctx, new CheckRule { Type = "pokeathlon", Metric = "potential_trophies" }).Current;
                int friendship = EvalPokeathlon(ctx, new CheckRule { Type = "pokeathlon", Metric = "friendship_trophies" }).Current;
                int total = solidarity + trust + potential + friendship;
                int target = rule.Target ?? 40;
                bool done = total >= target;
                string note = $"Solidarity {solidarity}/10 · Trust {trust}/10 · Potential {potential}/10 · Friendship {friendship}/10";
                return new RuleEval(done, total, target, FormatRatio(total, target, rule.Unit ?? "trophies"), note);
            }

            case "global_score":
            {
                int score = (int)Math.Min(int.MaxValue, pa.CalculateGlobalScore());
                int target = rule.Target ?? 4500;
                bool done = score >= target;
                return new RuleEval(done, Math.Min(score, target), target, $"{score:N0} / {target:N0} pts");
            }

            case "medalist_species":
            {
                int medalists = CountMedalistSpecies(pa, ctx.Manifest.MaxSpeciesId);
                int target = rule.Target ?? 200;
                bool done = medalists >= target;
                return new RuleEval(done, Math.Min(medalists, target), target, FormatRatio(medalists, target, rule.Unit ?? "species"));
            }

            case "data_cards":
            {
                int cards = BitOperations.PopCount(pa.FlagsDataCard & Pokeathlon4.DataCardAllObtained);
                int target = rule.Target ?? 27;
                bool done = cards >= target;
                return new RuleEval(done, cards, target, FormatRatio(cards, target, rule.Unit ?? "cards"));
            }

            default:
                return new RuleEval(false, 0, 1, "Unknown metric");
        }
    }

    private static RuleEval EvalBagItem(EvalContext ctx, CheckRule rule)
    {
        InventoryType pouchType = (rule.Pouch ?? "items").ToLowerInvariant() switch
        {
            "tmhms" => InventoryType.TMHMs,
            "key_items" or "keyitems" => InventoryType.KeyItems,
            "zcrystals" => InventoryType.ZCrystals,
            "medicine" => InventoryType.Medicine,
            "balls" => InventoryType.Balls,
            "berries" => InventoryType.Berries,
            "battle_items" => InventoryType.BattleItems,
            "mail" => InventoryType.MailItems,
            "pc_items" => InventoryType.PCItems,
            _ => InventoryType.Items,
        };

        var ownedIds = new HashSet<int>();
        IReadOnlyList<InventoryPouch> pouches = [];
        try
        {
            pouches = ctx.Sav.Inventory.Pouches;
        }
        catch
        {
            // Blank synthetic SCBlock saves (e.g. uninitialized SAV8LA) may lack pouch blocks.
        }
        var matchingPouch = pouches.FirstOrDefault(p => p.Type == pouchType);
        if (matchingPouch is not null)
        {
            foreach (var item in matchingPouch.Items)
            {
                if (item.Index > 0 && item.Count > 0)
                    ownedIds.Add(item.Index);
            }
        }

        // In Gen 3, players can also store items in PC Storage (InventoryType.PCItems).
        // Across all gens, also count items currently held by Party/PC Pokémon (e.g. equipped Mega Stones).
        if (pouchType == InventoryType.Items)
        {
            var pcPouch = pouches.FirstOrDefault(p => p.Type == InventoryType.PCItems);
            if (pcPouch is not null)
            {
                foreach (var item in pcPouch.Items)
                {
                    if (item.Index > 0 && item.Count > 0)
                        ownedIds.Add(item.Index);
                }
            }

            foreach (var mon in ctx.AllPokemon)
            {
                if (mon.Pk.HeldItem > 0)
                    ownedIds.Add(mon.Pk.HeldItem);
            }
        }

        List<int> requiredIds;
        if (rule.ItemIds is { Count: > 0 })
        {
            requiredIds = rule.ItemIds;
        }
        else if (rule.RangeStart is int start && rule.RangeEnd is int end && end >= start)
        {
            requiredIds = Enumerable.Range(start, end - start + 1).ToList();
        }
        else if (rule.ItemId is int singleId)
        {
            requiredIds = [singleId];
        }
        else
        {
            return new RuleEval(false, 0, 1, "No items specified");
        }

        int ownedCount = 0;
        var missingNames = new List<string>();
        foreach (int id in requiredIds)
        {
            if (ownedIds.Contains(id))
            {
                ownedCount++;
            }
            else if (missingNames.Count < 6)
            {
                string name = id >= 0 && id < ctx.ItemNames.Length && !string.IsNullOrWhiteSpace(ctx.ItemNames[id])
                    ? ctx.ItemNames[id]
                    : $"Item #{id}";
                missingNames.Add(name);
            }
        }

        int target = rule.Target ?? requiredIds.Count;
        bool done = ownedCount >= target;
        string display = target == 1
            ? (done ? "Owned" : "Missing")
            : FormatRatio(ownedCount, target, rule.Unit);

        string? note = done
            ? "All collected"
            : missingNames.Count > 0
                ? $"Missing: {string.Join(", ", missingNames)}{(requiredIds.Count - ownedCount > missingNames.Count ? "…" : "")}"
                : null;

        return new RuleEval(done, Math.Min(ownedCount, target), target, display, note);
    }

    private static RuleEval EvalGameRecord(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV3 sav3 || rule.RecordId is not int recordId)
            return new RuleEval(false, 0, 1, "Unsupported");

        int value = (int)Math.Min(int.MaxValue, sav3.GetRecord(recordId));
        int target = Math.Max(1, rule.Target ?? rule.Value ?? 1);
        bool done = value >= target;
        string display = target == 1
            ? (done ? "Done" : "Not Done")
            : FormatRatio(Math.Min(value, target), target, rule.Unit);
        string? note = value > target ? $"Total recorded: {value:N0}" : null;

        return new RuleEval(done, Math.Min(value, target), target, display, note);
    }

    private static RuleEval EvalMuseumPaintings(EvalContext ctx, CheckRule rule)
    {
        int count = CountMuseumPaintings(ctx.Sav);
        int target = rule.Target ?? 5;
        bool done = count >= target;
        return new RuleEval(done, Math.Min(count, target), target, FormatRatio(count, target, rule.Unit ?? "paintings"));
    }

    private static RuleEval EvalJoyfulMinigames(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV3FRLG frlg)
            return new RuleEval(false, 0, 1, "Unsupported");

        int jump = frlg.SmallBlock.JoyfulJumpInRow;
        int berries = frlg.SmallBlock.JoyfulBerriesInRow;
        string metric = (rule.Metric ?? "both").ToLowerInvariant();
        int target = rule.Target ?? 200;

        if (metric == "jump")
        {
            bool done = jump >= target;
            return new RuleEval(done, Math.Min(jump, target), target, FormatRatio(Math.Min(jump, target), target, rule.Unit ?? "jumps"));
        }

        if (metric == "berries")
        {
            bool done = berries >= target;
            return new RuleEval(done, Math.Min(berries, target), target, FormatRatio(Math.Min(berries, target), target, rule.Unit ?? "berries"));
        }

        int doneCount = (jump >= target ? 1 : 0) + (berries >= target ? 1 : 0);
        bool bothDone = doneCount == 2;
        string note = $"Pokémon Jump: {jump}/{target} · Dodrio Berry Picking: {berries}/{target}";
        return new RuleEval(bothDone, doneCount, 2, $"{doneCount} / 2 records", note);
    }

    private static RuleEval EvalTrainerHill(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV3E emerald)
            return new RuleEval(false, 0, 1, "Unsupported");

        string metric = (rule.Metric ?? "all").ToLowerInvariant();
        if (metric is "normal" or "variety" or "unique" or "expert")
        {
            var mode = metric switch
            {
                "normal" => TrainerHillMode3E.Normal,
                "variety" => TrainerHillMode3E.Variety,
                "unique" => TrainerHillMode3E.Unique,
                _ => TrainerHillMode3E.Expert,
            };
            uint rec = emerald.LargeBlock.GetTrainerHillRecord(mode);
            bool cleared = rec > 0;
            string? note = cleared ? $"Best time: {rec / 60.0:F2}s" : "Not cleared yet";
            return new RuleEval(cleared, cleared ? 1 : 0, 1, cleared ? "Cleared" : "Not Cleared", note);
        }

        int clearedModes = 0;
        var remaining = new List<string>();
        foreach (var mode in Enum.GetValues<TrainerHillMode3E>())
        {
            if (emerald.LargeBlock.GetTrainerHillRecord(mode) > 0)
                clearedModes++;
            else
                remaining.Add(mode.ToString());
        }

        bool allDone = clearedModes >= 4;
        string summary = allDone ? "All 4 modes cleared" : $"Remaining: {string.Join(", ", remaining)}";
        return new RuleEval(allDone, clearedModes, 4, FormatRatio(clearedModes, 4, rule.Unit ?? "modes"), summary);
    }

    private static RuleEval EvalDecoration(EvalContext ctx, CheckRule rule)
    {
        if (rule.DecorationId is not int decoId)
            return new RuleEval(false, 0, 1, "Unsupported");

        var target = (Decoration3)decoId;
        bool owned = ctx.Sav switch
        {
            SAV3RS rs => HasDecoration(rs.LargeBlock.Decorations, target),
            SAV3E emerald => HasDecoration(emerald.LargeBlock.Decorations, target),
            _ => false,
        };

        return new RuleEval(owned, owned ? 1 : 0, 1, owned ? "Owned" : "Missing");
    }

    private static bool HasDecoration(DecorationInventory3 decos, Decoration3 target) =>
        decos.Ornament.Contains(target) ||
        decos.Doll.Contains(target) ||
        decos.Desk.Contains(target) ||
        decos.Chair.Contains(target) ||
        decos.Plant.Contains(target) ||
        decos.Poster.Contains(target) ||
        decos.Mat.Contains(target) ||
        decos.Cushion.Contains(target);

    private static RuleEval EvalUnderground(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV4Sinnoh sinnoh)
            return new RuleEval(false, 0, 1, "Unsupported");

        int flags = (int)Math.Min(int.MaxValue, sinnoh.UG_FlagsCaptured);
        int target = rule.Target ?? 50;
        bool done = flags >= target;
        string note = $"Total Secret Base flags captured: {flags:N0}";
        return new RuleEval(done, Math.Min(flags, target), target, FormatRatio(Math.Min(flags, target), target, rule.Unit ?? "flags"), note);
    }

    private static RuleEval EvalPoketch(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV4Sinnoh sinnoh)
            return new RuleEval(false, 0, 1, "Unsupported");

        string metric = (rule.Metric ?? "in_game_23").ToLowerInvariant();
        int maxApps = metric == "all_25" ? 25 : 23;
        int unlocked = 0;

        for (int i = 0; i < maxApps; i++)
        {
            if (sinnoh.GetPoketchAppUnlocked((PoketchApp)i))
                unlocked++;
        }

        int target = rule.Target ?? maxApps;
        bool done = unlocked >= target;
        return new RuleEval(done, Math.Min(unlocked, target), target, FormatRatio(unlocked, target, rule.Unit ?? "apps"));
    }

    private static RuleEval EvalVillaFurniture(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV4Pt pt)
            return new RuleEval(false, 0, 1, "Unsupported");

        int purchased = 0;
        var values = Enum.GetValues<VillaFurniture4>();
        foreach (var piece in values)
        {
            if (pt.GetVillaFurniturePurchased(piece))
                purchased++;
        }

        // Villa comes with 1 free Table plus 19 purchasable catalog pieces = 20 total.
        int target = rule.Target ?? values.Length;
        bool done = purchased >= target;
        string note = $"{purchased}/{values.Length} catalog pieces purchased (+1 default Table)";
        return new RuleEval(done, Math.Min(purchased, target), target, FormatRatio(purchased, target, rule.Unit ?? "items"), note);
    }

    private static RuleEval EvalBattleSubway(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV5 sav5)
            return new RuleEval(false, 0, 1, "Unsupported");

        var sw = sav5.BattleSubway;
        int superSingle = sw.SuperSingleRecord;
        int superDouble = sw.SuperDoubleRecord;
        int superMulti = Math.Max(sw.SuperMultiNPCRecord, sw.SuperMultiFriendsRecord);
        string metric = (rule.Metric ?? "super_any_49").ToLowerInvariant();

        switch (metric)
        {
            case "super_single":
            {
                int target = rule.Target ?? 49;
                bool done = superSingle >= target;
                return new RuleEval(done, Math.Min(superSingle, target), target, FormatRatio(superSingle, target, rule.Unit ?? "wins"));
            }

            case "super_double":
            {
                int target = rule.Target ?? 49;
                bool done = superDouble >= target;
                return new RuleEval(done, Math.Min(superDouble, target), target, FormatRatio(superDouble, target, rule.Unit ?? "wins"));
            }

            case "super_multi":
            {
                int target = rule.Target ?? 49;
                bool done = superMulti >= target;
                return new RuleEval(done, Math.Min(superMulti, target), target, FormatRatio(superMulti, target, rule.Unit ?? "wins"));
            }

            case "super_all_3":
            {
                int cleared = (superSingle >= 49 ? 1 : 0) + (superDouble >= 49 ? 1 : 0) + (superMulti >= 49 ? 1 : 0);
                int target = rule.Target ?? 3;
                bool done = cleared >= target;
                string note = $"Super Single: {superSingle} · Super Double: {superDouble} · Super Multi: {superMulti}";
                return new RuleEval(done, cleared, target, FormatRatio(cleared, target, rule.Unit ?? "lines"), note);
            }

            case "any_streak":
            {
                int best = Math.Max(superSingle, Math.Max(superDouble, superMulti));
                int target = rule.Target ?? 105;
                bool done = best >= target;
                string note = $"Best Super Streak — Single: {superSingle} · Double: {superDouble} · Multi: {superMulti}";
                return new RuleEval(done, Math.Min(best, target), target, FormatRatio(best, target, rule.Unit ?? "wins"), note);
            }

            case "super_any_49":
            default:
            {
                int best = Math.Max(superSingle, superDouble);
                int target = rule.Target ?? 49;
                bool done = best >= target;
                string note = $"Super Single: {superSingle} · Super Double: {superDouble}";
                return new RuleEval(done, Math.Min(best, target), target, FormatRatio(best, target, rule.Unit ?? "wins"), note);
            }
        }
    }

    private static RuleEval EvalMusicalProps(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV5 sav5)
            return new RuleEval(false, 0, 1, "Unsupported");

        int count = CountMusicalProps(sav5);
        int target = rule.Target ?? 100;
        bool done = count >= target;
        return new RuleEval(done, Math.Min(count, target), target, FormatRatio(count, target, rule.Unit ?? "props"));
    }

    private static RuleEval EvalEntralink(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV5 sav5)
            return new RuleEval(false, 0, 1, "Unsupported");

        int reqLevel = rule.Target ?? 30;
        int blackLv = sav5.Entralink.BlackCityLevel;
        int whiteLv = sav5.Entralink.WhiteForestLevel;
        bool done = blackLv >= reqLevel && whiteLv >= reqLevel;
        int combined = Math.Min(blackLv, reqLevel) + Math.Min(whiteLv, reqLevel);
        int totalTarget = reqLevel * 2;
        string note = $"Black Entree Lv.{blackLv}/{reqLevel} · White Entree Lv.{whiteLv}/{reqLevel}";
        string display = done ? $"Lv.{blackLv} / Lv.{whiteLv}" : $"B:{blackLv} · W:{whiteLv}";
        return new RuleEval(done, combined, totalTarget, display, note);
    }

    private static RuleEval EvalMedal(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV5B2W2 b2w2)
            return new RuleEval(false, 0, 1, "Unsupported");

        string metric = (rule.Metric ?? "count").ToLowerInvariant();
        if (metric == "single" && rule.MedalIndex is int idx)
        {
            if (idx < 0 || idx >= 255)
                return new RuleEval(false, 0, 1, "Invalid medal");

            bool obtained = b2w2.Medals[idx].IsObtained;
            return new RuleEval(obtained, obtained ? 1 : 0, 1, obtained ? "Earned" : "Not Earned");
        }

        int count = CountB2W2Medals(b2w2);
        int target = rule.Target ?? 255;
        bool done = count >= target;
        return new RuleEval(done, Math.Min(count, target), target, FormatRatio(count, target, rule.Unit ?? "medals"));
    }

    private static readonly PWTRecordID[] PwtMainBrackets =
    [
        PWTRecordID.Driftveil,
        PWTRecordID.Unova,
        PWTRecordID.Kanto,
        PWTRecordID.Johto,
        PWTRecordID.Hoenn,
        PWTRecordID.Sinnoh,
        PWTRecordID.World,
        PWTRecordID.Champion,
    ];

    private static readonly PWTRecordID[] PwtTypeExperts =
    [
        PWTRecordID.Normal, PWTRecordID.Fighting, PWTRecordID.Flying, PWTRecordID.Poison,
        PWTRecordID.Ground, PWTRecordID.Rock, PWTRecordID.Bug, PWTRecordID.Ghost,
        PWTRecordID.Steel, PWTRecordID.Fire, PWTRecordID.Water, PWTRecordID.Grass,
        PWTRecordID.Electric, PWTRecordID.Psychic, PWTRecordID.Ice, PWTRecordID.Dragon,
        PWTRecordID.Dark,
    ];

    private static readonly PWTRecordID[] PwtSpecialFormats =
    [
        PWTRecordID.Rental,
        PWTRecordID.RentalMaster,
        PWTRecordID.Mix,
        PWTRecordID.MixMaster,
    ];

    private static RuleEval EvalPwt(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV5B2W2 b2w2)
            return new RuleEval(false, 0, 1, "Unsupported");

        string metric = (rule.Metric ?? "champion").ToLowerInvariant();
        switch (metric)
        {
            case "champion":
            {
                ushort wins = b2w2.PWT.GetPWTRecord(PWTRecordID.Champion);
                bool done = wins > 0;
                return new RuleEval(done, done ? 1 : 0, 1, done ? "Won" : "Not Won", $"Champions Tournament wins: {wins}");
            }

            case "main_brackets":
            {
                int won = PwtMainBrackets.Count(id => b2w2.PWT.GetPWTRecord(id) > 0);
                int target = rule.Target ?? PwtMainBrackets.Length;
                bool done = won >= target;
                return new RuleEval(done, Math.Min(won, target), target, FormatRatio(won, target, rule.Unit ?? "brackets"));
            }

            case "type_experts":
            {
                int won = PwtTypeExperts.Count(id => b2w2.PWT.GetPWTRecord(id) > 0);
                int target = rule.Target ?? PwtTypeExperts.Length;
                bool done = won >= target;
                return new RuleEval(done, Math.Min(won, target), target, FormatRatio(won, target, rule.Unit ?? "types"));
            }

            case "special_formats":
            {
                int won = PwtSpecialFormats.Count(id => b2w2.PWT.GetPWTRecord(id) > 0);
                int target = rule.Target ?? PwtSpecialFormats.Length;
                bool done = won >= target;
                return new RuleEval(done, Math.Min(won, target), target, FormatRatio(won, target, rule.Unit ?? "brackets"));
            }

            default:
                return new RuleEval(false, 0, 1, "Unknown metric");
        }
    }

    private static RuleEval EvalJoinAvenue(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV5B2W2 b2w2)
            return new RuleEval(false, 0, 1, "Unsupported");

        string metric = (rule.Metric ?? "rank").ToLowerInvariant();
        if (metric == "shops_max")
        {
            int maxShops = 0;
            for (int i = 0; i < JoinAvenue5.OccupantCount; i++)
            {
                var shop = b2w2.JoinAvenue.GetOccupant(i).ShopTypeTuple;
                if (shop is { Rank: >= JoinAvenueVisitor5.ShopMaxRank })
                    maxShops++;
            }

            int target = rule.Target ?? JoinAvenue5.OccupantCount;
            bool done = maxShops >= target;
            return new RuleEval(done, Math.Min(maxShops, target), target, FormatRatio(maxShops, target, rule.Unit ?? "shops"));
        }

        int rank = b2w2.JoinAvenue.Settings.Rank;
        int rankTarget = rule.Target ?? 100;
        bool rankDone = rank >= rankTarget;
        return new RuleEval(rankDone, Math.Min(rank, rankTarget), rankTarget, FormatRatio(rank, rankTarget, rule.Unit ?? "rank"));
    }

    private static RuleEval EvalKeySystem(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV5B2W2 b2w2)
            return new RuleEval(false, 0, 1, "Unsupported");

        KeyType5[] allKeys = [KeyType5.Easy, KeyType5.Challenge, KeyType5.City, KeyType5.Iron, KeyType5.Iceberg];
        int obtained = allKeys.Count(k => b2w2.Keys.GetIsKeyObtained(k) || b2w2.Keys.GetIsKeyUnlocked(k));
        int target = rule.Target ?? allKeys.Length;
        bool done = obtained >= target;
        return new RuleEval(done, Math.Min(obtained, target), target, FormatRatio(obtained, target, rule.Unit ?? "keys"));
    }

    private static RuleEval EvalGen1Misc(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV1 sav1)
            return new RuleEval(false, 0, 1, "Unsupported");

        string metric = (rule.Metric ?? string.Empty).ToLowerInvariant();
        switch (metric)
        {
            case "silph_lapras":
            {
                bool received = sav1.IsSilphLaprasReceived;
                return new RuleEval(received, received ? 1 : 0, 1, received ? "Received" : "Not Received");
            }

            case "pika_friendship":
            {
                int val = sav1.PikaFriendship;
                int target = rule.Target ?? 255;
                bool done = val >= target;
                return new RuleEval(done, Math.Min(val, target), target, FormatRatio(val, target, rule.Unit ?? "pts"));
            }

            case "pika_beach_score":
            {
                int score = (int)Math.Min(int.MaxValue, sav1.PikaBeachScore);
                int target = rule.Target ?? 1;
                bool done = score >= target;
                string display = done ? $"{score:N0} pts" : "No Record";
                return new RuleEval(done, Math.Min(score, target), target, display);
            }

            default:
                return new RuleEval(false, 0, 1, "Unknown metric");
        }
    }

    private static RuleEval EvalGen2Misc(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV2 sav2)
            return new RuleEval(false, 0, 1, "Unsupported");

        string metric = (rule.Metric ?? "blue_card").ToLowerInvariant();
        if (metric == "blue_card")
        {
            int pts = sav2.BlueCardPoints;
            int target = rule.Target ?? 30;
            bool done = pts >= target;
            return new RuleEval(done, Math.Min(pts, target), target, FormatRatio(pts, target, rule.Unit ?? "pts"));
        }

        return new RuleEval(false, 0, 1, "Unknown metric");
    }

    private static readonly OPower6Index[] Gen6Lv3OPowers =
    [
        OPower6Index.Hatching3,
        OPower6Index.Bargain3,
        OPower6Index.PrizeMoney3,
        OPower6Index.Experience3,
        OPower6Index.Capture3,
        OPower6Index.Encounter3,
        OPower6Index.Stealth3,
        OPower6Index.HPRestoring3,
        OPower6Index.PPRestoring3,
        OPower6Index.Befriending3,
        OPower6Index.Attack3,
        OPower6Index.Defense3,
        OPower6Index.SpecialAttack3,
        OPower6Index.SpecialDefense3,
        OPower6Index.Speed3,
        OPower6Index.Critical3,
        OPower6Index.Accuracy3,
    ];

    private static RuleEval EvalBattleMaison(EvalContext ctx, CheckRule rule)
    {
        MaisonBlock? maison = ctx.Sav switch
        {
            SAV6XY xy => xy.Maison,
            SAV6AO ao => ao.Maison,
            _ => null,
        };
        if (maison is null || ctx.Sav is not SAV6 sav6)
            return new RuleEval(false, 0, 1, "Unsupported");

        int sSingle = maison.GetMaisonStat(BattleStyle6.Single, streak: true, super: true);
        int sDouble = maison.GetMaisonStat(BattleStyle6.Double, streak: true, super: true);
        int sTriple = maison.GetMaisonStat(BattleStyle6.Triple, streak: true, super: true);
        int sRotation = maison.GetMaisonStat(BattleStyle6.Rotation, streak: true, super: true);
        int sMulti = maison.GetMaisonStat(BattleStyle6.Multi, streak: true, super: true);

        // Verified PKHeX script flags: XY trophies are 381..385 (+ 771 Chatelaine); ORAS trophies are 380..384.
        int baseFlag = ctx.Sav is SAV6AO ? 380 : 381;
        bool tSingle = sSingle >= 50 || sav6.EventWork.GetEventFlag(baseFlag);
        bool tDouble = sDouble >= 50 || sav6.EventWork.GetEventFlag(baseFlag + 1);
        bool tTriple = sTriple >= 50 || sav6.EventWork.GetEventFlag(baseFlag + 2);
        bool tRotation = sRotation >= 50 || sav6.EventWork.GetEventFlag(baseFlag + 3);
        bool tMulti = sMulti >= 50 || sav6.EventWork.GetEventFlag(baseFlag + 4);

        string metric = (rule.Metric ?? "super_any_50").ToLowerInvariant();
        switch (metric)
        {
            case "super_single":
            {
                int target = rule.Target ?? 50;
                bool done = sSingle >= target || (target <= 50 && tSingle);
                int cur = done ? target : Math.Min(sSingle, target);
                return new RuleEval(done, cur, target, FormatRatio(Math.Max(sSingle, cur), target, rule.Unit ?? "wins"));
            }

            case "super_double":
            {
                int target = rule.Target ?? 50;
                bool done = sDouble >= target || (target <= 50 && tDouble);
                int cur = done ? target : Math.Min(sDouble, target);
                return new RuleEval(done, cur, target, FormatRatio(Math.Max(sDouble, cur), target, rule.Unit ?? "wins"));
            }

            case "super_triple":
            {
                int target = rule.Target ?? 50;
                bool done = sTriple >= target || (target <= 50 && tTriple);
                int cur = done ? target : Math.Min(sTriple, target);
                return new RuleEval(done, cur, target, FormatRatio(Math.Max(sTriple, cur), target, rule.Unit ?? "wins"));
            }

            case "super_rotation":
            {
                int target = rule.Target ?? 50;
                bool done = sRotation >= target || (target <= 50 && tRotation);
                int cur = done ? target : Math.Min(sRotation, target);
                return new RuleEval(done, cur, target, FormatRatio(Math.Max(sRotation, cur), target, rule.Unit ?? "wins"));
            }

            case "super_multi":
            {
                int target = rule.Target ?? 50;
                bool done = sMulti >= target || (target <= 50 && tMulti);
                int cur = done ? target : Math.Min(sMulti, target);
                return new RuleEval(done, cur, target, FormatRatio(Math.Max(sMulti, cur), target, rule.Unit ?? "wins"));
            }

            case "all_5_trophies":
            {
                int earned = (tSingle ? 1 : 0) + (tDouble ? 1 : 0) + (tTriple ? 1 : 0) + (tRotation ? 1 : 0) + (tMulti ? 1 : 0);
                int target = rule.Target ?? 5;
                bool done = earned >= target;
                string note = $"Single:{sSingle} · Double:{sDouble} · Triple:{sTriple} · Rotation:{sRotation} · Multi:{sMulti}";
                return new RuleEval(done, Math.Min(earned, target), target, FormatRatio(earned, target, rule.Unit ?? "trophies"), note);
            }

            case "super_any_streak":
            {
                int best = ReadMaisonBestSuperStreak(ctx.Sav);
                int target = rule.Target ?? 100;
                bool done = best >= target;
                string note = $"Best Super Streak — Single:{sSingle} · Double:{sDouble} · Triple:{sTriple} · Rotation:{sRotation} · Multi:{sMulti}";
                return new RuleEval(done, Math.Min(best, target), target, FormatRatio(best, target, rule.Unit ?? "wins"), note);
            }

            case "super_any_50":
            default:
            {
                int best = ReadMaisonBestSuperStreak(ctx.Sav);
                int target = rule.Target ?? 50;
                bool xyChatelaine = ctx.Sav is SAV6XY && sav6.EventWork.GetEventFlag(771);
                bool anyTrophy = tSingle || tDouble || tTriple || tRotation || tMulti || xyChatelaine;
                bool done = best >= target || (target <= 50 && anyTrophy);
                int cur = done ? target : Math.Min(best, target);
                string note = $"Single:{sSingle} · Double:{sDouble} · Triple:{sTriple} · Rotation:{sRotation} · Multi:{sMulti}";
                return new RuleEval(done, cur, target, FormatRatio(Math.Max(best, cur), target, rule.Unit ?? "wins"), note);
            }
        }
    }

    private static RuleEval EvalOPowers(EvalContext ctx, CheckRule rule)
    {
        OPower6? opower = ctx.Sav switch
        {
            SAV6XY xy => xy.OPower,
            SAV6AO ao => ao.OPower,
            _ => null,
        };
        if (opower is null)
            return new RuleEval(false, 0, 1, "Unsupported");

        int unlocked = Gen6Lv3OPowers.Count(idx => opower.GetState(idx) == OPowerFlagState.Unlocked);
        int target = rule.Target ?? Gen6Lv3OPowers.Length;
        bool done = unlocked >= target;
        return new RuleEval(done, Math.Min(unlocked, target), target, FormatRatio(unlocked, target, rule.Unit ?? "O-Powers"));
    }

    private static RuleEval EvalSuperTraining(EvalContext ctx, CheckRule rule)
    {
        SuperTrainBlock? superTrain = ctx.Sav switch
        {
            SAV6XY xy => xy.SuperTrain,
            SAV6AO ao => ao.SuperTrain,
            _ => null,
        };
        if (superTrain is null)
            return new RuleEval(false, 0, 1, "Unsupported");

        string metric = (rule.Metric ?? "all_30").ToLowerInvariant();
        (int start, int end, int defaultTarget) = metric switch
        {
            "base_18" => (2, 19, 18),
            "secret_12" => (20, 31, 12),
            _ => (2, 31, 30),
        };

        int cleared = 0;
        for (int i = start; i <= end; i++)
        {
            if (superTrain.GetHolder1(i).Species > 0 || superTrain.GetTime1(i) > 0f)
                cleared++;
        }

        int target = rule.Target ?? defaultTarget;
        bool done = cleared >= target;
        return new RuleEval(done, Math.Min(cleared, target), target, FormatRatio(cleared, target, rule.Unit ?? "regimens"));
    }

    private static RuleEval EvalGen6Misc(EvalContext ctx, CheckRule rule)
    {
        string metric = (rule.Metric ?? string.Empty).ToLowerInvariant();

        if (metric == "secret_base_flags")
        {
            if (ctx.Sav is not SAV6AO ao)
                return new RuleEval(false, 0, 1, "Unsupported");

            int flags = Math.Max(0, ao.Records.GetRecord(80));
            int target = rule.Target ?? 1000;
            bool done = flags >= target;
            return new RuleEval(done, Math.Min(flags, target), target, FormatRatio(flags, target, rule.Unit ?? "flags"), GetSecretBaseRankName(flags));
        }

        if (ctx.Sav is not SAV6XY xy)
            return new RuleEval(false, 0, 1, "Unsupported");

        switch (metric)
        {
            case "lumiose_style":
            {
                int style = xy.Situation.Style;
                int target = rule.Target ?? 255;
                bool done = style >= target;
                return new RuleEval(done, Math.Min(style, target), target, FormatRatio(style, target, rule.Unit ?? "style"));
            }

            case "chateau_rank":
            {
                ushort rank = xy.SUBE.ChateauRank;
                int target = rule.Target ?? 5;
                bool done = rank >= target;
                string rankName = GetChateauRankName(rank);
                return new RuleEval(done, Math.Min(rank, target), target, rankName, $"Rank {rank} / {target} · {xy.SUBE.ChateauPoints} pts");
            }

            case "kalos_born_454":
            {
                int nativeCount = 0;
                foreach (int id in ctx.RegionalSpecies)
                {
                    if (ctx.Mythicals.Contains(id))
                        continue;
                    if (xy.Zukan.GetCaught((ushort)id))
                        nativeCount++;
                }

                int target = rule.Target ?? 454;
                bool done = nativeCount >= target;
                int remaining = target - Math.Min(nativeCount, target);
                string note = done
                    ? "All 3 Kalos Gold Crowns earned"
                    : $"{remaining} native Kalos-born species remaining";
                return new RuleEval(done, Math.Min(nativeCount, target), target, FormatRatio(nativeCount, target, rule.Unit ?? "Kalos-born"), note);
            }

            case "vivillon_18":
            {
                var (startIndex, formCount) = xy.Zukan.GetFormIndex(666);
                int regionalForms = Math.Min(18, (int)formCount);
                int seen = 0;
                for (int f = 0; f < regionalForms; f++)
                {
                    if (xy.Zukan.GetFormSeen(startIndex + f, false) || xy.Zukan.GetFormSeen(startIndex + f, true))
                        seen++;
                }

                int target = rule.Target ?? 18;
                bool done = seen >= target;
                return new RuleEval(done, Math.Min(seen, target), target, FormatRatio(seen, target, rule.Unit ?? "patterns"));
            }

            default:
                return new RuleEval(false, 0, 1, "Unknown metric");
        }
    }

    private static RuleEval EvalComposite(EvalContext ctx, CheckRule rule)
    {
        var children = rule.Rules;
        if (children is null || children.Count == 0)
            return new RuleEval(false, 0, 1, "Empty composite");

        var evaluated = children.Select(r => EvaluateRule(ctx, r)).ToList();
        string op = (rule.Operator ?? "all_of").ToLowerInvariant();

        switch (op)
        {
            case "all_of":
            {
                int doneCount = evaluated.Count(e => e.IsDone);
                int target = evaluated.Count;
                bool isDone = doneCount == target;
                return new RuleEval(isDone, doneCount, target, FormatRatio(doneCount, target, rule.Unit));
            }

            case "any_of":
            {
                bool isDone = evaluated.Any(e => e.IsDone);

                var richChild = evaluated
                    .OrderByDescending(e => e.Target > 1 ? 1 : 0)
                    .ThenByDescending(e => e.Target > 0 ? (double)e.Current / e.Target : 0)
                    .First();

                if (isDone)
                {
                    int target = Math.Max(1, richChild.Target);
                    string display = richChild.Target > 1
                        ? (richChild.IsDone ? richChild.DisplayProgress : FormatRatio(target, target, rule.Unit))
                        : "Done";
                    string? note = evaluated.FirstOrDefault(e => e.IsDone && !string.IsNullOrEmpty(e.DetailNote))?.DetailNote
                        ?? richChild.DetailNote;
                    return new RuleEval(true, target, target, display, note);
                }

                return new RuleEval(false, richChild.Current, richChild.Target, richChild.DisplayProgress, richChild.DetailNote);
            }

            case "count_at_least":
            {
                int doneCount = evaluated.Count(e => e.IsDone);
                int minCount = rule.MinCount ?? rule.Target ?? evaluated.Count;
                bool isDone = doneCount >= minCount;
                return new RuleEval(isDone, Math.Min(doneCount, minCount), minCount, FormatRatio(doneCount, minCount, rule.Unit));
            }

            default:
                return new RuleEval(false, 0, 1, "Unknown composite op");
        }
    }

    private static bool HasBeatenFirstPlaceRecord(Pokeathlon4 pa, (PokeathlonEvent4 Event, string Name, int FirstRecord, int MasteryRecord, bool UseAthletePoints) evt)
    {
        if (evt.UseAthletePoints)
            return pa.GetBestScore(evt.Event) > evt.FirstRecord;

        ushort raw = pa.GetEventSelf(evt.Event).GetRecord(0).Record;
        if (raw == 0xFFFF || raw == 0)
            return false;

        return raw > evt.FirstRecord;
    }

    private static bool HasEarnedMasteryTrophy(Pokeathlon4 pa, (PokeathlonEvent4 Event, string Name, int FirstRecord, int MasteryRecord, bool UseAthletePoints) evt)
    {
        if (evt.UseAthletePoints)
            return pa.GetBestScore(evt.Event) >= evt.MasteryRecord;

        ushort raw = pa.GetEventSelf(evt.Event).GetRecord(0).Record;
        if (raw == 0xFFFF || raw == 0)
            return false;

        return raw >= evt.MasteryRecord;
    }

    private static int CountMedalistSpecies(Pokeathlon4 pa, int maxSpecies)
    {
        var medals = pa.Medals;
        int count = 0;
        for (ushort species = 1; species <= maxSpecies; species++)
        {
            if ((medals.GetMedal(species) & PokeathlonMedalManager4.MaxMedalBits) == PokeathlonMedalManager4.MaxMedalBits)
                count++;
        }

        return count;
    }

    public static int CountPokeathlonRecordsBeaten(SAV4HGSS hgss)
    {
        var pa = hgss.Pokeathlon;
        int beaten = 0;
        foreach (var evt in PokeathlonEvents)
        {
            if (HasBeatenFirstPlaceRecord(pa, evt))
                beaten++;
        }

        return beaten;
    }

    private static TierEvaluation BuildTierEvaluation(
        CompletionTier tierDef,
        GameManifest manifest,
        Dictionary<string, EvaluationResult> resultsById)
    {
        var includedTiers = tierDef.IncludesTiers.Count > 0
            ? tierDef.IncludesTiers.ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase) { tierDef.Id };

        var categoryEvals = new List<CategoryEvaluation>();
        var allTierItems = new List<EvaluationResult>();

        foreach (var category in manifest.Categories)
        {
            var items = category.Items
                .Where(i => includedTiers.Contains(i.Tier))
                .Select(i => resultsById[i.Id])
                .ToList();

            if (items.Count == 0)
                continue;

            allTierItems.AddRange(items);
            categoryEvals.Add(new CategoryEvaluation
            {
                CategoryId = category.Id,
                Name = category.Name,
                Description = category.Description,
                Icon = category.Icon,
                Items = items,
            });
        }

        var stars = allTierItems
            .Where(r => r.IsTrainerCardStar)
            .OrderBy(r => r.StarIndex ?? int.MaxValue)
            .ToList();

        var nextClosest = BuildDiversifiedNextMilestones(allTierItems, maxCount: 5);

        int completed = allTierItems.Count(r => !r.IsUnverified && r.IsDone);
        int verified = allTierItems.Count(r => !r.IsUnverified);
        int unverified = allTierItems.Count(r => r.IsUnverified);

        return new TierEvaluation
        {
            TierId = tierDef.Id,
            TierName = tierDef.Name,
            TierSubtitle = tierDef.Subtitle,
            Categories = categoryEvals,
            TrainerCardStars = stars,
            NextClosestMilestones = nextClosest,
            CompletedCount = completed,
            VerifiedCount = verified,
            UnverifiedCount = unverified,
        };
    }

    private static List<EvaluationResult> BuildDiversifiedNextMilestones(
        List<EvaluationResult> allTierItems,
        int maxCount)
    {
        var incomplete = allTierItems
            .Where(r => !r.IsDone && !r.IsUnverified)
            .ToList();

        if (incomplete.Count <= maxCount)
            return incomplete;

        var selected = new List<EvaluationResult>(maxCount);
        var selectedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static bool IsBadgeItem(EvaluationResult r) =>
            string.Equals(r.CategoryId, "badges", StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrWhiteSpace(r.BadgeSprite);

        // 1. Prioritize the next immediate unearned Gym Badge (at most 1 badge so badges don't crowd the list).
        var nextBadge = incomplete.FirstOrDefault(IsBadgeItem);
        if (nextBadge is not null)
        {
            selected.Add(nextBadge);
            selectedIds.Add(nextBadge.ItemId);
        }

        // 2. Mix in actionable non-badge milestones: active progress first, then Trainer Card Stars,
        //    then other categories, avoiding duplicate categories/groups where possible.
        var nonBadgePool = incomplete
            .Where(r => !IsBadgeItem(r) && !selectedIds.Contains(r.ItemId))
            .OrderByDescending(r => r.ProgressFraction > 0 ? 1 : 0)
            .ThenByDescending(r => r.IsTrainerCardStar ? 1 : 0)
            .ThenByDescending(r => r.ProgressFraction)
            .ThenBy(r => r.Target - r.Current)
            .ToList();

        var usedBuckets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in nonBadgePool)
        {
            if (selected.Count >= maxCount)
                break;

            // Trainer Card Stars represent distinct game pillars (Dex, Leaf Crown, Pokéathlon, Tower, HoF),
            // so allow multiple stars by bucketing each star individually while deduplicating other categories.
            string bucket = candidate.IsTrainerCardStar
                ? $"star:{candidate.ItemId}"
                : candidate.CategoryId;

            if (usedBuckets.Add(bucket))
            {
                selected.Add(candidate);
                selectedIds.Add(candidate.ItemId);
            }
        }

        // 3. Fill any remaining slots from non-badge milestones first, then remaining badges if needed.
        foreach (var candidate in nonBadgePool)
        {
            if (selected.Count >= maxCount)
                break;
            if (selectedIds.Add(candidate.ItemId))
                selected.Add(candidate);
        }

        foreach (var candidate in incomplete)
        {
            if (selected.Count >= maxCount)
                break;
            if (selectedIds.Add(candidate.ItemId))
                selected.Add(candidate);
        }

        return selected;
    }

    private static List<ScannedMon> CollectPokemon(SaveFile sav)
    {
        var list = new List<ScannedMon>();

        var party = sav.PartyData;
        for (int i = 0; i < party.Count; i++)
        {
            var pk = party[i];
            if (pk.Species > 0 && !pk.IsEgg)
                list.Add(new ScannedMon(pk, true, $"Party #{i + 1}"));
        }

        var boxes = sav.BoxData;
        int slotsPerBox = sav.BoxSlotCount > 0 ? sav.BoxSlotCount : 30;
        for (int i = 0; i < boxes.Count; i++)
        {
            var pk = boxes[i];
            if (pk.Species > 0 && !pk.IsEgg)
            {
                int boxNum = (i / slotsPerBox) + 1;
                list.Add(new ScannedMon(pk, false, $"Box {boxNum}"));
            }
        }

        return list;
    }

    private static RuleEval EvalPassportStamp(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV7 sav7)
            return new RuleEval(false, 0, 1, "Unsupported");

        int bit = rule.BitIndex ?? -1;
        if (bit is < 0 or > 14)
            return new RuleEval(false, 0, 1, "Invalid stamp");

        bool earned = (sav7.Misc.Stamps & (1u << bit)) != 0;
        return new RuleEval(earned, earned ? 1 : 0, 1, earned ? "Earned" : "Not Earned");
    }

    private static RuleEval EvalMegaUnlocked(EvalContext ctx)
    {
        if (ctx.Sav is not SAV7 sav7)
            return new RuleEval(false, 0, 1, "Unsupported");

        bool unlocked = sav7.MyStatus.MegaUnlocked;
        return new RuleEval(unlocked, unlocked ? 1 : 0, 1, unlocked ? "Unlocked" : "Locked");
    }

    private static RuleEval EvalBattleTree(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV7 sav7)
            return new RuleEval(false, 0, 1, "Unsupported");

        int battleType = (rule.Facility ?? "super_single").ToLowerInvariant() switch
        {
            "super_double" => 1,
            "super_multi" => 2,
            _ => 0,
        };

        int maxStreak = sav7.BattleTree.GetTreeStreak(battleType, super: true, max: true);
        int target = rule.Target ?? 50;
        bool done = maxStreak >= target;
        return new RuleEval(done, Math.Min(maxStreak, target), target, FormatRatio(maxStreak, target, rule.Unit ?? "wins"));
    }

    private static RuleEval EvalPokeFinder(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV7 sav7)
            return new RuleEval(false, 0, 1, "Unsupported");

        if (string.Equals(rule.Metric, "camera_version", StringComparison.OrdinalIgnoreCase))
        {
            int ver = sav7.PokeFinder.CameraVersion;
            int targetVer = rule.Target ?? 5;
            bool doneVer = ver >= targetVer;
            return new RuleEval(doneVer, Math.Min(ver, targetVer), targetVer, FormatRatio(ver, targetVer, rule.Unit));
        }

        long thumbs = sav7.PokeFinder.ThumbsTotalValue;
        long target = rule.Target ?? 1_500_000;
        bool done = thumbs >= target;
        int clamped = (int)Math.Min(thumbs, target);
        return new RuleEval(done, clamped, (int)target, $"{thumbs:N0} / {target:N0} {rule.Unit ?? "pts"}".Trim());
    }

    private static RuleEval EvalZygardeCells(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV7 sav7)
            return new RuleEval(false, 0, 1, "Unsupported");

        int total = sav7.EventWork.ZygardeCellTotal;
        int target = rule.Target ?? 100;
        bool done = total >= target;
        return new RuleEval(done, Math.Min(total, target), target, FormatRatio(total, target, rule.Unit ?? "cells"));
    }

    private static RuleEval EvalFestivalPlaza(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV7 sav7)
            return new RuleEval(false, 0, 1, "Unsupported");

        int rank = sav7.Festa.FestaRank;
        int target = rule.Target ?? 100;
        bool done = rank >= target;
        return new RuleEval(done, Math.Min(rank, target), target, FormatRatio(rank, target, rule.Unit ?? "rank"));
    }

    private static RuleEval EvalMantineSurf(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV7 sav7)
            return new RuleEval(false, 0, 1, "Unsupported");

        int recorded = 0;
        for (int i = 0; i < 4; i++)
        {
            if (sav7.Misc.GetSurfScore(i) > 0)
                recorded++;
        }

        int target = rule.Target ?? 4;
        bool done = recorded >= target;
        return new RuleEval(done, Math.Min(recorded, target), target, FormatRatio(recorded, target, rule.Unit ?? "beaches"));
    }

    private static RuleEval EvalSwshCard(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV8SWSH swsh)
            return new RuleEval(false, 0, 1, "Unsupported");

        string metric = (rule.Metric ?? "galar_dex").ToLowerInvariant();
        if (metric == "curry_dex")
        {
            int curries = 0;
            try
            {
                curries = swsh.TrainerCard.CurryTypesOwned;
            }
            catch
            {
                // Blank synthetic saves may lack TrainerCard SCBlocks.
            }

            int target = rule.Target ?? 151;
            bool done = curries >= target;
            return new RuleEval(done, Math.Min(curries, target), target, FormatRatio(curries, target, rule.Unit ?? "curries"));
        }

        bool complete = false;
        try
        {
            complete = metric switch
            {
                "armor_dex" => swsh.TrainerCard.ArmorDexComplete,
                "crown_dex" => swsh.TrainerCard.CrownDexComplete,
                _ => swsh.TrainerCard.PokeDexComplete,
            };
        }
        catch
        {
            // Blank synthetic saves may lack TrainerCard SCBlocks.
        }

        return new RuleEval(complete, complete ? 1 : 0, 1, complete ? "Complete" : "Incomplete");
    }

    private static RuleEval EvalPlaResearchPoints(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV8LA la)
            return new RuleEval(false, 0, 1, "Unsupported");

        int pts = 0;
        try
        {
            pts = la.PokedexSave.GetTotalResearchPoint();
        }
        catch
        {
            // Blank synthetic saves may lack Pokédex SCBlocks.
        }

        int target = rule.Target ?? 60000;
        bool done = pts >= target;
        return new RuleEval(done, Math.Min(pts, target), target, $"{pts:N0} / {target:N0} {rule.Unit ?? "pts"}".Trim());
    }

    private static RuleEval EvalPlaDexComplete(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV8LA la)
            return new RuleEval(false, 0, 1, "Unsupported");

        int complete = 0;
        try
        {
            complete = la.PokedexSave.GetCompletePokeNum();
        }
        catch
        {
            // Blank synthetic saves may lack Pokédex SCBlocks.
        }

        int target = rule.Target ?? 240;
        bool done = complete >= target;
        return new RuleEval(done, Math.Min(complete, target), target, FormatRatio(complete, target, rule.Unit ?? "species"));
    }

    private static RuleEval EvalPlaDexPerfect(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV8LA la)
            return new RuleEval(false, 0, 1, "Unsupported");

        var ids = rule.SpeciesIds is { Count: > 0 } custom ? custom : ctx.Manifest.RegionalSpeciesIds;
        int perfect = 0;
        try
        {
            foreach (int sp in ids)
            {
                if (sp >= 1 && sp <= la.MaxSpeciesID && la.PokedexSave.IsPerfect((ushort)sp))
                    perfect++;
            }
        }
        catch
        {
            // Blank synthetic saves may lack Pokédex SCBlocks.
        }

        int target = Math.Max(1, rule.Target ?? ids.Count);
        bool done = perfect >= target;
        return new RuleEval(done, Math.Min(perfect, target), target, FormatRatio(perfect, target, rule.Unit ?? "species"));
    }

    private static RuleEval EvalPlaSolitude(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV8LA la)
            return new RuleEval(false, 0, 1, "Unsupported");

        var ids = rule.SpeciesIds is { Count: > 0 } custom ? custom : ctx.Manifest.RegionalSpeciesIds;
        int cleared = 0;
        try
        {
            foreach (int sp in ids)
            {
                if (sp >= 1 && sp <= la.MaxSpeciesID && la.PokedexSave.GetSolitudeComplete((ushort)sp))
                    cleared++;
            }
        }
        catch
        {
            // Blank synthetic saves may lack Pokédex SCBlocks.
        }

        int target = Math.Max(1, rule.Target ?? ids.Count);
        bool done = cleared >= target;
        return new RuleEval(done, Math.Min(cleared, target), target, FormatRatio(cleared, target, rule.Unit ?? "species"));
    }

    private static RuleEval EvalSvBbq(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV9SV sv)
            return new RuleEval(false, 0, 1, "Unsupported");

        int count = 0;
        try
        {
            string mode = (rule.Mode ?? "solo").ToLowerInvariant();
            count = mode == "group"
                ? (int)Math.Min(sv.BlueberryQuestRecord.QuestsDoneGroup, int.MaxValue)
                : (int)Math.Min(sv.BlueberryQuestRecord.QuestsDoneSolo, int.MaxValue);
        }
        catch
        {
            // Blank synthetic saves may lack BlueberryQuestRecord SCBlocks.
        }

        int target = rule.Target ?? 1;
        bool done = count >= target;
        return new RuleEval(done, Math.Min(count, target), target, FormatRatio(count, target, rule.Unit ?? "quests"));
    }

    private static RuleEval EvalZaRoyale(EvalContext ctx, CheckRule rule)
    {
        if (ctx.Sav is not SAV9ZA za)
            return new RuleEval(false, 0, 1, "Unsupported");

        int count = 0;
        try
        {
            string mode = (rule.Mode ?? "wins").ToLowerInvariant();
            count = mode == "medals"
                ? (int)Math.Min(za.InfiniteRoyale.PrizeMedals, int.MaxValue)
                : (int)Math.Min(za.InfiniteRoyale.Wins, int.MaxValue);
        }
        catch
        {
            // Blank synthetic saves may lack InfiniteRoyale SCBlocks.
        }

        int target = rule.Target ?? 1;
        bool done = count >= target;
        return new RuleEval(done, Math.Min(count, target), target, FormatRatio(count, target, rule.Unit ?? "wins"));
    }

    private static string GetPokemonDisplayName(EvalContext ctx, PKM pk)
    {
        if (pk.IsNicknamed && !string.IsNullOrWhiteSpace(pk.Nickname))
            return pk.Nickname;
        return pk.Species < ctx.SpeciesNames.Length ? ctx.SpeciesNames[pk.Species] : $"#{pk.Species:D3}";
    }

    private static string FormatRatio(int current, int target, string? unit) =>
        string.IsNullOrWhiteSpace(unit)
            ? $"{current} / {target}"
            : $"{current} / {target} {unit}";

    private sealed record ScannedMon(PKM Pk, bool IsParty, string Location);

    private sealed record EvalContext(
        SaveFile Sav,
        GameManifest Manifest,
        HashSet<int> Mythicals,
        HashSet<int> JohtoExtras,
        HashSet<int> RegionalSpecies,
        List<ScannedMon> AllPokemon,
        string[] SpeciesNames,
        string[] ItemNames);
}
