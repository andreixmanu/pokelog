using System.Buffers.Binary;
using System.Numerics;
using PKHeX.Core;
using PokeLog.Models;

namespace PokeLog.Engine;

/// <summary>
/// Evaluates declarative completion manifests (Data/heartgold.json) against a PKHeX SAV4HGSS instance.
/// PKHeX.Core access is strictly encapsulated inside Engine/ and Services/.
/// </summary>
public sealed class CompletionEvaluator
{
    private const int NationalDexMax = 493;
    private const int PrintWorkStartHgss = 77; // Tower=77, Factory=78, Hall=79, Castle=80, Arcade=81

    // Verified SAV4HGSS Battle Tower offsets (from PKHeX SAV_Misc4):
    // BFF[0] = { 0, 1, 0x5264, 0x04, 0x5BC1 }; BFV[0] = [2 (Max), 0 (Current)]
    private const int TowerSinglesMaxOffset = 0x5264;
    private const int TowerSinglesCurrentOffset = 0x5266;
    private const int TowerDoublesMaxOffset = 0x5268;
    private const int TowerDoublesCurrentOffset = 0x526A;

    private static readonly int[] TrustRoomThresholds = [1, 2, 5, 10, 25, 50, 75, 100, 150, 200];

    private static readonly (PokeathlonEvent4 Event, string Name, int FirstRecord, int MasteryRecord, bool UseAthletePoints)[] PokeathlonEvents =
    [
        (PokeathlonEvent4.HurdleDash, "Hurdle Dash", 115, 143, true),        // <100.0s (>115 AP), <=80.0s (>=143 AP)
        (PokeathlonEvent4.PennantCapture, "Pennant Capture", 35, 50, false), // >35 flags, >=50 flags
        (PokeathlonEvent4.CirclePush, "Circle Push", 40, 60, false),         // >40 pts, >=60 pts
        (PokeathlonEvent4.BlockSmash, "Block Smash", 80, 130, false),        // >80 pcs, >=130 pcs
        (PokeathlonEvent4.DiscCatch, "Disc Catch", 40, 70, false),           // >40 pts, >=70 pts
        (PokeathlonEvent4.LampJump, "Lamp Jump", 350, 500, false),           // >350 pts, >=500 pts
        (PokeathlonEvent4.RelayRun, "Relay Run", 120, 160, true),            // >12.0 laps (>120 AP), >=16.0 laps (>=160 AP)
        (PokeathlonEvent4.RingDrop, "Ring Drop", 70, 100, false),            // >70 pts, >=100 pts
        (PokeathlonEvent4.SnowThrow, "Snow Throw", 30, 55, false),           // >30 hits, >=55 hits
        (PokeathlonEvent4.GoalRoll, "Goal Roll", 3, 9, false),               // >3 pts, >=9 pts
    ];

    private sealed record RuleEval(bool IsDone, int Current, int Target, string DisplayProgress, string? DetailNote = null);

