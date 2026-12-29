using System.Buffers.Binary;
using PKHeX.Core;
using PokeLog.Engine;
using PokeLog.Models;
using PokeLog.Services;
using Xunit;

namespace PokeLog.Tests;

public sealed class CompletionEvaluatorTests
{
    private readonly PokemonSaveService _service = new();

    [Fact]
    public void BlankSave_ReportsZeroProgress_AndGuardsUnownZeroBuffer()
    {
        var sav = new SAV4HGSS { OT = "Ethan", TID16 = 12345, Version = GameVersion.HG };
        var result = _service.AnalyzeSave(sav, "blank.sav");

        Assert.Equal(0, result.Report.OfficialTier.CompletedCount);
        Assert.Equal(22, result.Report.OfficialTier.VerifiedCount);
        Assert.Equal(0, result.Report.OfficialTier.EarnedStarCount);
        Assert.Equal(0, result.Report.AbsoluteTier.CompletedCount);
        Assert.Equal(2, result.Report.AbsoluteTier.UnverifiedCount);
        Assert.Equal(0, result.Snapshot.Pokedex.UnownFormsCaught);
        Assert.Equal(493, result.Snapshot.Pokedex.Entries.Count);
        Assert.Equal(256, result.Snapshot.Pokedex.Entries.Count(e => e.IsJohto));
        Assert.Equal(484, result.Snapshot.Pokedex.Entries.Count(e => e.IsRequiredForOfficialNational));
    }

    [Fact]
    public void MidGameSave_TracksPartialStarsBadgesDexAndFrontier()
    {
        var sav = new SAV4HGSS
        {
            OT = "Gold",
            TID16 = 54321,
            Version = GameVersion.HG,
            Money = 250_000,
            PlayedHours = 42,
            PlayedMinutes = 17,
        };
        sav.Dex.ClearUnownForms();
        sav.Badges = 0xFF; // 8 Johto badges
        sav.SetEventFlag(2404, true); // Hall of Fame

        var typhlosion = new PK4
        {
            Species = 157,
            CurrentLevel = 65,
            ShinyLeaf = 0b00_0_00111, // 3 Shiny Leaves
            Nickname = "Blaze",
            IsNicknamed = true,
        };
        sav.SetPartySlotAtIndex(typhlosion, 0);

        BinaryPrimitives.WriteUInt16LittleEndian(sav.General[0x5264..], 42); // Battle Tower Singles max
        sav.SetWork(77, (ushort)BattleFrontierPrintStatus4.FirstReceived); // Battle Tower Silver Print

        for (ushort s = 1; s <= 150; s++)
        {
            sav.Dex.SetSeen(s, true);
            sav.Dex.SetCaught(s, true);
        }

        for (ushort s = 151; s <= 160; s++)
            sav.Dex.SetSeen(s, true);

        var result = _service.AnalyzeSave(sav, "mid.sav");

        Assert.Equal(1, result.Report.OfficialTier.EarnedStarCount);
        Assert.Equal(8, result.Snapshot.Trainer.JohtoBadgeCount);
        Assert.Equal(0, result.Snapshot.Trainer.KantoBadgeCount);

        var leafResult = result.Report.ResultsById["star_leaf_crown"];
        Assert.False(leafResult.IsDone);
        Assert.Equal(3, leafResult.Current);
        Assert.Equal(5, leafResult.Target);

        var towerResult = result.Report.ResultsById["star_battle_tower_100"];
        Assert.False(towerResult.IsDone);
        Assert.Equal(42, towerResult.Current);

        Assert.True(result.Report.ResultsById["bf_tower_silver"].IsDone);
        Assert.False(result.Report.ResultsById["bf_tower_gold"].IsDone);
        Assert.Equal(151, result.Snapshot.Pokedex.NationalCaught);
        Assert.Equal(9, result.Snapshot.Pokedex.Entries.Count(e => e.Status == DexEntryStatus.SeenOnly));
    }

    [Fact]
    public void Official100Save_AchievesFiveStarsAnd100PercentOfficial()
    {
        var sav = BuildOfficial100Save();
        var result = _service.AnalyzeSave(sav, "official100.sav");

        Assert.Equal(5, result.Report.OfficialTier.EarnedStarCount);
        Assert.Equal(result.Report.OfficialTier.VerifiedCount, result.Report.OfficialTier.CompletedCount);
        Assert.Equal(100.0, result.Report.OfficialTier.CompletionPercent);
        Assert.Equal(16, result.Snapshot.Trainer.TotalBadgeCount);
        Assert.Equal(484, result.Snapshot.Pokedex.Official484Caught);
        Assert.False(result.Report.ResultsById["dex_national_493"].IsDone);
    }

