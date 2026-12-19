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

    [Fact]
    public void BlackAndWhite_EvaluateAll5Upgrades_Badges_Subway_Musical_Entralink_AndSeasonalForms()
    {
        var black = new SAV5BW { OT = "Hilbert", Version = GameVersion.B };
        black.Misc.Badges = 0xFF;
        black.EventWork.SetEventFlag(2400, true); // Main Story Clear
        black.EventWork.SetEventFlag(307, true);  // Reshiram
        black.EventWork.SetEventFlag(1372, true); // Relic Crown
        black.Musical.UnlockAllMusicalProps();
        black.Entralink.BlackCityLevel = 30;
        black.Entralink.WhiteForestLevel = 30;
        black.BattleSubway.SuperSingleRecord = 49;
        black.BattleSubway.SuperDoubleRecord = 105;

        // Register all 4 seasonal forms of Deerling (585) and Sawsbuck (586)
        foreach (ushort sp in new ushort[] { 585, 586 })
        {
            var (start, count) = black.Zukan.GetFormIndex(sp);
            for (int f = 0; f < count; f++)
                black.Zukan.SetFormSeen(start + f, false, true);
        }

        // Catch all 636 non-Mythical National Dex species
        var manifest = _service.LoadManifest("black");
        var mythicals = manifest.MythicalSpeciesIds.ToHashSet();
        for (ushort s = 1; s <= 649; s++)
        {
            if (mythicals.Contains(s))
                continue;
            black.Zukan.SetSeen(s, 0, false, true);
            black.Zukan.SetCaught(s, true);
        }

        var bRes = _service.AnalyzeSave(black, "black.sav");

        Assert.Equal("Black", bRes.Snapshot.Trainer.GameVersionName);
        Assert.Equal(8, bRes.Snapshot.Trainer.TotalBadgeCount);
        Assert.Equal(5, bRes.Report.OfficialTier.EarnedStarCount);
        Assert.True(bRes.Report.ResultsById["star_main_story"].IsDone);
        Assert.True(bRes.Report.ResultsById["star_national_dex_636"].IsDone);
        Assert.True(bRes.Report.ResultsById["star_musical_props_100"].IsDone);
        Assert.True(bRes.Report.ResultsById["star_entralink_pass_powers"].IsDone);
        Assert.True(bRes.Report.ResultsById["star_subway_49"].IsDone);
        Assert.True(bRes.Report.ResultsById["legend_reshiram"].IsDone);
        Assert.True(bRes.Report.ResultsById["abyssal_relic_crown"].IsDone);
        Assert.True(bRes.Report.ResultsById["dex_seasonal_forms"].IsDone);
        Assert.True(bRes.Report.ResultsById["subway_105_lansat"].IsDone);
        Assert.False(bRes.Report.ResultsById["subway_203_starf"].IsDone);

        var white = new SAV5BW { OT = "Hilda", Version = GameVersion.W };
        white.EventWork.SetEventFlag(307, true);
        var wRes = _service.AnalyzeSave(white, "white.sav");
        Assert.Equal("White", wRes.Snapshot.Trainer.GameVersionName);
        Assert.True(wRes.Report.ResultsById["legend_zekrom"].IsDone);
    }

    [Fact]
    public void Black2AndWhite2_EvaluateAll5Upgrades_Medals_PWT_JoinAvenue_Keys_AndLegendaries()
    {
        var b2 = new SAV5B2W2 { OT = "Nate", Version = GameVersion.B2 };
        b2.Misc.Badges = 0xFF;
        b2.EventWork.SetEventFlag(2400, true); // Hall of Fame
        b2.EventWork.SetEventFlag(234, true);  // Zekrom
        b2.EventWork.SetEventFlag(420, true);  // Shiny Haxorus
        b2.EventWork.SetWork(399, 8);          // Abyssal Ruins Relic Crown
        b2.Entralink.BlackCityLevel = 30;
        b2.Entralink.WhiteForestLevel = 30;
        b2.PWT.SetPWTRecord(PWTRecordID.Champion, 1);
        b2.JoinAvenue.Settings.Rank = 100;

        // Obtain 200 medals including Masterpiece Star (217) & Tower Master (147)
        var today = new DateOnly(2026, 12, 18);
        for (int i = 0; i < 200; i++)
            b2.Medals[i].Obtain(today);
        b2.Medals[217].Obtain(today); // Masterpiece Star (All 40 Pokéstar movies)

        foreach (var k in Enum.GetValues<KeyType5>())
            b2.Keys.SetIsKeyObtained(k, true);

        var manifest = _service.LoadManifest("black2");
        var mythicals = manifest.MythicalSpeciesIds.ToHashSet();
        for (ushort s = 1; s <= 649; s++)
        {
            if (mythicals.Contains(s))
                continue;
            b2.Zukan.SetSeen(s, 0, false, true);
            b2.Zukan.SetCaught(s, true);
        }

        var b2Res = _service.AnalyzeSave(b2, "black2.sav");

        Assert.Equal("Black 2", b2Res.Snapshot.Trainer.GameVersionName);
        Assert.Equal(8, b2Res.Snapshot.Trainer.TotalBadgeCount);
        Assert.Equal(5, b2Res.Report.OfficialTier.EarnedStarCount);
        Assert.True(b2Res.Report.ResultsById["star_hall_of_fame"].IsDone);
        Assert.True(b2Res.Report.ResultsById["star_national_dex_636"].IsDone);
        Assert.True(b2Res.Report.ResultsById["star_pokestar_movies"].IsDone);
        Assert.True(b2Res.Report.ResultsById["star_pwt_champions"].IsDone);
        Assert.True(b2Res.Report.ResultsById["star_entralink_pass_powers"].IsDone);
        Assert.True(b2Res.Report.ResultsById["dungeon_area_10"].IsDone);
        Assert.True(b2Res.Report.ResultsById["medals_200_legend"].IsDone);
        Assert.False(b2Res.Report.ResultsById["medals_255_all"].IsDone);
        Assert.True(b2Res.Report.ResultsById["join_avenue_rank_100"].IsDone);
        Assert.True(b2Res.Report.ResultsById["unova_link_keys"].IsDone);
        Assert.True(b2Res.Report.ResultsById["static_shiny_haxorus"].IsDone);
        Assert.True(b2Res.Report.ResultsById["abyssal_relic_crown"].IsDone);

        var w2 = new SAV5B2W2 { OT = "Rosa", Version = GameVersion.W2 };
        w2.EventWork.SetEventFlag(234, true); // Reshiram
        w2.Medals[149].Obtain(today);         // Treehollow Master
        var w2Res = _service.AnalyzeSave(w2, "white2.sav");
        Assert.Equal("White 2", w2Res.Snapshot.Trainer.GameVersionName);
        Assert.True(w2Res.Report.ResultsById["legend_reshiram"].IsDone);
        Assert.True(w2Res.Report.ResultsById["dungeon_area_10"].IsDone);
    }

    [Fact]
    public void RedBlueYellow_EvaluateOfficial4_Badges_Dex150_SilphLapras_AndYellowFriendshipBeach()
    {
        var red = new SAV1(LanguageID.English, GameVersion.RB) { OT = "Red" };
        red.Badges = 0xFF;
        red.HallOfFameCount = 1;
        red.IsSilphLaprasReceived = true;
        red.SetEventFlag(2241, true); // Mewtwo
        for (ushort s = 1; s <= 150; s++)
        {
            red.SetSeen(s, true);
            red.SetCaught(s, true);
        }

        var rRes = _service.AnalyzeSave(red, "Pokemon Red.sav");
        Assert.Equal("Red", rRes.Snapshot.Trainer.GameVersionName);
        Assert.Equal(8, rRes.Snapshot.Trainer.TotalBadgeCount);
        Assert.Equal(4, rRes.Report.OfficialTier.EarnedStarCount);
        Assert.True(rRes.Report.ResultsById["star_hall_of_fame"].IsDone);
        Assert.True(rRes.Report.ResultsById["star_badges_8"].IsDone);
        Assert.True(rRes.Report.ResultsById["star_kanto_dex_150"].IsDone);
        Assert.True(rRes.Report.ResultsById["star_mewtwo"].IsDone);
        Assert.True(rRes.Report.ResultsById["gift_silph_lapras"].IsDone);
        Assert.False(rRes.Report.ResultsById["dex_kanto_151"].IsDone);

        var bRes = _service.AnalyzeSave(red, "Pokemon Blue.sav");
        Assert.Equal("Blue", bRes.Snapshot.Trainer.GameVersionName);

        var yellow = new SAV1(LanguageID.English, GameVersion.YW) { OT = "Ash" };
        yellow.PikaFriendship = 255;
        yellow.PikaBeachScore = 4250;
        yellow.SetEventFlag(168, true); // Bulbasaur gift
        var yRes = _service.AnalyzeSave(yellow, "yellow.sav");
        Assert.Equal("Yellow", yRes.Snapshot.Trainer.GameVersionName);
        Assert.True(yRes.Report.ResultsById["yellow_pika_friendship"].IsDone);
        Assert.True(yRes.Report.ResultsById["yellow_pika_beach"].IsDone);
        Assert.True(yRes.Report.ResultsById["yellow_gift_bulbasaur"].IsDone);
    }

    [Fact]
    public void GoldSilverCrystal_Evaluate16Badges_Red_Unown26_BlueCard_AndAlphChambers()
    {
        var gold = new SAV2(LanguageID.English, GameVersion.GS) { OT = "Ethan" };
        gold.Badges = 0xFFFF;
        gold.SetEventFlag(68, true);   // Hall of Fame
        gold.SetEventFlag(1890, true); // Red defeated
        gold.SetEventFlag(1873, true); // Red Gyarados
        for (ushort s = 1; s <= 250; s++)
        {
            gold.SetSeen(s, true);
            gold.SetCaught(s, true);
        }

        var gRes = _service.AnalyzeSave(gold, "Pokemon Gold.sav");
        Assert.Equal("Gold", gRes.Snapshot.Trainer.GameVersionName);
        Assert.Equal(16, gRes.Snapshot.Trainer.TotalBadgeCount);
        Assert.Equal(4, gRes.Report.OfficialTier.EarnedStarCount);
        Assert.True(gRes.Report.ResultsById["star_badges_16"].IsDone);
        Assert.True(gRes.Report.ResultsById["star_hall_of_fame"].IsDone);
        Assert.True(gRes.Report.ResultsById["star_defeat_red"].IsDone);
        Assert.True(gRes.Report.ResultsById["star_pokedex_250"].IsDone);
        Assert.True(gRes.Report.ResultsById["unown_dex_26"].IsDone);
        Assert.True(gRes.Report.ResultsById["static_red_gyarados"].IsDone);

        var sRes = _service.AnalyzeSave(gold, "Pokemon Silver.sav");
        Assert.Equal("Silver", sRes.Snapshot.Trainer.GameVersionName);

        var crystal = new SAV2(LanguageID.English, GameVersion.C) { OT = "Kris" };
        crystal.BlueCardPoints = 30;
        crystal.SetEventFlag(189, true); // Dratini
        crystal.SetEventFlag(830, true); // Odd Egg
        for (int w = 58; w <= 61; w++)
            crystal.SetWork(w, 1);

        var cRes = _service.AnalyzeSave(crystal, "crystal.sav");
        Assert.Equal("Crystal", cRes.Snapshot.Trainer.GameVersionName);
        Assert.True(cRes.Report.ResultsById["crystal_blue_card_30"].IsDone);
        Assert.True(cRes.Report.ResultsById["crystal_extremespeed_dratini"].IsDone);
        Assert.True(cRes.Report.ResultsById["crystal_odd_egg"].IsDone);
        Assert.True(cRes.Report.ResultsById["crystal_alph_chambers"].IsDone);
    }

    [Fact]
    public void XY_EvaluateGoldCard_KalosDex454_Maison_Chateau_Style_OPowers_SuperTraining_AndMegaStones()
    {
        var x = new SAV6XY { OT = "Calem", Version = GameVersion.X, Badges = 0xFF, BP = 420 };
        x.EventWork.SetEventFlag(2640, true); // Hall of Fame
        x.EventWork.SetWork(220, 3);          // National Dex + TMV Pass
        x.Zukan.IsNationalDexUnlocked = true;

        // 454 non-Mythical Kalos species: 453 native Kalos-born + 1 transferred from Gen 5 (#001 Bulbasaur)
        var manifest = _service.LoadManifest("x");
        var mythicals = manifest.MythicalSpeciesIds.ToHashSet();
        foreach (int sp in manifest.RegionalSpeciesIds.Where(s => !mythicals.Contains(s)))
        {
            if (sp == 1)
                x.Zukan.SetCaughtFlag((ushort)sp, GameVersion.B2);
            else
                x.Zukan.SetCaughtFlag((ushort)sp, GameVersion.X);
        }

        // Looker Ticket (712) in Key Items pouch + 27 Mega Stones in Items pouch (+ 1 held by party Lucario)
        var bag = x.Inventory;
        var keyPouch = bag.Pouches.First(p => p.Type == InventoryType.KeyItems);
        keyPouch.Items[0] = new InventoryItem { Index = 712, Count = 1 };

        var itemPouch = bag.Pouches.First(p => p.Type == InventoryType.Items);
        int slot = 0;
        for (int stoneId = 656; stoneId <= 683; stoneId++)
        {
            if (stoneId == 673)
                continue;
            itemPouch.Items[slot++] = new InventoryItem { Index = stoneId, Count = 1 };
        }
        bag.CopyTo(x);

        var lucario = new PK6 { Species = 448, CurrentLevel = 50, HeldItem = 673, Nickname = "Lucario" };
        x.SetPartySlotAtIndex(lucario, 0);

        // Battle Maison: all 5 Super formats >= 50, Single = 200
        x.Maison.SetMaisonStat(BattleStyle6.Single, streak: true, super: true, 200);
        x.Maison.SetMaisonStat(BattleStyle6.Double, streak: true, super: true, 55);
        x.Maison.SetMaisonStat(BattleStyle6.Triple, streak: true, super: true, 50);
        x.Maison.SetMaisonStat(BattleStyle6.Rotation, streak: true, super: true, 52);
        x.Maison.SetMaisonStat(BattleStyle6.Multi, streak: true, super: true, 60);

        // Battle Chateau Grand Duke & Lumiose Style 255
        x.SUBE.SetChateauByRank(5);
        x.Situation.Style = 255;

        // 4 Fine Dining Restaurants (9 perfect clears) & 5 Roller Skate Tricks
        for (int fid = 487; fid <= 495; fid++)
            x.EventWork.SetEventFlag(fid, true);
        x.EventWork.SetEventFlag(2670, true);
        x.EventWork.SetEventFlag(2672, true);
        x.EventWork.SetEventFlag(2673, true);
        x.EventWork.SetEventFlag(2675, true);
        x.EventWork.SetWork(227, 1);

        // All 30 Super Training Regimens (2..31) & all 17 Lv. 3 O-Powers
        for (int i = 2; i <= 31; i++)
            x.SuperTrain.SetTime1(i, 12.5f);
        x.OPower.UnlockAll();

        // 18 regional Vivillon forms
        var (vivStart, _) = x.Zukan.GetFormIndex(666);
        for (int f = 0; f < 18; f++)
            x.Zukan.SetFormSeen(vivStart + f, false, true);

        // Round-trip through raw 3DS extensionless `main` bytes (stamp standard Gen 6 BEEF magic at Length - 0x1F0)
        byte[] mainBytes = x.Write().ToArray();
        Assert.Equal(415_232, mainBytes.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(mainBytes.AsSpan(mainBytes.Length - 0x1F0, 4), 0x42454546u);
        var xRes = _service.LoadSaveBytes(mainBytes, "main");

        Assert.Equal("x", xRes.Snapshot.Trainer.GameId);
        Assert.Equal("X", xRes.Snapshot.Trainer.GameVersionName);
        Assert.Equal(6, xRes.Snapshot.Trainer.Generation);
        Assert.Equal(8, xRes.Snapshot.Trainer.TotalBadgeCount);
        Assert.Equal(721, xRes.Snapshot.Pokedex.Entries.Count);
        Assert.Equal(3, xRes.Report.OfficialTier.EarnedStarCount);
        Assert.Equal(100.0, xRes.Report.OfficialTier.CompletionPercent);

        // Foreign transferred #001 counts for Kalos Dex (454/454), while Kalos-Born Crown tracks native only (453/454)
        Assert.True(xRes.Report.ResultsById["star_kalos_dex_454"].IsDone);
        Assert.False(xRes.Report.ResultsById["dex_kalos_crowns"].IsDone);
        Assert.Equal(453, xRes.Report.ResultsById["dex_kalos_crowns"].Current);

        Assert.True(xRes.Report.ResultsById["story_looker_bureau"].IsDone);
        Assert.True(xRes.Report.ResultsById["story_kiloude_tmv"].IsDone);
        Assert.True(xRes.Report.ResultsById["maison_all_5_trophies"].IsDone);
        Assert.True(xRes.Report.ResultsById["maison_100_streak"].IsDone);
        Assert.True(xRes.Report.ResultsById["maison_200_streak"].IsDone);
        Assert.True(xRes.Report.ResultsById["chateau_grand_duke"].IsDone);
        Assert.True(xRes.Report.ResultsById["lumiose_max_style"].IsDone);
        Assert.True(xRes.Report.ResultsById["lumiose_restaurants"].IsDone);
        Assert.True(xRes.Report.ResultsById["lumiose_skate_tricks"].IsDone);
        Assert.True(xRes.Report.ResultsById["super_training_base_18"].IsDone);
        Assert.True(xRes.Report.ResultsById["super_training_secret_12"].IsDone);
        Assert.True(xRes.Report.ResultsById["opowers_all_17_lv3"].IsDone);
        Assert.True(xRes.Report.ResultsById["dex_vivillon_18"].IsDone);
        Assert.True(xRes.Report.ResultsById["collect_mega_stones_28"].IsDone);
        Assert.True(xRes.Report.ResultsById["battle_institute_master"].IsUnverified);
        Assert.Equal("200 / 50", xRes.Snapshot.HighlightStat1Value);
        Assert.Equal("255 / 255", xRes.Snapshot.HighlightStat2Value);

        // Verify Pokémon Y detection & Yveltal (#717)
        var y = new SAV6XY { OT = "Serena", Version = GameVersion.Y };
        y.Zukan.SetCaughtFlag(717, GameVersion.Y);
        byte[] yBytes = y.Write().ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(yBytes.AsSpan(yBytes.Length - 0x1F0, 4), 0x42454546u);
        var yRes = _service.LoadSaveBytes(yBytes, "main");
        Assert.Equal("y", yRes.Snapshot.Trainer.GameId);
        Assert.Equal("Y", yRes.Snapshot.Trainer.GameVersionName);
        Assert.True(yRes.Report.ResultsById["legend_yveltal"].IsDone);
    }

    [Fact]
    public void IncompleteGen5Save_ProducesClearDiagnosticMessage()
    {
        byte[] blank = new byte[0x80000];
        Array.Fill(blank, (byte)0xFF);

        string? blankMessage = PokemonSaveService.TryDescribeIncompleteSave(blank);
        Assert.NotNull(blankMessage);
        Assert.Contains("completely blank", blankMessage, StringComparison.OrdinalIgnoreCase);

        byte[] uninitializedBlack2 = new byte[0x80000];
        Array.Fill(uninitializedBlack2, (byte)0xFF);
        uninitializedBlack2[0x1941E] = (byte)LanguageID.Italian;
        uninitializedBlack2[0x1941F] = (byte)GameVersion.B2;

        string? b2Message = PokemonSaveService.TryDescribeIncompleteSave(uninitializedBlack2);
        Assert.NotNull(b2Message);
        Assert.Contains("Pokémon Black 2", b2Message);
        Assert.Contains("empty or incomplete", b2Message, StringComparison.OrdinalIgnoreCase);
    }
}