    public CompletionReport Evaluate(SAV4HGSS sav, GameManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(sav);
        ArgumentNullException.ThrowIfNull(manifest);

        var mythicalSet = manifest.MythicalSpeciesIds.ToHashSet();
        var johtoExtras = manifest.JohtoDexExtraSpeciesIds.ToHashSet();
        var allPokemon = CollectPokemon(sav);
        var strings = GameInfo.GetStrings("en");
        var itemStrings = strings.GetItemStrings(EntityContext.Gen4, GameVersion.HG);

        var ctx = new EvalContext(sav, manifest, mythicalSet, johtoExtras, allPokemon, strings.specieslist, itemStrings);

        var resultsById = new Dictionary<string, EvaluationResult>(StringComparer.OrdinalIgnoreCase);

        foreach (var category in manifest.Categories)
        {
            foreach (var item in category.Items)
            {
                var result = EvaluateItem(ctx, category, item);
                resultsById[item.Id] = result;
            }
        }

        var officialDef = manifest.Tiers.FirstOrDefault(t => t.Id == "official_100")
            ?? new CompletionTier { Id = "official_100", Name = "Official 100%", Subtitle = "5-Star Black Trainer Card", IncludesTiers = ["official_100"] };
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

    public static (int SinglesMax, int SinglesCurrent, int DoublesMax, int DoublesCurrent) ReadBattleTowerStreaks(SAV4HGSS sav)
    {
        var general = sav.General;
        if (general.Length < TowerDoublesCurrentOffset + 2)
            return (0, 0, 0, 0);

        int singlesMax = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(general[TowerSinglesMaxOffset..]), 9999);
        int singlesCur = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(general[TowerSinglesCurrentOffset..]), 9999);
        int doublesMax = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(general[TowerDoublesMaxOffset..]), 9999);
        int doublesCur = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(general[TowerDoublesCurrentOffset..]), 9999);
        return (singlesMax, singlesCur, doublesMax, doublesCur);
    }

    public static int CountUnownForms(SAV4HGSS sav)
    {
        // Guard against zero-initialized blank saves where slot bytes are 0x00 instead of Zukan4.FORM_NONE (0xFF).
        if (!sav.GetSeen(201) && !sav.GetCaught(201))
            return 0;

        var forms = sav.Dex.GetForms(201);
        var seen = new HashSet<byte>();
        foreach (var f in forms)
        {
            if (f < 28)
                seen.Add(f);
        }

        return seen.Count;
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
        };
    }

    private static RuleEval EvaluateRule(EvalContext ctx, CheckRule rule)
    {
        return rule.Type.ToLowerInvariant() switch
        {
            "event_flag" => EvalEventFlag(ctx, rule),
            "event_work" => EvalEventWork(ctx, rule),
            "badge" => EvalBadge(ctx, rule),
            "pokedex_count" => EvalPokedexCount(ctx, rule),
            "pokedex_species" => EvalPokedexSpecies(ctx, rule),
            "pokemon_scan" => EvalPokemonScan(ctx, rule),
            "battle_frontier" => EvalBattleFrontier(ctx, rule),
            "pokeathlon" => EvalPokeathlon(ctx, rule),
            "bag_item" => EvalBagItem(ctx, rule),
            "composite" => EvalComposite(ctx, rule),
            _ => new RuleEval(false, 0, 1, "Unsupported rule", $"Unknown rule type '{rule.Type}'"),
        };
    }

    private static RuleEval EvalEventFlag(EvalContext ctx, CheckRule rule)
    {
        int flagId = rule.FlagId ?? -1;
        if (flagId < 0 || flagId >= ctx.Sav.EventFlagCount)
            return new RuleEval(false, 0, 1, "Invalid flag", $"Flag {flagId} out of range");

        bool expected = rule.Expected ?? true;
        bool actual = ctx.Sav.GetEventFlag(flagId);
        bool done = actual == expected;
        return new RuleEval(done, done ? 1 : 0, 1, done ? "Done" : "Not Done");
    }

    private static RuleEval EvalEventWork(EvalContext ctx, CheckRule rule)
    {
        int workId = rule.WorkId ?? -1;
        if (workId < 0 || workId >= ctx.Sav.EventWorkCount)
            return new RuleEval(false, 0, 1, "Invalid work", $"Work {workId} out of range");

        int actual = ctx.Sav.GetWork(workId);
        int expected = rule.Value ?? 1;
        string op = (rule.Op ?? "eq").ToLowerInvariant();

        bool done = op switch
        {
            "eq" => actual == expected,
            "neq" => actual != expected,
            "gte" => actual >= expected,
            "gt" => actual > expected,
            "lte" => actual <= expected,
            "lt" => actual < expected,
            _ => actual == expected,
        };

        int target = Math.Max(1, rule.Target ?? expected);
        int current = done ? target : Math.Clamp(actual, 0, target);
        string display = target == 1
            ? (done ? "Done" : "Not Done")
            : FormatRatio(current, target, rule.Unit);

        return new RuleEval(done, current, target, display);
    }

    private static RuleEval EvalBadge(EvalContext ctx, CheckRule rule)
    {
        string region = (rule.Region ?? "all").ToLowerInvariant();
        byte johtoMask = ctx.Sav.Badges;
        byte kantoMask = (byte)ctx.Sav.Badges16;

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

    private static RuleEval EvalPokedexCount(EvalContext ctx, CheckRule rule)
    {
        string scope = (rule.Scope ?? "national_493").ToLowerInvariant();
        bool checkSeen = string.Equals(rule.Mode, "seen", StringComparison.OrdinalIgnoreCase);

        if (scope == "unown_forms")
        {
            int forms = CountUnownForms(ctx.Sav);
            int target = rule.Target ?? 28;
            bool done = forms >= target;
            return new RuleEval(done, forms, target, FormatRatio(forms, target, rule.Unit ?? "forms"));
        }

        int count = 0;
        int defaultTarget = 0;

        for (ushort species = 1; species <= NationalDexMax; species++)
        {
            bool inScope = scope switch
            {
                "national_484" => !ctx.Mythicals.Contains(species),
                "national_493" => true,
                "johto_256" => species <= 251 || ctx.JohtoExtras.Contains(species),
                "johto_254" => (species <= 251 || ctx.JohtoExtras.Contains(species)) && species is not (151 or 251),
                _ => true,
            };

            if (!inScope)
                continue;

            defaultTarget++;
            bool matched = checkSeen ? ctx.Sav.GetSeen(species) : ctx.Sav.GetCaught(species);
            if (matched)
                count++;
        }

        int finalTarget = rule.Target ?? defaultTarget;
        bool isDone = count >= finalTarget;
        string note = scope == "national_484"
            ? $"{finalTarget - Math.Min(count, finalTarget)} non-Mythical remaining"
            : $"{finalTarget - Math.Min(count, finalTarget)} remaining";

        return new RuleEval(isDone, count, finalTarget, FormatRatio(count, finalTarget, rule.Unit), isDone ? "Complete" : note);
    }

    private static RuleEval EvalPokedexSpecies(EvalContext ctx, CheckRule rule)
    {
        int id = rule.SpeciesId ?? 0;
        if (id is < 1 or > NationalDexMax)
            return new RuleEval(false, 0, 1, "Invalid species");

        ushort species = (ushort)id;
        bool checkSeen = string.Equals(rule.Mode, "seen", StringComparison.OrdinalIgnoreCase);
        bool caught = ctx.Sav.GetCaught(species);
        bool seen = ctx.Sav.GetSeen(species);
        bool done = checkSeen ? (seen || caught) : caught;

        string status = caught ? "Caught" : seen ? "Seen Only" : "Missing";
        return new RuleEval(done, done ? 1 : 0, 1, status);
    }

    private static RuleEval EvalPokemonScan(EvalContext ctx, CheckRule rule)
    {
        string scope = (rule.Scope ?? "party_and_boxes").ToLowerInvariant();
        string predicate = (rule.Predicate ?? "leaf_crown").ToLowerInvariant();

        IEnumerable<(PK4 Pk, string Location)> pool = scope switch
        {
            "party" => ctx.AllPokemon.Where(p => p.IsParty).Select(p => (p.Pk, p.Location)),
            "boxes" => ctx.AllPokemon.Where(p => !p.IsParty).Select(p => (p.Pk, p.Location)),
            _ => ctx.AllPokemon.Select(p => (p.Pk, p.Location)),
        };

        if (predicate is "leaf_crown" or "shiny_leaves_5")
        {
            int target = rule.Target ?? 5;
            int bestLeaves = 0;
            bool anyCrown = false;
            string? bestHolder = null;

            foreach (var (pk, loc) in pool)
            {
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

        if (predicate is "shiny_any" or "shiny_count")
        {
            int count = pool.Count(p => p.Pk.IsShiny);
            int target = rule.Target ?? 1;
            bool done = count >= target;
            return new RuleEval(done, Math.Min(count, target), target, FormatRatio(count, target, rule.Unit ?? "shiny"));
        }

        if (predicate == "level_100")
        {
            int count = pool.Count(p => p.Pk.CurrentLevel >= 100);
            int target = rule.Target ?? 1;
            bool done = count >= target;
            return new RuleEval(done, Math.Min(count, target), target, FormatRatio(count, target, rule.Unit ?? "Lv.100"));
        }

        if (predicate == "legend_ribbon")
        {
            int count = pool.Count(p => p.Pk.RibbonLegend);
            int target = rule.Target ?? 1;
            bool done = count >= target;
            return new RuleEval(done, Math.Min(count, target), target, done ? "Earned" : "Not Earned");
        }

        return new RuleEval(false, 0, 1, "Unknown predicate");
    }

    private static RuleEval EvalBattleFrontier(EvalContext ctx, CheckRule rule)
    {
        string metric = (rule.Metric ?? string.Empty).ToLowerInvariant();
        string facility = (rule.Facility ?? "tower").ToLowerInvariant();

        if (metric is "tower_100_streak" or "tower_singles_streak" or "tower_doubles_streak")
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

            int target = rule.Target ?? 100;
            bool done = best >= target;
            string note = $"Singles max: {singlesMax} · Doubles max: {doublesMax}";
            return new RuleEval(done, Math.Min(best, target), target, FormatRatio(best, target, rule.Unit ?? "wins"), note);
        }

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

            var status = (BattleFrontierPrintStatus4)ctx.Sav.GetWork(PrintWorkStartHgss + offset);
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
                var status = (BattleFrontierPrintStatus4)ctx.Sav.GetWork(PrintWorkStartHgss + i);
                if (status >= BattleFrontierPrintStatus4.FirstReceived) count++;
                if (status >= BattleFrontierPrintStatus4.SecondReceived) count++;
            }

            int target = rule.Target ?? 10;
            bool done = count >= target;
            return new RuleEval(done, count, target, FormatRatio(count, target, rule.Unit ?? "prints"));
        }

        return new RuleEval(false, 0, 1, "Unknown metric");
    }

    private static RuleEval EvalPokeathlon(EvalContext ctx, CheckRule rule)
    {
        var pa = ctx.Sav.Pokeathlon;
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
                int medalists = CountMedalistSpecies(pa);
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
                int medalists = CountMedalistSpecies(pa);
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
            "key_items" => InventoryType.KeyItems,
            "medicine" => InventoryType.Medicine,
            "balls" => InventoryType.Balls,
            "berries" => InventoryType.Berries,
            "battle_items" => InventoryType.BattleItems,
            "mail" => InventoryType.MailItems,
            _ => InventoryType.Items,
        };

        var pouch = ctx.Sav.Inventory.GetPouch(pouchType);
        var ownedIds = new HashSet<int>();
        foreach (var item in pouch.Items)
        {
            if (item.Index > 0 && item.Count > 0)
                ownedIds.Add(item.Index);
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

                // Prefer a rich progress child (Target > 1) so UI shows granular progress (e.g., 3/5 leaves or 7/10 events).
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

        // First-place preset records must be strictly beaten (not tied).
        return raw > evt.FirstRecord;
    }

    private static bool HasEarnedMasteryTrophy(Pokeathlon4 pa, (PokeathlonEvent4 Event, string Name, int FirstRecord, int MasteryRecord, bool UseAthletePoints) evt)
    {
        if (evt.UseAthletePoints)
            return pa.GetBestScore(evt.Event) >= evt.MasteryRecord;

        ushort raw = pa.GetEventSelf(evt.Event).GetRecord(0).Record;
        if (raw == 0xFFFF || raw == 0)
            return false;

        // Mastery records award a Potential Room trophy when met or exceeded.
        return raw >= evt.MasteryRecord;
    }

    private static int CountMedalistSpecies(Pokeathlon4 pa)
    {
        var medals = pa.Medals;
        int count = 0;
        for (ushort species = 1; species <= NationalDexMax; species++)
        {
            if ((medals.GetMedal(species) & PokeathlonMedalManager4.MaxMedalBits) == PokeathlonMedalManager4.MaxMedalBits)
                count++;
        }

        return count;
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

        var nextClosest = allTierItems
            .Where(r => !r.IsDone && !r.IsUnverified)
            .OrderByDescending(r => r.ProgressFraction)
            .ThenBy(r => r.Target - r.Current)
            .ThenByDescending(r => r.IsTrainerCardStar)
            .Take(5)
            .ToList();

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

    private static List<ScannedMon> CollectPokemon(SAV4HGSS sav)
    {
        var list = new List<ScannedMon>();

        var party = sav.PartyData;
        for (int i = 0; i < party.Count; i++)
        {
            if (party[i] is PK4 pk && pk.Species > 0 && !pk.IsEgg)
                list.Add(new ScannedMon(pk, true, $"Party #{i + 1}"));
        }

        var boxes = sav.BoxData;
        int slotsPerBox = sav.BoxSlotCount > 0 ? sav.BoxSlotCount : 30;
        for (int i = 0; i < boxes.Count; i++)
        {
            if (boxes[i] is PK4 pk && pk.Species > 0 && !pk.IsEgg)
            {
                int boxNum = (i / slotsPerBox) + 1;
                list.Add(new ScannedMon(pk, false, $"Box {boxNum}"));
            }
        }

        return list;
    }

    private static string GetPokemonDisplayName(EvalContext ctx, PK4 pk)
    {
        if (pk.IsNicknamed && !string.IsNullOrWhiteSpace(pk.Nickname))
            return pk.Nickname;
        return pk.Species < ctx.SpeciesNames.Length ? ctx.SpeciesNames[pk.Species] : $"#{pk.Species:D3}";
    }

    private static string FormatRatio(int current, int target, string? unit) =>
        string.IsNullOrWhiteSpace(unit)
            ? $"{current} / {target}"
            : $"{current} / {target} {unit}";

    private sealed record ScannedMon(PK4 Pk, bool IsParty, string Location);

    private sealed record EvalContext(
        SAV4HGSS Sav,
        GameManifest Manifest,
        HashSet<int> Mythicals,
        HashSet<int> JohtoExtras,
        List<ScannedMon> AllPokemon,
        string[] SpeciesNames,
        string[] ItemNames);
}