    [Fact]
    public void Absolute100Save_CompletesAllVerifiedItems_AndPreservesUnverifiedItems()
    {
        var sav = BuildOfficial100Save();

        // Full 493 Pokédex + 28 Unown forms
        for (ushort s = 1; s <= 493; s++)
        {
            sav.Dex.SetSeen(s, true);
            sav.Dex.SetCaught(s, true);
        }

        for (byte f = 0; f < 28; f++)
            sav.Dex.AddUnownForm(f);

        // Ruins of Alph chambers + Legendaries + Static encounters + 16 Dojo rematches
        int[] flags =
        [
            539, 541, 543, 545,
            278, 279, 373, 364, 330, 365, 363, 378, 379,
            362, 371, 361,
            693, 694, 695, 696, 697, 698, 699, 700,
            701, 702, 703, 704, 705, 706, 707, 708,
        ];
        foreach (int f in flags)
            sav.SetEventFlag(f, true);

        foreach (int w in new[] { 69, 70, 71 })
            sav.SetWork(w, 1);

        // All 10 Battle Frontier Prints (Silver + Gold)
        for (int w = 77; w <= 81; w++)
            sav.SetWork(w, (ushort)BattleFrontierPrintStatus4.SecondReceived);

        // All 40 Pokéathlon Basement Trophies + 27 Data Cards
        var pa = sav.Pokeathlon;
        for (PokeathlonStat4 stat = 0; stat < PokeathlonStat4.Count; stat++)
        {
            var record = pa.GetCourseRecord(stat);
            record.ScoreMax = 500;
        }

        for (ushort s = 1; s <= 200; s++)
            pa.Medals.SetMedal(s, PokeathlonMedalManager4.MaxMedalBits);

        pa.SetBestScore(PokeathlonEvent4.HurdleDash, 150);
        pa.SetBestScore(PokeathlonEvent4.RelayRun, 180);
        SetPokeathlonEvent(pa, PokeathlonEvent4.PennantCapture, 55, 165);
        SetPokeathlonEvent(pa, PokeathlonEvent4.CirclePush, 62, 186);
        SetPokeathlonEvent(pa, PokeathlonEvent4.BlockSmash, 140, 140);
        SetPokeathlonEvent(pa, PokeathlonEvent4.DiscCatch, 75, 130);
        SetPokeathlonEvent(pa, PokeathlonEvent4.LampJump, 520, 148);
        SetPokeathlonEvent(pa, PokeathlonEvent4.RingDrop, 110, 165);
        SetPokeathlonEvent(pa, PokeathlonEvent4.SnowThrow, 60, 180);
        SetPokeathlonEvent(pa, PokeathlonEvent4.GoalRoll, 10, 150);
        pa.FlagsDataCard = Pokeathlon4.DataCardAllObtained;

        // 92 TMs + 8 HMs + 24 Permanent Key Items
        var bag = sav.Inventory;
        var tmPouch = bag.GetPouch(InventoryType.TMHMs);
        for (ushort id = 328; id <= 427; id++)
            tmPouch.GiveItem(bag, id, 1);

        var keyPouch = bag.GetPouch(InventoryType.KeyItems);
        ushort[] keyIds =
        [
            434, 435, 437, 444, 445, 446, 447, 450,
            456, 465, 468, 469, 470, 471, 472, 474,
            477, 480, 482, 483, 501, 502, 532, 535,
        ];
        foreach (ushort id in keyIds)
            keyPouch.GiveItem(bag, id, 1);
        bag.CopyTo(sav);

        var result = _service.AnalyzeSave(sav, "absolute100.sav");

        Assert.Equal(result.Report.AbsoluteTier.VerifiedCount, result.Report.AbsoluteTier.CompletedCount);
        Assert.Equal(100.0, result.Report.AbsoluteTier.CompletionPercent);
        Assert.Equal(2, result.Report.AbsoluteTier.UnverifiedCount);
        Assert.True(result.Report.ResultsById["boss_e4_rematch"].IsUnverified);
        Assert.Equal("Unverified", result.Report.ResultsById["boss_e4_rematch"].DisplayProgress);
        Assert.True(result.Report.ResultsById["collect_commemorative_photos"].IsUnverified);
    }

