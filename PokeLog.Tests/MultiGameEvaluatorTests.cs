using System.Buffers.Binary;
using PKHeX.Core;
using PokeLog.Services;
using Xunit;

namespace PokeLog.Tests;

public sealed class MultiGameEvaluatorTests
{
    private readonly PokemonSaveService _service = new();

    [Fact]
    public void Ruby_Evaluates4Stars_HoennBadges_Paintings_AndTowerStreak()
    {
        var sav = new SAV3RS { OT = "Brendan", TID16 = 11111, Version = GameVersion.R, Badges = 0xFF };
        sav.SetEventFlag(2052, true); // Hall of Fame
        sav.SetRecord((int)RecID3RuSa.BATTLE_TOWER_BEST_STREAK, 55);

        // Set all 200 non-mythical Hoenn species caught
        var manifest = _service.LoadManifest("ruby");
        foreach (int sp in manifest.RegionalSpeciesIds.Where(s => s is not (385 or 386)))
        {
            sav.SetSeen((ushort)sp, true);
            sav.SetCaught((ushort)sp, true);
        }

        // Fill all 5 Lilycove Museum paintings
        for (int i = 0; i < 5; i++)
        {
            var p = sav.LargeBlock.GetPainting(i, sav.Japanese);
            p.Species = (ushort)(252 + i);
            sav.LargeBlock.SetPainting(i, p);
        }

        var res = _service.AnalyzeSave(sav, "ruby.sav");

        Assert.Equal("Ruby", res.Snapshot.Trainer.GameVersionName);
        Assert.Equal(3, res.Snapshot.Trainer.Generation);
        Assert.Equal(8, res.Snapshot.Trainer.TotalBadgeCount);
        Assert.False(res.Snapshot.Trainer.HasSecondaryBadges);
        Assert.Equal(386, res.Snapshot.Pokedex.Entries.Count);
        Assert.Equal(4, res.Report.OfficialTier.EarnedStarCount);
        Assert.Equal(100.0, res.Report.OfficialTier.CompletionPercent);
        Assert.False(res.Report.ResultsById["tower_100_streak"].IsDone);
    }

    [Fact]
    public void Sapphire_DetectsVersion_AndKyogre()
    {
        var sav = new SAV3RS { OT = "May", Version = GameVersion.S };
        sav.SetCaught(382, true); // Kyogre

        var res = _service.AnalyzeSave(sav, "sapphire.sav");

        Assert.Equal("Sapphire", res.Snapshot.Trainer.GameVersionName);
        Assert.True(res.Report.ResultsById["legend_kyogre"].IsDone);
    }

    [Fact]
    public void Emerald_Evaluates14FrontierSymbols_Steven_AndTrainerHill()
    {
        var sav = new SAV3E { OT = "May", Version = GameVersion.E, Badges = 0xFF };
        sav.SetEventFlag(2148, true); // HoF
        sav.SetEventFlag(2084, true); // Steven Stone in Meteor Falls

        for (int i = 0; i < 7; i++)
        {
            var fac = (BattleFrontierFacility3)i;
            sav.SetEventFlag(BattleFrontier3.GetSymbolSilverFlagIndex(fac), true);
            sav.SetEventFlag(BattleFrontier3.GetSymbolGoldFlagIndex(fac), true);
        }

        foreach (var mode in Enum.GetValues<TrainerHillMode3E>())
            sav.LargeBlock.SetTrainerHillRecord(mode, 1200);

        var res = _service.AnalyzeSave(sav, "emerald.sav");

        Assert.Equal("Emerald", res.Snapshot.Trainer.GameVersionName);
        Assert.True(res.Report.ResultsById["star_frontier_gold_7"].IsDone);
        Assert.True(res.Report.ResultsById["bf_all_14"].IsDone);
        Assert.True(res.Report.ResultsById["boss_steven_meteor"].IsDone);
        Assert.True(res.Report.ResultsById["trainer_hill_all_4"].IsDone);
        Assert.Equal("14 / 14", res.Snapshot.HighlightStat1Value);
    }

    [Fact]
    public void FireRedAndLeafGreen_EvaluateStars_Minigames_NetworkMachine_AndStickers()
    {
        var fr = new SAV3FRLG { OT = "Red", Version = GameVersion.FR, Badges = 0xFF };
        fr.SetEventFlag(2092, true); // HoF
        fr.SetEventFlag(2116, true); // Celio Network Machine
        fr.SmallBlock.JoyfulJumpInRow = 210;
        fr.SmallBlock.JoyfulBerriesInRow = 205;
        fr.SetRecord((int)RecID3FRLG.ENTERED_HOF, 200);
        fr.SetRecord((int)RecID3FRLG.HATCHED_EGGS, 300);
        fr.SetRecord((int)RecID3FRLG.LINK_BATTLE_WINS, 100);

        for (ushort s = 1; s <= 150; s++)
            fr.SetCaught(s, true);

        var frRes = _service.AnalyzeSave(fr, "firered.sav");
        Assert.Equal("FireRed", frRes.Snapshot.Trainer.GameVersionName);
        Assert.True(frRes.Report.ResultsById["star_hall_of_fame"].IsDone);
        Assert.True(frRes.Report.ResultsById["star_kanto_dex_150"].IsDone);
        Assert.True(frRes.Report.ResultsById["star_joyful_minigames"].IsDone);
        Assert.True(frRes.Report.ResultsById["story_network_machine"].IsDone);
        Assert.True(frRes.Report.ResultsById["sticker_hof_200"].IsDone);
        Assert.True(frRes.Report.ResultsById["sticker_eggs_300"].IsDone);
        Assert.True(frRes.Report.ResultsById["sticker_link_100"].IsDone);
        Assert.Equal(3, frRes.Report.OfficialTier.EarnedStarCount);

        var lg = new SAV3FRLG { OT = "Leaf", Version = GameVersion.LG };
        var lgRes = _service.AnalyzeSave(lg, "leafgreen.sav");
        Assert.Equal("LeafGreen", lgRes.Snapshot.Trainer.GameVersionName);
        Assert.Equal(386, lgRes.Snapshot.Pokedex.Entries.Count);
    }

