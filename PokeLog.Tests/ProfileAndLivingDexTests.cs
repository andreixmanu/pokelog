using System.IO;
using PKHeX.Core;
using PokeLog.Models;
using PokeLog.Services;
using PokeLog.ViewModels;
using Xunit;

namespace PokeLog.Tests;

public sealed class ProfileAndLivingDexTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly PokemonSaveService _saveService = new();
    private readonly LivingDexService _livingDexService = new();

    public ProfileAndLivingDexTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"pokelog-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            try { Directory.Delete(_tempRoot, recursive: true); }
            catch { }
        }
    }

    [Fact]
    public void ProfileService_CreatesPersistsRenamesSwitchesAndDeletesProfiles()
    {
        string storeDir = Path.Combine(_tempRoot, "profiles");
        var service = new ProfileService(storeDir);
        service.Load();

        Assert.Single(service.Profiles);
        Assert.Equal(ProfileService.DefaultProfileName, service.ActiveProfile.Name);

        var second = service.CreateProfile("Living Dex Run");
        Assert.Equal(2, service.Profiles.Count);
        Assert.Equal(second.Id, service.ActiveProfile.Id);

        service.RenameProfile(second.Id, "Master Run");
        Assert.Equal("Master Run", service.ActiveProfile.Name);

        // Reload from disk to verify persistence.
        var reloaded = new ProfileService(storeDir);
        reloaded.Load();
        Assert.Equal(2, reloaded.Profiles.Count);
        Assert.Equal("Master Run", reloaded.ActiveProfile.Name);

        // Switching and deleting restores a valid active profile.
        string firstId = reloaded.Profiles[0].Id;
        reloaded.SetActiveProfile(firstId);
        Assert.Equal(firstId, reloaded.ActiveProfile.Id);

        reloaded.DeleteProfile(second.Id);
        Assert.Single(reloaded.Profiles);

        // Deleting the last profile recreates a fresh default profile.
        reloaded.DeleteProfile(firstId);
        Assert.Single(reloaded.Profiles);
        Assert.Equal(ProfileService.DefaultProfileName, reloaded.ActiveProfile.Name);
    }

    [Fact]
    public void ProfileService_ImportAndOverwrite_TracksStateAndUpdatesCopy()
    {
        string storeDir = Path.Combine(_tempRoot, "profiles");
        var profiles = new ProfileService(storeDir);
        profiles.Load();

        var savV1 = CreateHeartGoldSave("Ethan", badges: 0x01, caughtSpecies: [152, 155]);
        string pathV1 = WriteSave("hg_v1.sav", savV1);
        var analysisV1 = _saveService.LoadSave(pathV1);

        Assert.Equal(ProfileSaveState.NotInProfile, profiles.GetSaveState(profiles.ActiveProfile.Id, "heartgold", pathV1));

        var entryV1 = profiles.ImportSave(profiles.ActiveProfile.Id, pathV1, analysisV1);
        double pctV1 = entryV1.OfficialPercent;
        Assert.Equal("heartgold", entryV1.GameId);
        Assert.Equal(ProfileSaveState.UpToDate, profiles.GetSaveState(profiles.ActiveProfile.Id, "heartgold", pathV1));
        Assert.True(File.Exists(profiles.GetStoredSavePath(profiles.ActiveProfile.Id, entryV1)));

        // Play further and save an updated file.
        var savV2 = CreateHeartGoldSave("Ethan", badges: 0xFF, caughtSpecies: [152, 155, 158, 250]);
        string pathV2 = WriteSave("hg_v2.sav", savV2);
        var analysisV2 = _saveService.LoadSave(pathV2);

        Assert.Equal(ProfileSaveState.Differs, profiles.GetSaveState(profiles.ActiveProfile.Id, "heartgold", pathV2));

        var entryV2 = profiles.ImportSave(profiles.ActiveProfile.Id, pathV2, analysisV2);
        Assert.Single(profiles.ActiveProfile.Saves);
        Assert.Equal(ProfileSaveState.UpToDate, profiles.GetSaveState(profiles.ActiveProfile.Id, "heartgold", pathV2));
        Assert.True(entryV2.OfficialPercent > pctV1);

        profiles.RemoveSave(profiles.ActiveProfile.Id, "heartgold");
        Assert.Empty(profiles.ActiveProfile.Saves);
    }

    [Fact]
    public void LivingDexService_AggregatesAcrossSavesWithOwnedLocationsAndShinyFlag()
    {
        // HeartGold: Chikorita (#152) in Party Lv.40 Shiny, Pikachu (#025) caught in Dex only, Bulbasaur (#001) seen only.
        var hg = CreateHeartGoldSave("Gold", badges: 0xFF, caughtSpecies: [25, 152], seenSpecies: [1]);
        var shinyChikorita = new PK4
        {
            Species = 152,
            CurrentLevel = 40,
            Nickname = "Leafy",
            IsNicknamed = true,
            TID16 = 12345,
            SID16 = 54321,
        };
        shinyChikorita.SetShiny();
        hg.SetPartySlotAtIndex(shinyChikorita, 0);

        // Emerald: Bulbasaur (#001) in Box 2 Lv.12 (caught), Pikachu (#025) in Box 1 Lv.22.
        var em = new SAV3E { OT = "May", TID16 = 22222 };
        em.SetCaught(1, true);
        em.SetCaught(25, true);
        var boxPika = new PK3 { Species = 25, CurrentLevel = 22, Nickname = "PIKACHU" };
        var boxBulba = new PK3 { Species = 1, CurrentLevel = 12, Nickname = "BULBASAUR" };
        em.SetBoxSlotAtIndex(boxPika, 0, 0);
        em.SetBoxSlotAtIndex(boxBulba, 1, 0); // First slot of Box 2

        var hgResult = _saveService.AnalyzeSave(hg, "heartgold", "hg.sav");
        var emResult = _saveService.AnalyzeSave(em, "emerald", "em.sav");

        var report = _livingDexService.BuildReport([hgResult.Snapshot, emResult.Snapshot]);

        Assert.Equal(LivingDexReport.NationalTotal, report.Total);
        Assert.Equal(2, report.SaveCount);
        Assert.Equal(3, report.CaughtCount);
        Assert.Equal(0, report.SeenOnlyCount);
        Assert.Equal(3, report.OwnedCount);

        // #001 Bulbasaur: Caught in Emerald (Box 2) and Seen in HeartGold -> overall Caught with 2 sources.
        var bulba = report.Entries[0];
        Assert.Equal(DexEntryStatus.Caught, bulba.Status);
        Assert.Equal(2, bulba.Sources.Count);
        Assert.Equal("emerald", bulba.Sources[0].GameId);
        Assert.Single(bulba.Sources[0].Specimens);
        Assert.Equal("Box 2", bulba.Sources[0].Specimens[0].LocationDisplay);
        Assert.Equal("heartgold", bulba.Sources[1].GameId);
        Assert.Equal(DexEntryStatus.SeenOnly, bulba.Sources[1].Status);

        // #025 Pikachu: Stored in Emerald Box 1, registered-only in HeartGold.
        var pika = report.Entries[24];
        Assert.Equal(DexEntryStatus.Caught, pika.Status);
        Assert.Equal(2, pika.Sources.Count);
        Assert.Equal("emerald", pika.Sources[0].GameId);
        Assert.Equal("Box 1", pika.Sources[0].Specimens[0].LocationDisplay);
        Assert.Equal("heartgold", pika.Sources[1].GameId);
        Assert.Empty(pika.Sources[1].Specimens);

        // #152 Chikorita: Shiny in HeartGold Party Lv.40 nicknamed "Leafy".
        var chik = report.Entries[151];
        Assert.True(chik.HasShiny);
        Assert.Single(chik.Sources);
        Assert.True(chik.Sources[0].Specimens[0].IsInParty);
        Assert.True(chik.Sources[0].Specimens[0].IsShiny);
        Assert.Contains("Leafy", chik.Sources[0].Specimens[0].Summary);
    }

    [Fact]
    public void MainViewModel_ProfileOverwriteAndGlobalPercentage_UpdatesAcrossModes()
    {
        string storeDir = Path.Combine(_tempRoot, "vm-profiles");
        var profiles = new ProfileService(storeDir);
        var vm = new MainViewModel(_saveService, profiles, _livingDexService);

        Assert.Equal(0.0, vm.Profile.GlobalCompletionPercent);
        Assert.False(vm.HasSave);

        // First import auto-adds HeartGold to Profile 1.
        string hgPath1 = WriteSave("hg_initial.sav", CreateHeartGoldSave("Ethan", badges: 0x01, caughtSpecies: [152]));
        vm.LoadSaveFile(hgPath1);

        Assert.True(vm.HasSave);
        Assert.False(vm.HasPendingOverwrite);
        Assert.Single(vm.Profile.GameCards);
        double initialOfficialGlobal = vm.Profile.GlobalCompletionPercent;
        Assert.True(initialOfficialGlobal > 0);
        Assert.Equal(1, vm.LivingDex.CaughtCount);

        // Switching to Absolute mode updates global completion percentage.
        vm.IsAbsoluteMode = true;
        double initialAbsoluteGlobal = vm.Profile.GlobalCompletionPercent;
        Assert.NotEqual(initialOfficialGlobal, initialAbsoluteGlobal);
        vm.IsAbsoluteMode = false;

        // Dropping a newer HeartGold save prompts to overwrite instead of silently replacing.
        string hgPath2 = WriteSave("hg_later.sav", CreateHeartGoldSave("Ethan", badges: 0xFF, caughtSpecies: [152, 155, 158]));
        vm.LoadSaveFile(hgPath2);

        Assert.True(vm.HasPendingOverwrite);
        Assert.Equal(1, vm.LivingDex.CaughtCount); // Still reflects previous stored save until confirmed.

        // Confirm overwrite updates stored save, global %, and Living Dex.
        vm.OverwriteActiveSaveInProfileCommand.Execute(null);
        Assert.False(vm.HasPendingOverwrite);
        Assert.Equal(3, vm.LivingDex.CaughtCount);
        Assert.True(vm.Profile.GlobalCompletionPercent > initialOfficialGlobal);

        // Creating a second profile isolates saves and resets global %.
        vm.CreateProfile("Second Run");
        Assert.Equal(0.0, vm.Profile.GlobalCompletionPercent);
        Assert.Empty(vm.Profile.GameCards);
        Assert.Equal(0, vm.LivingDex.CaughtCount);
        Assert.Null(vm.DualScreen.SelectedDexEntry);
        Assert.Null(vm.DualScreen.SelectedMilestoneCategory);
    }

    [Fact]
    public void ProfileService_RejectsUnsafeProfileIdsAndFilenamesOnLoad()
    {
        string storeDir = Path.Combine(_tempRoot, "unsafe-profiles");
        Directory.CreateDirectory(storeDir);

        string maliciousJson = """
        {
          "SchemaVersion": 1,
          "ActiveProfileId": "../escape",
          "Profiles": [
            { "Id": "../escape", "Name": "Bad", "Saves": [] },
            { "Id": "good123", "Name": "Valid", "Saves": [
              { "GameId": "heartgold", "StoredFileName": "../../secret.sav" }
            ]}
          ]
        }
        """;
        File.WriteAllText(Path.Combine(storeDir, "profiles.json"), maliciousJson);

        var service = new ProfileService(storeDir);
        service.Load();

        Assert.Single(service.Profiles);
        Assert.Equal("good123", service.ActiveProfile.Id);
        Assert.Empty(service.ActiveProfile.Saves);
    }

    [Fact]
    public void PokedexViewModel_Uses26ForGen2UnownAnd28ForGen4Unown()
    {
        var vm = new PokedexViewModel();

        var gold = new SAV2(version: GameVersion.GD) { OT = "Gold" };
        gold.SetCaught(201, true);
        var goldResult = _saveService.AnalyzeSave(gold, "gold.sav");
        vm.Load(goldResult.Snapshot.Pokedex);
        Assert.Equal("Unown 26/26", vm.UnownDisplay);

        var hg = CreateHeartGoldSave("Ethan", badges: 0x01, caughtSpecies: []);
        var hgResult = _saveService.AnalyzeSave(hg, "heartgold.sav");
        vm.Load(hgResult.Snapshot.Pokedex);
        Assert.Equal("Unown 0/28", vm.UnownDisplay);
    }

    [Fact]
    public void MainViewModel_ResyncsDualScreenSelectionAcrossTierToggleAndClose()
    {
        string storeDir = Path.Combine(_tempRoot, "ds-sync");
        var vm = new MainViewModel(_saveService, new ProfileService(storeDir), _livingDexService);

        string hgPath = WriteSave("hg_ds.sav", CreateHeartGoldSave("Ethan", badges: 0x01, caughtSpecies: [152]));
        vm.LoadSaveFile(hgPath);

        Assert.NotNull(vm.DualScreen.SelectedDexEntry);
        var officialCategory = vm.DualScreen.SelectedMilestoneCategory;
        Assert.NotNull(officialCategory);

        vm.IsAbsoluteMode = true;
        Assert.NotNull(vm.DualScreen.SelectedMilestoneCategory);
        Assert.NotSame(officialCategory, vm.DualScreen.SelectedMilestoneCategory);

        vm.CloseSaveCommand.Execute(null);
        Assert.Null(vm.DualScreen.SelectedDexEntry);
        Assert.Null(vm.DualScreen.SelectedMilestoneCategory);
    }

    private static SAV4HGSS CreateHeartGoldSave(string ot, byte badges, int[] caughtSpecies, int[]? seenSpecies = null)
    {
        byte[] raw = new byte[SaveUtil.SIZE_G4RAW];
        WriteHgssFooter(raw, 0x00000, 0xF628, 0, 2);
        WriteHgssFooter(raw, 0x0F700, 0x12310, 1, 2);
        WriteHgssFooter(raw, 0x40000, 0xF628, 0, 1);
        WriteHgssFooter(raw, 0x4F700, 0x12310, 1, 1);

        var sav = new SAV4HGSS(raw)
        {
            OT = ot,
            TID16 = 12345,
            Version = GameVersion.HG,
            Badges = badges,
            PlayedHours = 12,
            PlayedMinutes = 30,
        };

        foreach (int s in caughtSpecies)
        {
            sav.Dex.SetSeen((ushort)s, true);
            sav.Dex.SetCaught((ushort)s, true);
        }

        if (seenSpecies is not null)
        {
            foreach (int s in seenSpecies)
                sav.Dex.SetSeen((ushort)s, true);
        }

        return sav;
    }

    private static void WriteHgssFooter(byte[] buf, int blockStart, int blockSize, ushort blockId, uint counter)
    {
        int footer = blockStart + blockSize - 0x10;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(footer + 0x00), counter);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(footer + 0x04), (uint)blockSize);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(footer + 0x08), SAV4.MAGIC_JAPAN_INTL);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(footer + 0x0C), blockId);
        ushort crc = Checksums.CRC16_CCITT(buf.AsSpan(blockStart, blockSize - 0x10));
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(footer + 0x0E), crc);
    }

    private string WriteSave(string fileName, SaveFile sav)
    {
        string path = Path.Combine(_tempRoot, fileName);
        File.WriteAllBytes(path, sav.Write().ToArray());
        return path;
    }
}