    [Fact]
    public void PokedexSpeciesRule_EvaluatesCaughtSeenAndMissing()
    {
        var sav = new SAV4HGSS();
        sav.Dex.ClearUnownForms();
        sav.Dex.SetCaught(250, true);
        sav.Dex.SetSeen(249, true);

        var manifest = new GameManifest
        {
            GameId = "test",
            Title = "Test",
            Tiers = [new CompletionTier { Id = "official_100", Name = "Official", IncludesTiers = ["official_100"] }],
            Categories =
            [
                new CategoryDefinition
                {
                    Id = "dex",
                    Name = "Dex",
                    Items =
                    [
                        new ChecklistItem
                        {
                            Id = "ho_oh",
                            Title = "Ho-Oh",
                            Tier = "official_100",
                            Rule = new CheckRule { Type = "pokedex_species", SpeciesId = 250, Mode = "caught" },
                        },
                        new ChecklistItem
                        {
                            Id = "lugia",
                            Title = "Lugia",
                            Tier = "official_100",
                            Rule = new CheckRule { Type = "pokedex_species", SpeciesId = 249, Mode = "caught" },
                        },
                        new ChecklistItem
                        {
                            Id = "mewtwo",
                            Title = "Mewtwo",
                            Tier = "official_100",
                            Rule = new CheckRule { Type = "pokedex_species", SpeciesId = 150, Mode = "caught" },
                        },
                    ],
                },
            ],
        };

        var evaluator = new CompletionEvaluator();
        var report = evaluator.Evaluate(sav, manifest);

        Assert.True(report.ResultsById["ho_oh"].IsDone);
        Assert.Equal("Caught", report.ResultsById["ho_oh"].DisplayProgress);
        Assert.False(report.ResultsById["lugia"].IsDone);
        Assert.Equal("Seen Only", report.ResultsById["lugia"].DisplayProgress);
        Assert.False(report.ResultsById["mewtwo"].IsDone);
        Assert.Equal("Missing", report.ResultsById["mewtwo"].DisplayProgress);
    }

    [Fact]
    public void TierCompletionPercent_ReflectsPartialPokedexProgress_WithoutChangingPokedexCounts()
    {
        var manifest = _service.LoadManifest();
        var mythicals = manifest.MythicalSpeciesIds.ToHashSet();

        SAV4HGSS CreateWithCaught(int caughtTarget)
        {
            var sav = new SAV4HGSS { OT = "Ethan", TID16 = 123, Version = GameVersion.HG };
            sav.Dex.ClearUnownForms();
            int count = 0;
            for (ushort sp = 1; sp <= 493 && count < caughtTarget; sp++)
            {
                if (mythicals.Contains(sp))
                    continue;
                sav.Dex.SetCaught(sp, true);
                count++;
            }
            return sav;
        }

        var lowResult = _service.AnalyzeSave(CreateWithCaught(20), "low.sav");
        var highResult = _service.AnalyzeSave(CreateWithCaught(350), "high.sav");

        Assert.Equal(20, lowResult.Snapshot.Pokedex.NationalCaught);
        Assert.Equal(350, highResult.Snapshot.Pokedex.NationalCaught);
        Assert.True(highResult.Report.OfficialTier.CompletionPercent > lowResult.Report.OfficialTier.CompletionPercent);
        Assert.True(highResult.Report.AbsoluteTier.CompletionPercent > lowResult.Report.AbsoluteTier.CompletionPercent);
    }

    private SAV4HGSS BuildOfficial100Save()
    {
        var manifest = _service.LoadManifest();
        var mythicals = manifest.MythicalSpeciesIds.ToHashSet();

        var sav = new SAV4HGSS { OT = "Lyra", TID16 = 777, Version = GameVersion.HG };
        sav.Dex.ClearUnownForms();
        sav.Badges = 0xFF;
        sav.Badges16 = 0xFF;
        sav.SetWork(253, 1); // Red defeated
        sav.SetEventFlag(2404, true); // Hall of Fame
        sav.SetEventFlag(241, true); // Pokéathlon records
        sav.SetPartySlotAtIndex(new PK4 { Species = 250, CurrentLevel = 100, ShinyLeaf = 0x3F }, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(sav.General[0x5268..], 100); // Battle Tower Doubles 100 streak

        for (ushort s = 1; s <= 493; s++)
        {
            if (!mythicals.Contains(s))
                sav.Dex.SetCaught(s, true);
        }

        return sav;
    }

    private static void SetPokeathlonEvent(Pokeathlon4 pa, PokeathlonEvent4 evt, ushort rawRecord, ushort athletePoints)
    {
        var data = pa.GetEventSelf(evt);
        var rec = data.GetRecord(0);
        rec.Record = rawRecord;
        pa.SetBestScore(evt, athletePoints);
    }
}