    [Fact]
    public void DiamondAndPearl_Evaluate5Stars_Underground_Contests_AndPoketch()
    {
        var dp = new SAV4DP { OT = "Lucas", Version = GameVersion.D, Badges = 0xFF };
        dp.SetEventFlag(2404, true); // HoF
        dp.SetEventFlag(2408, true); // Cool Master Contest
        dp.SetEventFlag(214, true);  // Stark Mountain
        dp.UG_FlagsCaptured = 50;
        BinaryPrimitives.WriteUInt16LittleEndian(dp.General[0x5FCA..], 102);

        for (int i = 0; i < 23; i++)
            dp.SetPoketchAppUnlocked((PoketchApp)i, true);

        var dRes = _service.AnalyzeSave(dp, "diamond.sav");
        Assert.Equal("Diamond", dRes.Snapshot.Trainer.GameVersionName);
        Assert.Equal(8, dRes.Snapshot.Trainer.TotalBadgeCount);
        Assert.Equal(4, dRes.Report.OfficialTier.EarnedStarCount);
        Assert.True(dRes.Report.ResultsById["star_hall_of_fame"].IsDone);
        Assert.True(dRes.Report.ResultsById["star_master_contest"].IsDone);
        Assert.True(dRes.Report.ResultsById["star_underground_flag"].IsDone);
        Assert.True(dRes.Report.ResultsById["star_battle_tower_100"].IsDone);
        Assert.True(dRes.Report.ResultsById["story_stark_mountain"].IsDone);
        Assert.True(dRes.Report.ResultsById["poketch_23_ingame"].IsDone);
        Assert.False(dRes.Report.ResultsById["poketch_25_all"].IsDone);

        var pearl = new SAV4DP { OT = "Dawn", TID16 = 33333, SID16 = 44444 };
        pearl.SetEventFlag(351, true);
        pearl.SetPartySlotAtIndex(new PK4 { Species = 393, CurrentLevel = 12, TID16 = 33333, SID16 = 44444, Version = GameVersion.P }, 0);
        var pRes = _service.AnalyzeSave(pearl, "generic_dp.sav");
        Assert.Equal("Pearl", pRes.Snapshot.Trainer.GameVersionName);
        Assert.True(pRes.Report.ResultsById["legend_palkia"].IsDone);
    }

    [Fact]
    public void Platinum_EvaluatesRelicBadgeBit4_FrontierPrintsWork79_AndVillaFurniture()
    {
        var pt = new SAV4Pt { OT = "Lucas", Version = GameVersion.Pt };
        pt.Badges = 1 << 4; // Relic Badge (bit 4 in save memory, even though 3rd gym in Platinum)
        pt.UG_FlagsCaptured = 60;
        BinaryPrimitives.WriteUInt16LittleEndian(pt.General[0x68E0..], 110);

        for (int i = 0; i < 5; i++)
            pt.SetWork(79 + i, (ushort)BattleFrontierPrintStatus4.SecondReceived);

        foreach (var piece in Enum.GetValues<VillaFurniture4>())
            pt.SetVillaFurniturePurchased(piece, true);

        var res = _service.AnalyzeSave(pt, "platinum.sav");

        Assert.Equal("Platinum", res.Snapshot.Trainer.GameVersionName);
        Assert.True(res.Report.ResultsById["badge_relic"].IsDone);
        Assert.False(res.Report.ResultsById["badge_cobble"].IsDone);
        Assert.True(res.Report.ResultsById["star_underground_flag"].IsDone);
        Assert.True(res.Report.ResultsById["star_battle_tower_100"].IsDone);
        Assert.True(res.Report.ResultsById["bf_all_10_prints"].IsDone);
        Assert.True(res.Report.ResultsById["villa_furniture_all"].IsDone);
    }

    [Fact]
    public void SoulSilver_DetectsVersion_AndGroudonLatios()
    {
        var ss = new SAV4HGSS { OT = "Lyra", Version = GameVersion.SS };
        ss.SetEventFlag(378, true); // Groudon (Embedded Tower)
        ss.SetWork(71, 1);          // Latios (Roaming Kanto)

        var res = _service.AnalyzeSave(ss, "soulsilver.sav");

        Assert.Equal("SoulSilver", res.Snapshot.Trainer.GameVersionName);
        Assert.True(res.Report.ResultsById["legend_groudon"].IsDone);
        Assert.True(res.Report.ResultsById["legend_latios"].IsDone);
    }
}
