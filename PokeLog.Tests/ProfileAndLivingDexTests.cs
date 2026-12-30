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
    public void ProfileService_ExportAndImportBackup_RoundTripsSavesAndHandlesCollisions()
    {
        string sourceStoreDir = Path.Combine(_tempRoot, "store-source");
        var sourceProfiles = new ProfileService(sourceStoreDir);
        sourceProfiles.Load();

        var runProfile = sourceProfiles.CreateProfile("Master Run");
        var hgSav = CreateHeartGoldSave("Ethan", badges: 0xFF, caughtSpecies: [152, 155, 250]);
        string hgPath = WriteSave("hg_backup_src.sav", hgSav);
        var hgAnalysis = _saveService.LoadSave(hgPath);
        var originalEntry = sourceProfiles.ImportSave(runProfile.Id, hgPath, hgAnalysis);

        string backupPath = Path.Combine(_tempRoot, "MasterRun.pkl");
        sourceProfiles.ExportProfileBackup(runProfile.Id, backupPath);
        Assert.True(File.Exists(backupPath));

        // Restore into a completely fresh profile store (e.g., new machine or clean install).
        string targetStoreDir = Path.Combine(_tempRoot, "store-target");
        var targetProfiles = new ProfileService(targetStoreDir);
        targetProfiles.Load();

        var restored = targetProfiles.ImportProfileBackup(backupPath);
        Assert.Equal("Master Run", restored.Name);
        Assert.Equal(restored.Id, targetProfiles.ActiveProfile.Id);
        Assert.Single(restored.Saves);
        Assert.Equal("heartgold", restored.Saves[0].GameId);
        Assert.Equal(originalEntry.Sha256, restored.Saves[0].Sha256);

        string restoredSavePath = targetProfiles.GetStoredSavePath(restored.Id, restored.Saves[0]);
        Assert.True(File.Exists(restoredSavePath));
        var reanalyzed = _saveService.LoadSave(restoredSavePath, preferredGameId: "heartgold");
        Assert.Equal("Ethan", reanalyzed.Snapshot.Trainer.Name);

        // Restoring the same backup again disambiguates the profile name instead of colliding.
        var restoredAgain = targetProfiles.ImportProfileBackup(backupPath);
        Assert.Equal("Master Run (2)", restoredAgain.Name);
        Assert.NotEqual(restored.Id, restoredAgain.Id);

        // Invalid backup files fail cleanly with InvalidDataException.
        string corruptPath = Path.Combine(_tempRoot, "not-a-backup.pkl");
        File.WriteAllText(corruptPath, "not a zip archive");
        Assert.Throws<InvalidDataException>(() => targetProfiles.ImportProfileBackup(corruptPath));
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

    [Theory]
    [InlineData("Bulbasaur", "https://bulbapedia.bulbagarden.net/wiki/Bulbasaur_(Pok%C3%A9mon)")]
    [InlineData("Nidoran♀", "https://bulbapedia.bulbagarden.net/wiki/Nidoran%E2%99%80_(Pok%C3%A9mon)")]
    [InlineData("Nidoran♂", "https://bulbapedia.bulbagarden.net/wiki/Nidoran%E2%99%82_(Pok%C3%A9mon)")]
    [InlineData("Farfetch\u2019d", "https://bulbapedia.bulbagarden.net/wiki/Farfetch%27d_(Pok%C3%A9mon)")]
    [InlineData("Mr. Mime", "https://bulbapedia.bulbagarden.net/wiki/Mr._Mime_(Pok%C3%A9mon)")]
    [InlineData("Porygon2", "https://bulbapedia.bulbagarden.net/wiki/Porygon2_(Pok%C3%A9mon)")]
    [InlineData("Ho-Oh", "https://bulbapedia.bulbagarden.net/wiki/Ho-Oh_(Pok%C3%A9mon)")]
    [InlineData("Mime Jr.", "https://bulbapedia.bulbagarden.net/wiki/Mime_Jr._(Pok%C3%A9mon)")]
    [InlineData("Porygon-Z", "https://bulbapedia.bulbagarden.net/wiki/Porygon-Z_(Pok%C3%A9mon)")]
    public void LivingDexEntry_BuildBulbapediaUrl_FormatsSpeciesNamesCorrectly(string speciesName, string expectedUrl)
    {
        Assert.Equal(expectedUrl, LivingDexEntry.BuildBulbapediaUrl(speciesName));
    }

    [Fact]
    public void LivingDex_AllNationalSpecies_ProduceValidBulbapediaUrlsAndOpenCommandWorks()
    {
        var report = _livingDexService.BuildReport([]);
        Assert.Equal(LivingDexReport.NationalTotal, report.Entries.Count);

        foreach (var entry in report.Entries)
        {
            Assert.StartsWith("https://bulbapedia.bulbagarden.net/wiki/", entry.BulbapediaUrl);
            Assert.EndsWith("_(Pok%C3%A9mon)", entry.BulbapediaUrl);
            Assert.DoesNotContain(' ', entry.BulbapediaUrl);
            Assert.DoesNotContain("%E2%80%99", entry.BulbapediaUrl);
            Assert.True(Uri.TryCreate(entry.BulbapediaUrl, UriKind.Absolute, out _));
        }

        var vm = new LivingDexViewModel();
        string? openedUrl = null;
        vm.OpenUrlAction = url => openedUrl = url;
        vm.Load(report, "Test Profile");

        // No-op when nothing is selected.
        vm.OpenBulbapediaCommand.Execute(null);
        Assert.Null(openedUrl);

        // Opens Bulbasaur's Bulbapedia page when selected.
        vm.SelectEntryCommand.Execute(report.Entries[0]);
        vm.OpenBulbapediaCommand.Execute(null);
        Assert.Equal("https://bulbapedia.bulbagarden.net/wiki/Bulbasaur_(Pok%C3%A9mon)", openedUrl);

        // Opens Farfetch'd's Bulbapedia page with ASCII apostrophe encoding.
        vm.SelectEntryCommand.Execute(report.Entries[82]);
        vm.OpenBulbapediaCommand.Execute(null);
        Assert.Equal("https://bulbapedia.bulbagarden.net/wiki/Farfetch%27d_(Pok%C3%A9mon)", openedUrl);
    }

    [Fact]
    public void ProfileService_ImportBackup_BlocksPathTraversal_OversizedEntries_AndReleasesCorruptFile()
    {
        var profileRoot = Path.Combine(_tempRoot, "backup-security");
        var profiles = new ProfileService(profileRoot);
        profiles.Load();

        // 1. Corrupt non-zip file throws InvalidDataException and releases file handle immediately.
        string corruptPath = Path.Combine(_tempRoot, "corrupt.pkl");
        File.WriteAllText(corruptPath, "not a zip archive");
        Assert.Throws<InvalidDataException>(() => profiles.ImportProfileBackup(corruptPath));
        File.Delete(corruptPath);
        Assert.False(File.Exists(corruptPath));

        // 2. Crafted archive with ".." storedFileName is ignored and writes nothing outside the profile directory.
        string traversalPath = Path.Combine(_tempRoot, "traversal.pkl");
        using (var zip = System.IO.Compression.ZipFile.Open(traversalPath, System.IO.Compression.ZipArchiveMode.Create))
        {
            var manifestEntry = zip.CreateEntry("profile.json");
            using (var sw = new StreamWriter(manifestEntry.Open()))
                sw.Write("""{"schemaVersion":1,"profile":{"id":"evil","name":"Sneaky","saves":[{"gameId":"x","storedFileName":".."}]}}""");

            var saveEntry = zip.CreateEntry("saves/..");
            using var zs = saveEntry.Open();
            zs.Write([1, 2, 3, 4]);
        }

        var restored = profiles.ImportProfileBackup(traversalPath);
        Assert.Empty(restored.Saves);

        // 3. Oversized decompressed save entry (> 4 MB) is rejected cleanly.
        string bombPath = Path.Combine(_tempRoot, "oversized.pkl");
        using (var zip = System.IO.Compression.ZipFile.Open(bombPath, System.IO.Compression.ZipArchiveMode.Create))
        {
            var manifestEntry = zip.CreateEntry("profile.json");
            using (var sw = new StreamWriter(manifestEntry.Open()))
                sw.Write("""{"schemaVersion":1,"profile":{"id":"big","name":"Huge","saves":[{"gameId":"x","storedFileName":"x.sav"}]}}""");

            var saveEntry = zip.CreateEntry("saves/x.sav");
            using var zs = saveEntry.Open();
            byte[] chunk = new byte[64 * 1024];
            for (int i = 0; i < 66; i++) // > 4 MB
                zs.Write(chunk, 0, chunk.Length);
        }

        Assert.Throws<InvalidDataException>(() => profiles.ImportProfileBackup(bombPath));
    }

    [Fact]
    public void PokemonSaveService_LoadSave_RejectsOversizedFiles()
    {
        string hugePath = Path.Combine(_tempRoot, "huge.sav");
        using (var fs = File.Create(hugePath))
            fs.SetLength(PokemonSaveService.MaxSaveFileBytes + 1024);

        var service = new PokemonSaveService();
        var ex = Assert.Throws<InvalidDataException>(() => service.LoadSave(hugePath));
        Assert.Contains("too large", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ViewModels_ReportTrainerCardColorLabel_Gen6Label_AndKalosOfficialDexStat()
    {
        Assert.Equal("Normal Card", MainViewModel.FormatTrainerCardColorLabel(0, 3));
        Assert.Equal("Bronze Card", MainViewModel.FormatTrainerCardColorLabel(1, 3));
        Assert.Equal("Silver Card", MainViewModel.FormatTrainerCardColorLabel(2, 3));
        Assert.Equal("Gold Card", MainViewModel.FormatTrainerCardColorLabel(3, 3));
        Assert.Equal("Black Card", MainViewModel.FormatTrainerCardColorLabel(5, 5));

        var gen6Card = new ProfileGameCardItem
        {
            GameId = "omegaruby",
            GameVersionName = "Omega Ruby",
            Generation = 6,
            TrainerName = "Brendan",
        };
        Assert.Equal("Gen VI", gen6Card.GenerationLabel);

        var saveService = new PokemonSaveService();
        var x = new SAV6XY { OT = "Calem", Version = GameVersion.X, Badges = 0xFF };
        x.EventWork.SetEventFlag(2640, true);
        x.Zukan.SetCaughtFlag(650, GameVersion.X);
        var analysis = saveService.AnalyzeSave(x, "main");

        var vm = new MainViewModel(saveService, new ProfileService(Path.Combine(_tempRoot, "gen6-vm")), new LivingDexService());
        vm.ApplyAnalysis(analysis);

        Assert.Equal("Bronze Card", vm.TrainerCardColorLabel);
        Assert.Equal("Kalos Dex", vm.Overview.PokedexQuickLabel);
        Assert.Equal("1 / 454", vm.Overview.PokedexQuickDisplay);
    }

    [Fact]
    public void ProfileService_And_MainViewModel_TrackSaveHistoryDiffsDuplicatesAndBackup()
    {
        var profiles = new ProfileService(Path.Combine(_tempRoot, "history-store"));
        var vm = new MainViewModel(_saveService, profiles, _livingDexService);

        var savV1 = CreateHeartGoldSave("Ethan", badges: 0x01, caughtSpecies: [152]);
        savV1.Money = 1000; savV1.PlayedHours = 10; savV1.PlayedMinutes = 15;
        string pathV1 = WriteSave("hg_hist_v1.sav", savV1);
        vm.LoadSaveFile(pathV1);

        Assert.True(vm.Profile.HasSaveHistory);
        Assert.Single(vm.Profile.SaveHistory);
        Assert.Contains("Initial import", vm.Profile.SaveHistory[0].Changes[0]);

        // Re-importing identical bytes must not append a duplicate entry.
        var analysisV1 = _saveService.LoadSave(pathV1);
        Assert.Single(profiles.ImportSave(profiles.ActiveProfile.Id, pathV1, analysisV1, analysisV1).History);

        var savV2 = CreateHeartGoldSave("Ethan", badges: 0x07, caughtSpecies: [152, 155, 158]);
        savV2.Money = 5500; savV2.PlayedHours = 12; savV2.PlayedMinutes = 00;
        vm.LoadSaveFile(WriteSave("hg_hist_v2.sav", savV2));
        vm.OverwriteActiveSaveInProfileCommand.Execute(null);

        Assert.Equal(2, vm.Profile.SaveHistory.Count);
        var latest = vm.Profile.SaveHistory[0];
        Assert.Contains(latest.Changes, c => c.Contains("Playtime +1h 45m"));
        Assert.Contains(latest.Changes, c => c.Contains("Badges +2"));
        Assert.Contains(latest.Changes, c => c.Contains("Pokédex +2 caught") && c.Contains("Cyndaquil") && c.Contains("Totodile"));
        Assert.Contains(latest.Changes, c => c.Contains("Money +₽4,500"));
        Assert.Contains(latest.Changes, c => c.Contains("Official 100%"));
        Assert.Contains("Initial import", vm.Profile.SaveHistory[1].Changes[0]);

        // Backup round-trip preserves history.
        string backupPath = Path.Combine(_tempRoot, "history-backup.pkl");
        profiles.ExportProfileBackup(profiles.ActiveProfile.Id, backupPath);
        var target = new ProfileService(Path.Combine(_tempRoot, "history-restore"));
        target.Load();
        Assert.Equal(latest.Changes, target.ImportProfileBackup(backupPath).Saves[0].History[1].Changes);
    }

    [Fact]
    public void MainViewModel_ScanForUpdates_And_TrainerMismatchGuard()
    {
        using var vm = new MainViewModel(_saveService, new ProfileService(Path.Combine(_tempRoot, "scan-store")), _livingDexService);
        string savPath = WriteSave("hg_watched.sav", CreateHeartGoldSave("Ethan", badges: 0x01, caughtSpecies: [152]));
        vm.LoadSaveFile(savPath);
        vm.ScanForUpdates();
        Assert.False(vm.Profile.GameCards[0].HasDiskUpdateAvailable);

        File.WriteAllBytes(savPath, CreateHeartGoldSave("Ethan", badges: 0x03, caughtSpecies: [152, 155]).Write().ToArray());
        vm.ScanForUpdates();
        Assert.True(vm.Profile.GameCards[0].HasDiskUpdateAvailable);
        Assert.Equal(1, vm.LivingDex.CaughtCount);

        vm.RefreshGameFromDisk("heartgold");
        Assert.False(vm.HasPendingOverwrite);
        Assert.Equal(2, vm.LivingDex.CaughtCount);

        var other = CreateHeartGoldSave("Lyra", badges: 0x01, caughtSpecies: [158]);
        other.TID16 = 54321;
        File.WriteAllBytes(savPath, other.Write().ToArray());
        vm.RefreshGameFromDisk("heartgold");
        Assert.True(vm.HasPendingOverwrite);
        Assert.Contains("Ethan #12345", vm.PendingOverwriteMessage);
        Assert.Contains("Lyra #54321", vm.PendingOverwriteMessage);

        vm.OverwriteActiveSaveInProfileCommand.Execute(null);
        Assert.Equal("Lyra", vm.Profile.GameCards[0].TrainerName);
        Assert.Equal(1, vm.LivingDex.CaughtCount);
    }

    [Fact]
    public void MainViewModel_PersistedContentUri_DetectsUpdatesAndRefreshes()
    {
        const string uri = "content://com.android.externalstorage.documents/document/primary%3Asaves%2Fhg.sav";
        var picker = new FakeContentUriPicker(uri, "hg.sav", CreateHeartGoldSave("Ethan", badges: 0x01, caughtSpecies: [152]).Write().ToArray());
        var profileStore = Path.Combine(_tempRoot, "uri-store");

        using var vm = new MainViewModel(_saveService, new ProfileService(profileStore), _livingDexService, picker);
        vm.LoadSaveBytes(picker.Bytes, "hg.sav", originalFilePath: uri);

        Assert.Equal(uri, vm.Profile.GameCards[0].OriginalFilePath);
        Assert.True(vm.Profile.GameCards[0].CanRefreshFromDisk);
        Assert.True(vm.CanRefreshActiveSave);
        Assert.False(vm.Profile.GameCards[0].HasDiskUpdateAvailable);

        picker.Bytes = CreateHeartGoldSave("Ethan", badges: 0x03, caughtSpecies: [152, 155]).Write().ToArray();
        vm.ScanForUpdates();
        Assert.True(vm.Profile.GameCards[0].HasDiskUpdateAvailable);

        vm.RefreshGameFromDisk("heartgold");
        Assert.False(vm.HasPendingOverwrite);
        Assert.Equal(2, vm.LivingDex.CaughtCount);
        Assert.Equal(uri, vm.Profile.GameCards[0].OriginalFilePath);

        // Verify persistence across app restarts (fresh MainViewModel reading profiles.json).
        using var reloaded = new MainViewModel(_saveService, new ProfileService(profileStore), _livingDexService, picker);
        Assert.Equal(uri, reloaded.Profile.GameCards[0].OriginalFilePath);
        Assert.True(reloaded.Profile.GameCards[0].CanRefreshFromDisk);
        Assert.False(reloaded.Profile.GameCards[0].HasDiskUpdateAvailable);
    }

    private sealed class FakeContentUriPicker(string uri, string fileName, byte[] bytes) : ISaveFilePicker
    {
        public byte[] Bytes { get; set; } = bytes;

        public Task<PickedSaveFile?> PickSaveFileAsync(string title = "") =>
            Task.FromResult<PickedSaveFile?>(new PickedSaveFile(fileName, Bytes, uri));

        public bool CanReadSourcePath(string? sourcePath) =>
            string.Equals(sourcePath, uri, StringComparison.Ordinal);

        public PickedSaveFile? TryReadSourcePath(string sourcePath) =>
            CanReadSourcePath(sourcePath) ? new PickedSaveFile(fileName, Bytes, uri) : null;
    }

    [Fact]
    public void LivingDex_HomeOrigin_TracksNativeGenerationAndFiltersViewModel()
    {
        var hg = CreateHeartGoldSave("Gold", badges: 0x01, caughtSpecies: [1, 152]);
        hg.SetPartySlotAtIndex(new PK4 { Species = 1, Version = GameVersion.FR, CurrentLevel = 5 }, 0);   // Kanto in FRLG -> Home
        hg.SetPartySlotAtIndex(new PK4 { Species = 152, Version = GameVersion.HG, CurrentLevel = 5 }, 1); // Johto in HGSS -> Home
        hg.SetPartySlotAtIndex(new PK4 { Species = 252, Version = GameVersion.HG, CurrentLevel = 5 }, 2); // Hoenn in HGSS -> NOT Home

        var report = _livingDexService.BuildReport([_saveService.AnalyzeSave(hg, "heartgold", "hg.sav").Snapshot]);
        Assert.True(report.Entries[0].HasHomeOrigin);
        Assert.True(report.Entries[151].HasHomeOrigin);
        Assert.False(report.Entries[251].HasHomeOrigin);
        Assert.Contains("· Home", report.Entries[151].Sources[0].Specimens[0].Summary);

        var vm = new LivingDexViewModel(isOriginDex: true);
        vm.Load(report, "Test");
        Assert.True(vm.FlatItems[0].ShowCaughtIcon);
        Assert.False(vm.FlatItems[0].ShowNonOriginWarning);
        Assert.False(vm.FlatItems[251].ShowCaughtIcon);
        Assert.True(vm.FlatItems[251].ShowNonOriginWarning);
        vm.SetFilterCommand.Execute("HomeOrigin");
        Assert.Equal(2, vm.FlatItems.Count);
        vm.SetFilterCommand.Execute("NonOrigin");
        Assert.Single(vm.FlatItems);
        Assert.Equal(252, vm.FlatItems[0].Entry.SpeciesId);
    }

    [Fact]
    public void CatchGuide_ReportsProfileGames_VersionExclusives_TradeEvolutions_AndOriginFiltering()
    {
        var machamp = _livingDexService.GetCatchGuide(68, ["heartgold"], originOnly: false);
        Assert.True(machamp.IsTradeEvolution);

        var ekans = _livingDexService.GetCatchGuide(23, ["red", "blue"], originOnly: false);
        Assert.True(ekans.IsVersionExclusive);
        Assert.Contains(ekans.ProfileGames, g => g.StartsWith("Red:") && g.Contains("Route 4"));
        Assert.DoesNotContain(ekans.ProfileGames, g => g.StartsWith("Blue"));

        var treeckoOrigin = _livingDexService.GetCatchGuide(252, ["heartgold", "omegaruby"], originOnly: true);
        Assert.Contains(treeckoOrigin.ProfileGames, g => g.StartsWith("Omega Ruby"));
        Assert.DoesNotContain(treeckoOrigin.ProfileGames, g => g.StartsWith("HeartGold"));

        // Non-origin caught entry triggers guide in Origin Dex, not in Living Dex.
        var hg = CreateHeartGoldSave("Gold", badges: 0x01, caughtSpecies: [252]);
        hg.SetPartySlotAtIndex(new PK4 { Species = 252, Version = GameVersion.HG, CurrentLevel = 5 }, 0);
        var report = _livingDexService.BuildReport([_saveService.AnalyzeSave(hg, "heartgold", "hg.sav").Snapshot]);

        var livingVm = new LivingDexViewModel { CatchGuideResolver = (id, o) => _livingDexService.GetCatchGuide(id, ["heartgold", "omegaruby"], o) };
        livingVm.Load(report, "Test");
        livingVm.SelectEntryCommand.Execute(report.Entries[251]);
        Assert.False(livingVm.ShowCatchGuide);

        var originVm = new LivingDexViewModel(isOriginDex: true) { CatchGuideResolver = livingVm.CatchGuideResolver };
        originVm.Load(report, "Test");
        originVm.SelectEntryCommand.Execute(report.Entries[251]);
        Assert.True(originVm.ShowCatchGuide);
        Assert.Contains(originVm.SelectedCatchGuide!.ProfileGames, g => g.StartsWith("Omega Ruby"));
    }

    [Fact]
    public void ShinyShowcase_AggregatesShiniesWithMetadataAcrossSaves()
    {
        var hg = CreateHeartGoldSave("Ethan", badges: 0x01, caughtSpecies: [152]);
        var shiny = new PK4
        {
            Species = 152,
            Version = GameVersion.HG,
            Ball = 4, // Poké Ball
            MetLocation = 3001,
            CurrentLevel = 40,
            RibbonChampionSinnoh = true,
            TID16 = 12345,
            SID16 = 54321,
        };
        shiny.SetShiny();
        hg.SetPartySlotAtIndex(shiny, 0);

        var em = new SAV3E { OT = "May", TID16 = 22222 };
        em.SetBoxSlotAtIndex(new PK3 { Species = 25, CurrentLevel = 12, Nickname = "PIKACHU", PID = 0x12345678 }, 0, 0);

        var vm = new ShinyShowcaseViewModel();
        vm.Load([_saveService.AnalyzeSave(hg, "heartgold", "hg.sav").Snapshot, _saveService.AnalyzeSave(em, "emerald", "em.sav").Snapshot]);

        Assert.True(vm.HasShinies);
        Assert.Single(vm.Shinies);
        var entry = vm.Shinies[0];
        Assert.Equal(152, entry.SpeciesId);
        Assert.Equal(40, entry.Level);
        Assert.Equal("HeartGold", entry.OriginGame);
        Assert.Equal("Poké Ball", entry.BallName);
        Assert.False(string.IsNullOrWhiteSpace(entry.Nature));
        Assert.Single(entry.Ribbons);
    }

    [Fact]
    public void BoxViewer_SearchesByMoveItemPokerusAndShowsExactPerGameBoxSlots()
    {
        var hg = CreateHeartGoldSave("Ethan", badges: 0x01, caughtSpecies: [25]);
        hg.SetPartySlotAtIndex(new PK4 { Species = 25, CurrentLevel = 20, Nickname = "PIKACHU", PID = 0x12345678 }, 0);

        var xy = new SAV6XY { OT = "Calem", Version = GameVersion.X };
        var smeargle = new PK6 { Species = 235, CurrentLevel = 50, HeldItem = 280, PokerusState = 0x11, Move1 = 206 }; // Destiny Knot + Pokérus + False Swipe
        xy.SetBoxSlotAtIndex(smeargle, 1, 7); // Box 2, slot 7

        var vm = new BoxViewerViewModel();
        vm.Load([_saveService.AnalyzeSave(hg, "heartgold", "hg.sav").Snapshot, _saveService.AnalyzeSave(xy, "x", "main").Snapshot]);
        Assert.True(vm.IsShowingBox);
        Assert.False(vm.IsSearching);

        vm.SelectedSave = "X";
        Assert.Equal(30, vm.BoxSlots.Count);
        Assert.Equal(6, vm.BoxColumns);
        Assert.False(vm.BoxSlots[7].IsOccupied);

        vm.NextBoxCommand.Execute(null); // Box 2
        Assert.Equal(1, vm.SelectedBoxIndex);
        Assert.True(vm.BoxSlots[7].IsOccupied);
        Assert.Equal(235, vm.BoxSlots[7].Pokemon!.SpeciesId);

        vm.PrevBoxCommand.Execute(null);
        Assert.Equal(0, vm.SelectedBoxIndex);

        vm.SearchQuery = "False Swipe";
        Assert.True(vm.IsSearching);
        Assert.Single(vm.Results);
        Assert.Equal(235, vm.Results[0].SpeciesId);

        vm.SearchQuery = "Destiny Knot";
        Assert.Single(vm.Results);

        vm.SearchQuery = "pokerus";
        Assert.Single(vm.Results);
        Assert.True(vm.Results[0].HasPokerus);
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

    [Fact]
    public void RegressionFixes_Gen3HeldItem_NullInputs_DoubleHash_BoxSelection_AndInvalidPath()
    {
        // 1. Gen 3 Leftovers (index 200) must resolve to "Leftovers", not "Chilan Berry".
        var em = new SAV3E { OT = "Brendan", TID16 = 11111 };
        em.SetBoxSlotAtIndex(new PK3 { Species = 25, CurrentLevel = 25, HeldItem = 200 }, 0, 0);
        var emSnap = _saveService.AnalyzeSave(em, "emerald", "em.sav").Snapshot;
        Assert.Equal("Leftovers", emSnap.OwnedPokemon[0].HeldItem);
        Assert.Equal(380, emSnap.Pokedex.Entries.Count(e => e.IsRequiredForOfficialNational));

        // 2. MilestonesViewModel null SearchQuery + Clear()
        var milestones = new MilestonesViewModel();
        milestones.SearchQuery = null!;
        Assert.Empty(milestones.Categories);
        milestones.Clear();
        Assert.Equal("Official 100%", milestones.ActiveTierName);
        Assert.Equal("0 / 0 completed", milestones.TotalSummaryText);

        // 3. ProfileViewModel null ProfileNameDraft
        var profileVm = new ProfileViewModel();
        profileVm.ProfileNameDraft = null!;
        profileVm.ConfirmProfileNameCommand.Execute(null);

        // 4. PokedexViewModel "##" must not match every species, and Gen3 official total is 380
        var dexVm = new PokedexViewModel();
        dexVm.Load(emSnap.Pokedex);
        dexVm.SetFilterCommand.Execute("National484");
        Assert.Equal("380 / 380", dexVm.CounterDisplay);
        dexVm.SetFilterCommand.Execute("All");
        dexVm.SearchQuery = "##";
        Assert.Empty(dexVm.FlatItems);

        // 5. BoxViewer preserves SelectedSave across Load and normalizes PrevBox from -1
        var hg = CreateHeartGoldSave("Ethan", badges: 0x01, caughtSpecies: [25]);
        var hgSnap = _saveService.AnalyzeSave(hg, "heartgold", "hg.sav").Snapshot;
        var boxVm = new BoxViewerViewModel();
        boxVm.Load([emSnap, hgSnap]);
        boxVm.SelectedSave = "HeartGold";
        boxVm.Load([emSnap, hgSnap]);
        Assert.Equal("HeartGold", boxVm.SelectedSave);
        boxVm.SelectedBoxIndex = -1;
        boxVm.PrevBoxCommand.Execute(null);
        Assert.Equal(boxVm.BoxOptions.Count - 1, boxVm.SelectedBoxIndex);

        // 6. Malformed OriginalFilePath in profile store does not crash MainViewModel startup
        var storeDir = Path.Combine(_tempRoot, "bad-path-store");
        var ps = new ProfileService(storeDir);
        ps.Load();
        string hgPath = WriteSave("hg_bad_path.sav", hg);
        var entry = ps.ImportSave(ps.ActiveProfile.Id, hgPath, _saveService.AnalyzeSave(hg, "heartgold", hgPath));
        entry.OriginalFilePath = "bad\0path.sav";
        ps.Persist();
        using var vm = new MainViewModel(_saveService, new ProfileService(storeDir), _livingDexService);
        Assert.Single(vm.Profile.GameCards);
    }

    [Fact]
    public void RegressionFixes_Gen2HeldItem_Platinum210_BackupSafety_ReplaceScope_NavigationAndTimezones()
    {
        // 1. Gen 2 Leftovers (index 146) must resolve to "Leftovers", not "Bridge Mail T".
        var gsc = new SAV2(LanguageID.English, GameVersion.C) { OT = "Kris", TID16 = 22222 };
        gsc.SetBoxSlotAtIndex(new PK2 { Species = 25, CurrentLevel = 20, HeldItem = 146 }, 0, 0);
        var gscSnap = _saveService.AnalyzeSave(gsc, "crystal", "crystal.sav").Snapshot;
        Assert.Equal("Leftovers", gscSnap.OwnedPokemon[0].HeldItem);

        // 2. Platinum RegionalCaught includes Manaphy (#490) -> 210 / 210.
        var pt = new SAV4Pt { OT = "Lucas", Version = GameVersion.Pt };
        var ptManifest = _saveService.LoadManifest("platinum");
        foreach (int id in ptManifest.RegionalSpeciesIds)
        {
            pt.Dex.SetSeen((ushort)id, true);
            pt.Dex.SetCaught((ushort)id, true);
        }
        var ptSnap = _saveService.AnalyzeSave(pt, "platinum", "pt.sav").Snapshot;
        Assert.Equal(210, ptSnap.Pokedex.RegionalCaught);
        Assert.Equal(210, ptSnap.Pokedex.RegionalTotal);

        // 3. Corrupt profiles.json creates .corrupt backup and recovers cleanly.
        string corruptStore = Path.Combine(_tempRoot, "corrupt-store");
        Directory.CreateDirectory(corruptStore);
        File.WriteAllText(Path.Combine(corruptStore, "profiles.json"), "{ not valid json");
        var recoveredPs = new ProfileService(corruptStore);
        recoveredPs.Load();
        Assert.True(File.Exists(Path.Combine(corruptStore, "profiles.json.corrupt")));
        Assert.Single(recoveredPs.Profiles);

        // 4. Scoped Replace: LoadSaveFileInternal with overwriteOnlyGameId="heartgold" must NOT silently overwrite Emerald.
        string scopeStore = Path.Combine(_tempRoot, "scope-store");
        using var scopeVm = new MainViewModel(_saveService, new ProfileService(scopeStore), _livingDexService);
        string hg1 = WriteSave("hg1.sav", CreateHeartGoldSave("Ethan", 0x01, [152]));
        string hg2 = WriteSave("hg2.sav", CreateHeartGoldSave("Ethan", 0x03, [152, 155]));
        var em1Sav = CreateHeartGoldSave("Lyra", 0x01, [158]);
        em1Sav.Version = GameVersion.SS;
        string ss1 = WriteSave("ss1.sav", em1Sav);

        int saveLoadedCount = 0;
        scopeVm.SaveLoaded += (_, _) => saveLoadedCount++;
        scopeVm.LoadSaveFile(hg1);
        scopeVm.LoadSaveFile(ss1);
        Assert.Equal(2, saveLoadedCount);

        // RefreshGameFromDisk must NOT hijack navigation (SaveLoaded stays 2).
        File.WriteAllBytes(hg1, File.ReadAllBytes(hg2));
        scopeVm.RefreshGameFromDisk("heartgold");
        Assert.Equal(2, saveLoadedCount);

        // Replacing "soulsilver" with a mismatched HeartGold save must prompt instead of silently overwriting.
        var hgMismatch = CreateHeartGoldSave("Silver", 0x01, [1]);
        hgMismatch.TID16 = 55555;
        string hgMismatchPath = WriteSave("hg_mismatch.sav", hgMismatch);
        scopeVm.LoadSaveFileInternal(hgMismatchPath, overwriteIfExists: true, preferredGameId: "soulsilver");
        Assert.True(scopeVm.HasPendingOverwrite);

        // Removing the non-active save clears any pending overwrite for that game.
        scopeVm.RemoveProfileSave("heartgold");
        Assert.False(scopeVm.HasPendingOverwrite);

        // 5. Milestones filter resyncs DualScreen.SelectedMilestoneCategory.
        scopeVm.OpenProfileSave("soulsilver");
        scopeVm.Milestones.SearchQuery = "Badge";
        Assert.NotNull(scopeVm.DualScreen.SelectedMilestoneCategory);
        Assert.Contains(scopeVm.DualScreen.SelectedMilestoneCategory!, scopeVm.Milestones.Categories);

        // 6. Cross-timezone UpdatedAtDisplay uses local time ("today" when converted to local).
        var nowUtc = DateTimeOffset.UtcNow;
        var card = new ProfileGameCardItem
        {
            GameId = "heartgold",
            GameVersionName = "HeartGold",
            TrainerName = "Ethan",
            UpdatedAt = nowUtc.ToOffset(TimeSpan.FromHours(14)),
        };
        Assert.StartsWith("Updated today", card.UpdatedAtDisplay);

        // 7. Dispose blocks subsequent ScanForUpdates.
        scopeVm.Dispose();
        scopeVm.ScanForUpdates(silentIfNone: false);
    }

    [Fact]
    public void AuditFixes_OriginGen7To9_And_NullJsonSafety()
    {
        // 1. IsHomeOrigin supports Gen VII-IX native origin marks.
        Assert.True(PokemonSaveService.IsHomeOrigin(722, GameVersion.SN));
        Assert.True(PokemonSaveService.IsHomeOrigin(807, GameVersion.UM));
        Assert.True(PokemonSaveService.IsHomeOrigin(810, GameVersion.SW));
        Assert.True(PokemonSaveService.IsHomeOrigin(905, GameVersion.PLA));
        Assert.True(PokemonSaveService.IsHomeOrigin(906, GameVersion.SL));
        Assert.True(PokemonSaveService.IsHomeOrigin(1025, GameVersion.VL));
        Assert.False(PokemonSaveService.IsHomeOrigin(722, GameVersion.SL));

        // 2. ProfileService.Load tolerates null history entries without throwing.
        string tempDir = Path.Combine(Path.GetTempPath(), $"pokelog-audit-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string profileId = "abc123def456";
            Directory.CreateDirectory(Path.Combine(tempDir, profileId));
            File.WriteAllBytes(Path.Combine(tempDir, profileId, "heartgold.sav"), [1, 2, 3]);
            File.WriteAllText(Path.Combine(tempDir, "profiles.json"), $$"""
                {
                  "ActiveProfileId": "{{profileId}}",
                  "Profiles": [
                    {
                      "Id": "{{profileId}}",
                      "Name": "Test",
                      "Saves": [
                        {
                          "GameId": "heartgold",
                          "StoredFileName": "heartgold.sav",
                          "Sha256": "00",
                          "History": [ null ]
                        }
                      ]
                    }
                  ]
                }
                """);

            var svc = new ProfileService(tempDir);
            svc.Load();
            Assert.Single(svc.ActiveProfile.Saves);
            Assert.Empty(svc.ActiveProfile.Saves[0].History);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Options_DynamicAndFixedAccentTheme_PersistsAndFollowsLoadedSave()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"pokelog-theme-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var profileSvc = new ProfileService(tempDir);
            var vm = new MainViewModel(new PokemonSaveService(), profileSvc, new LivingDexService());

            // Default is Dynamic -> HeartGold gold when no save is loaded.
            Assert.True(vm.Options.IsDynamicTheme);
            Assert.Equal(ThemeCatalog.DefaultHex, vm.ActiveAccentHex);

            // Loading a Brilliant Diamond save in Dynamic mode switches accent to #60A5FA.
            var bd = new SAV8BS { OT = "Lucas", Version = GameVersion.BD };
            vm.LoadSaveBytes(bd.Write().ToArray(), "SaveData.bin");
            Assert.Equal("#60A5FA", vm.ActiveAccentHex);

            // Selecting a fixed theme overrides the loaded save's color and persists.
            vm.Options.SelectedTheme = ThemeCatalog.FindOption("scarlet");
            Assert.False(vm.Options.IsDynamicTheme);
            Assert.Equal("#EF4444", vm.ActiveAccentHex);
            Assert.Equal("scarlet", profileSvc.AccentTheme);

            // Reloading ProfileService + MainViewModel restores the persisted fixed theme.
            var profileSvc2 = new ProfileService(tempDir);
            var vm2 = new MainViewModel(new PokemonSaveService(), profileSvc2, new LivingDexService());
            Assert.Equal("scarlet", vm2.Options.SelectedTheme.Id);
            Assert.Equal("#EF4444", vm2.ActiveAccentHex);

            vm.Dispose();
            vm2.Dispose();
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
