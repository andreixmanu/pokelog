using System.IO;
using System.Numerics;
using System.Text.Json;
using PKHeX.Core;
using PokeLog.Engine;
using PokeLog.Models;

namespace PokeLog.Services;

/// <summary>
/// Loads Pokémon HeartGold/SoulSilver save files (.sav / .dsv) via PKHeX.Core and translates them
/// into PokéLog's clean SaveSnapshot and CompletionReport models.
/// </summary>
public sealed class HeartGoldSaveService
{
    private const int NationalDexMax = 493;

    private static readonly (string Name, string Leader, string Region, string ShortCode, int BitIndex)[] BadgeDefinitions =
    [
        ("Zephyr", "Falkner", "Johto", "ZEP", 0),
        ("Hive", "Bugsy", "Johto", "HIV", 1),
        ("Plain", "Whitney", "Johto", "PLN", 2),
        ("Fog", "Morty", "Johto", "FOG", 3),
        ("Storm", "Chuck", "Johto", "STM", 4),
        ("Mineral", "Jasmine", "Johto", "MIN", 5),
        ("Glacier", "Pryce", "Johto", "GLC", 6),
        ("Rising", "Clair", "Johto", "RIS", 7),
        ("Boulder", "Brock", "Kanto", "BLD", 0),
        ("Cascade", "Misty", "Kanto", "CSC", 1),
        ("Thunder", "Lt. Surge", "Kanto", "THD", 2),
        ("Rainbow", "Erika", "Kanto", "RNB", 3),
        ("Soul", "Janine", "Kanto", "SOL", 4),
        ("Marsh", "Sabrina", "Kanto", "MRH", 5),
        ("Volcano", "Blaine", "Kanto", "VLC", 6),
        ("Earth", "Blue", "Kanto", "ERT", 7),
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly CompletionEvaluator _evaluator = new();
    private GameManifest? _cachedManifest;

    public GameManifest LoadManifest()
    {
        if (_cachedManifest is not null)
            return _cachedManifest;

        string json = ReadManifestJson();
        _cachedManifest = JsonSerializer.Deserialize<GameManifest>(json, JsonOptions)
            ?? throw new InvalidDataException("Data/heartgold.json could not be deserialized.");

        return _cachedManifest;
    }

    /// <summary>
    /// Loads a .sav or .dsv file via PKHeX.Core SaveUtil and returns a PKHeX-free SaveAnalysisResult.
    /// Reads using FileShare.ReadWrite so saves held open by an emulator can be inspected safely.
    /// </summary>
    public SaveAnalysisResult LoadSave(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            throw new FileNotFoundException("The selected save file does not exist.", filePath);

        byte[] data = ReadAllBytesShared(filePath);

        if (!SaveUtil.TryGetSaveFile(data, out SaveFile? sav, filePath) || sav is null)
            throw new InvalidDataException("Unrecognized save format. Please select a valid Pokémon HeartGold (.sav or .dsv) save file.");

        if (sav is not SAV4HGSS hgss)
        {
            string detected = sav.Version != GameVersion.Invalid ? sav.Version.ToString() : sav.GetType().Name;
            throw new NotSupportedException($"Detected a {detected} save file. PokéLog is designed for Pokémon HeartGold / SoulSilver (Gen 4 HGSS) saves.");
        }

        return AnalyzeSave(hgss, filePath);
    }

    internal SaveAnalysisResult AnalyzeSave(SAV4HGSS sav, string filePath)
    {
        var manifest = LoadManifest();
        var snapshot = BuildSnapshot(sav, manifest, filePath);
        var report = _evaluator.Evaluate(sav, manifest);

        return new SaveAnalysisResult
        {
            Snapshot = snapshot,
            Report = report,
        };
    }

    private static SaveSnapshot BuildSnapshot(SAV4HGSS sav, GameManifest manifest, string filePath)
    {
        var strings = GameInfo.GetStrings("en");
        var speciesNames = strings.specieslist;
        var typeNames = strings.types;
        var itemNames = strings.GetItemStrings(EntityContext.Gen4, GameVersion.HG);

        var trainer = BuildTrainerProfile(sav, filePath);
        var pokedex = BuildPokedexProgress(sav, manifest, speciesNames, typeNames);
        var party = BuildParty(sav, speciesNames, itemNames);

        int pcCount = 0;
        foreach (var pk in sav.BoxData)
        {
            if (pk.Species > 0)
                pcCount++;
        }

        var (singlesMax, _, doublesMax, _) = CompletionEvaluator.ReadBattleTowerStreaks(sav);

        return new SaveSnapshot
        {
            Trainer = trainer,
            Pokedex = pokedex,
            Party = party,
            PcPokemonCount = pcCount,
            BattleTowerSinglesMaxStreak = singlesMax,
            BattleTowerDoublesMaxStreak = doublesMax,
            PokeathlonGlobalScore = sav.Pokeathlon.CalculateGlobalScore(),
            PokeathlonPoints = sav.Pokeathlon.Points,
        };
    }

    private static TrainerProfile BuildTrainerProfile(SAV4HGSS sav, string filePath)
    {
        byte johtoMask = sav.Badges;
        byte kantoMask = (byte)sav.Badges16;

        var badges = BadgeDefinitions.Select(def => new BadgeStatus
        {
            Name = def.Name,
            Leader = def.Leader,
            Region = def.Region,
            ShortCode = def.ShortCode,
            BitIndex = def.BitIndex,
            IsEarned = def.Region == "Johto"
                ? ((johtoMask >> def.BitIndex) & 1) != 0
                : ((kantoMask >> def.BitIndex) & 1) != 0,
        }).ToList();

        string versionName = sav.Version switch
        {
            GameVersion.HG => "HeartGold",
            GameVersion.SS => "SoulSilver",
            _ => "HeartGold / SoulSilver",
        };

        return new TrainerProfile
        {
            Name = string.IsNullOrWhiteSpace(sav.OT) ? "Trainer" : sav.OT,
            TrainerId = sav.TID16,
            SecretId = sav.SID16,
            GameVersionName = versionName,
            IsHeartGold = sav.Version != GameVersion.SS,
            IsMale = sav.Gender == 0,
            RivalName = sav.RivalName ?? string.Empty,
            PlayedHours = sav.PlayedHours,
            PlayedMinutes = sav.PlayedMinutes,
            PlayedSeconds = sav.PlayedSeconds,
            Money = sav.Money,
            BattlePoints = sav.BP,
            Coins = sav.Coin,
            HasNationalDex = sav.NationalDex,
            IsGameClear = sav.GameClear,
            FilePath = filePath,
            FileName = Path.GetFileName(filePath),
            Badges = badges,
        };
    }

    private static PokedexProgress BuildPokedexProgress(
        SAV4HGSS sav,
        GameManifest manifest,
        string[] speciesNames,
        string[] typeNames)
    {
        var mythicals = manifest.MythicalSpeciesIds.ToHashSet();
        var johtoExtras = manifest.JohtoDexExtraSpeciesIds.ToHashSet();
        var personal = sav.Personal;

        var entries = new List<DexEntry>(NationalDexMax);
        int nationalCaught = 0;
        int nationalSeen = 0;
        int official484Caught = 0;
        int johto256Caught = 0;
        int johto254Caught = 0;

        for (ushort species = 1; species <= NationalDexMax; species++)
        {
            bool caught = sav.GetCaught(species);
            bool seen = sav.GetSeen(species) || caught;
            bool isMythical = mythicals.Contains(species);
            bool isJohto = species <= 251 || johtoExtras.Contains(species);

            if (caught)
            {
                nationalCaught++;
                if (!isMythical) official484Caught++;
                if (isJohto)
                {
                    johto256Caught++;
                    if (species is not (151 or 251))
                        johto254Caught++;
                }
            }

            if (seen)
                nationalSeen++;

            var info = personal[species];
            string type1 = info.Type1 < typeNames.Length ? typeNames[info.Type1] : "Normal";
            string? type2 = info.Type2 != info.Type1 && info.Type2 < typeNames.Length ? typeNames[info.Type2] : null;

            entries.Add(new DexEntry
            {
                SpeciesId = species,
                Name = species < speciesNames.Length ? speciesNames[species] : $"Species #{species}",
                Status = caught ? DexEntryStatus.Caught : seen ? DexEntryStatus.SeenOnly : DexEntryStatus.Missing,
                IsSeen = seen,
                IsCaught = caught,
                IsJohto = isJohto,
                IsMythical = isMythical,
                Type1 = type1,
                Type2 = type2,
            });
        }

        return new PokedexProgress
        {
            Entries = entries,
            NationalCaught = nationalCaught,
            NationalSeen = nationalSeen,
            Official484Caught = official484Caught,
            Official484Total = NationalDexMax - mythicals.Count,
            Johto256Caught = johto256Caught,
            Johto254Caught = johto254Caught,
            UnownFormsCaught = CompletionEvaluator.CountUnownForms(sav),
        };
    }

    private static List<PartyMember> BuildParty(SAV4HGSS sav, string[] speciesNames, string[] itemNames)
    {
        var members = new List<PartyMember>(6);
        var party = sav.PartyData;

        for (int i = 0; i < party.Count; i++)
        {
            if (party[i] is not PK4 pk || pk.Species == 0)
                continue;

            int rawLeaf = pk.ShinyLeaf;
            bool hasCrown = (rawLeaf & 0x20) != 0;
            int leafCount = hasCrown ? 5 : BitOperations.PopCount((uint)(rawLeaf & 0x1F));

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
                HeldItemName = heldItem,
                ShinyLeafCount = leafCount,
                HasLeafCrown = hasCrown,
            });
        }

        return members;
    }

    private static string ReadManifestJson()
    {
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "Data", "heartgold.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "Data", "heartgold.json"),
        ];

        string? onDisk = candidates.FirstOrDefault(File.Exists);
        if (onDisk is not null)
            return File.ReadAllText(onDisk);

        using Stream? stream = typeof(HeartGoldSaveService).Assembly
            .GetManifestResourceStream("PokeLog.Data.heartgold.json");
        if (stream is null)
            throw new FileNotFoundException("Could not locate Data/heartgold.json manifest on disk or in embedded resources.");

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static byte[] ReadAllBytesShared(string filePath)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var ms = new MemoryStream((int)Math.Min(fs.Length, int.MaxValue));
        fs.CopyTo(ms);
        return ms.ToArray();
    }
}
