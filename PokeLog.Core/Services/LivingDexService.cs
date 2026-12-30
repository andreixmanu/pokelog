using PKHeX.Core;
using PokeLog.Models;

namespace PokeLog.Services;

/// <summary>
/// Aggregates Pokédex registration and owned Party/PC specimens across every save stored in a profile
/// into a unified #001–#721 National Living Dex report.
/// </summary>
public sealed class LivingDexService
{
    private static readonly Lazy<IReadOnlyList<SpeciesCatalogItem>> Catalog = new(BuildCatalog);

    public LivingDexReport BuildReport(IReadOnlyList<SaveSnapshot> snapshots)
    {
        var catalog = Catalog.Value;
        int total = LivingDexReport.NationalTotal;

        // Pre-index each save's dex entries and owned specimens by species ID.
        var perSave = new List<(SaveSnapshot Snapshot, Dictionary<int, DexEntry> Dex, Dictionary<int, List<OwnedPokemon>> Owned)>(snapshots.Count);
        foreach (var snapshot in snapshots)
        {
            var dexMap = new Dictionary<int, DexEntry>(snapshot.Pokedex.Entries.Count);
            foreach (var entry in snapshot.Pokedex.Entries)
                dexMap[entry.SpeciesId] = entry;

            var ownedMap = new Dictionary<int, List<OwnedPokemon>>();
            foreach (var pk in snapshot.OwnedPokemon)
            {
                if (!ownedMap.TryGetValue(pk.SpeciesId, out var list))
                {
                    list = [];
                    ownedMap[pk.SpeciesId] = list;
                }
                list.Add(pk);
            }

            perSave.Add((snapshot, dexMap, ownedMap));
        }

        var entries = new List<LivingDexEntry>(total);

        for (int i = 0; i < catalog.Count; i++)
        {
            var meta = catalog[i];
            int speciesId = meta.SpeciesId;
            var sources = new List<LivingDexSource>();
            var overallStatus = DexEntryStatus.Missing;

            foreach (var (snapshot, dexMap, ownedMap) in perSave)
            {
                dexMap.TryGetValue(speciesId, out var dexEntry);
                ownedMap.TryGetValue(speciesId, out var specimens);

                bool hasSpecimens = specimens is { Count: > 0 };
                var status = hasSpecimens || dexEntry?.Status == DexEntryStatus.Caught
                    ? DexEntryStatus.Caught
                    : dexEntry?.Status == DexEntryStatus.SeenOnly
                        ? DexEntryStatus.SeenOnly
                        : DexEntryStatus.Missing;

                if (status == DexEntryStatus.Missing)
                    continue;

                if (status > overallStatus)
                    overallStatus = status;

                sources.Add(new LivingDexSource
                {
                    GameId = snapshot.Trainer.GameId,
                    GameName = snapshot.Trainer.GameVersionName,
                    TrainerName = snapshot.Trainer.Name,
                    Status = status,
                    Specimens = hasSpecimens
                        ? specimens!.OrderBy(s => s.Box).ThenByDescending(s => s.Level).ToList()
                        : [],
                });
            }

            sources.Sort(static (a, b) =>
            {
                int ownedCmp = b.HasSpecimens.CompareTo(a.HasSpecimens);
                if (ownedCmp != 0) return ownedCmp;
                int statusCmp = b.Status.CompareTo(a.Status);
                if (statusCmp != 0) return statusCmp;
                return string.Compare(a.GameName, b.GameName, StringComparison.OrdinalIgnoreCase);
            });

            entries.Add(new LivingDexEntry
            {
                SpeciesId = speciesId,
                Name = meta.Name,
                Type1 = meta.Type1,
                Type2 = meta.Type2,
                Generation = meta.Generation,
                Status = overallStatus,
                Sources = sources,
            });
        }

        return new LivingDexReport
        {
            Entries = entries,
            SaveCount = snapshots.Count,
        };
    }

    public static int GenerationForSpecies(int speciesId) => speciesId switch
    {
        <= 151 => 1,
        <= 251 => 2,
        <= 386 => 3,
        <= 493 => 4,
        <= 649 => 5,
        <= 721 => 6,
        <= 809 => 7,
        <= 905 => 8,
        _ => 9,
    };

    private static IReadOnlyList<SpeciesCatalogItem> BuildCatalog()
    {
        var strings = GameInfo.GetStrings("en");
        var speciesNames = strings.specieslist;
        var typeNames = strings.types;
        var usum = PersonalTable.USUM;
        var swsh = PersonalTable.SWSH;
        var la = PersonalTable.LA;
        var sv = PersonalTable.SV;

        var list = new List<SpeciesCatalogItem>(LivingDexReport.NationalTotal);
        for (ushort species = 1; species <= LivingDexReport.NationalTotal; species++)
        {
            IPersonalType info = species switch
            {
                <= 807 => usum.GetFormEntry(species, 0),
                <= 898 => swsh.GetFormEntry(species, 0),
                <= 905 => la.GetFormEntry(species, 0),
                _ => sv.GetFormEntry(species, 0),
            };
            string type1 = info.Type1 < typeNames.Length ? typeNames[info.Type1] : "Normal";
            string? type2 = info.Type2 != info.Type1 && info.Type2 < typeNames.Length ? typeNames[info.Type2] : null;
            string name = species < speciesNames.Length ? speciesNames[species] : $"Species #{species}";

            list.Add(new SpeciesCatalogItem(species, name, type1, type2, GenerationForSpecies(species)));
        }

        return list;
    }

    private sealed record SpeciesCatalogItem(int SpeciesId, string Name, string Type1, string? Type2, int Generation);

    private static readonly (string Id, string Name, GameVersion Version)[] SupportedVersions =
    [
        ("red", "Red", GameVersion.RD), ("blue", "Blue", GameVersion.BU), ("yellow", "Yellow", GameVersion.YW),
        ("gold", "Gold", GameVersion.GD), ("silver", "Silver", GameVersion.SI), ("crystal", "Crystal", GameVersion.C),
        ("ruby", "Ruby", GameVersion.R), ("sapphire", "Sapphire", GameVersion.S), ("emerald", "Emerald", GameVersion.E),
        ("firered", "FireRed", GameVersion.FR), ("leafgreen", "LeafGreen", GameVersion.LG),
        ("diamond", "Diamond", GameVersion.D), ("pearl", "Pearl", GameVersion.P), ("platinum", "Platinum", GameVersion.Pt),
        ("heartgold", "HeartGold", GameVersion.HG), ("soulsilver", "SoulSilver", GameVersion.SS),
        ("black", "Black", GameVersion.B), ("white", "White", GameVersion.W),
        ("black2", "Black 2", GameVersion.B2), ("white2", "White 2", GameVersion.W2),
        ("x", "X", GameVersion.X), ("y", "Y", GameVersion.Y),
        ("omegaruby", "Omega Ruby", GameVersion.OR), ("alphasapphire", "Alpha Sapphire", GameVersion.AS),
        ("sun", "Sun", GameVersion.SN), ("moon", "Moon", GameVersion.MN),
        ("ultrasun", "Ultra Sun", GameVersion.US), ("ultramoon", "Ultra Moon", GameVersion.UM),
        ("sword", "Sword", GameVersion.SW), ("shield", "Shield", GameVersion.SH),
        ("brilliantdiamond", "Brilliant Diamond", GameVersion.BD), ("shiningpearl", "Shining Pearl", GameVersion.SP),
        ("legendsarceus", "Legends: Arceus", GameVersion.PLA),
        ("scarlet", "Scarlet", GameVersion.SL), ("violet", "Violet", GameVersion.VL),
        ("legendsza", "Legends: Z-A", GameVersion.ZA),
    ];

    private static readonly (GameVersion A, GameVersion B)[] VersionPairs =
    [
        (GameVersion.RD, GameVersion.BU), (GameVersion.GD, GameVersion.SI),
        (GameVersion.R, GameVersion.S), (GameVersion.FR, GameVersion.LG),
        (GameVersion.D, GameVersion.P), (GameVersion.HG, GameVersion.SS),
        (GameVersion.B, GameVersion.W), (GameVersion.B2, GameVersion.W2),
        (GameVersion.X, GameVersion.Y), (GameVersion.OR, GameVersion.AS),
        (GameVersion.SN, GameVersion.MN), (GameVersion.US, GameVersion.UM),
        (GameVersion.SW, GameVersion.SH), (GameVersion.BD, GameVersion.SP),
        (GameVersion.SL, GameVersion.VL),
    ];

    private static readonly GameVersion[] AllVersions = SupportedVersions.Select(v => v.Version).ToArray();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, (Dictionary<GameVersion, List<string>> Games, bool IsTradeEvo)> _encounterCache = new();

    public CatchGuideInfo GetCatchGuide(int speciesId, IReadOnlyList<string> profileGameIds, bool originOnly = false)
    {
        var cached = _encounterCache.GetOrAdd(speciesId, static id =>
        {
            var tree = EvolutionTree.GetEvolutionTree(id <= 905 ? EntityContext.Gen8 : EntityContext.Gen9);
            var games = new Dictionary<GameVersion, List<string>>();
            bool isTrade = false;
            ushort cur = (ushort)id;
            for (int depth = 0; depth < 3 && cur != 0; depth++)
            {
                PKM template = cur <= 905 ? new PK8 { Species = cur } : new PK9 { Species = cur };
                var encounters = EncounterMovesetGenerator.GenerateEncounters(template, ReadOnlyMemory<ushort>.Empty, AllVersions);
                foreach (var enc in encounters)
                {
                    if (enc is MysteryGift) continue;
                    foreach (var v in AllVersions)
                    {
                        if (!enc.Version.Contains(v)) continue;
                        if (!games.TryGetValue(v, out var locs)) games[v] = locs = [];
                        string loc = GameInfo.GetLocationName(false, enc.Location, enc.Generation, enc.Generation, v);
                        if (!string.IsNullOrWhiteSpace(loc) && !loc.StartsWith('-') && !locs.Contains(loc))
                            locs.Add(loc);
                    }
                }

                var prev = tree.Reverse.GetReverse(cur, 0).First;
                if (prev.Species == 0 || prev.Species == cur) break;
                if (depth == 0)
                {
                    foreach (var ev in tree.Forward.GetForward(prev.Species, prev.Form).Span)
                        if (ev.Species == cur && ev.Method is EvolutionType.Trade or EvolutionType.TradeHeldItem or EvolutionType.TradeShelmetKarrablast)
                            isTrade = true;
                }
                cur = prev.Species;
            }
            return (games, isTrade);
        });

        var eligible = originOnly
            ? cached.Games.Where(kv => PokemonSaveService.IsHomeOrigin(speciesId, kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value)
            : cached.Games;

        var profileSet = profileGameIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var profileGames = SupportedVersions
            .Where(v => profileSet.Contains(v.Id) && eligible.ContainsKey(v.Version))
            .Select(v =>
            {
                var locs = eligible[v.Version];
                if (locs.Count == 0) return v.Name;
                string shown = locs.Count <= 4 ? string.Join(", ", locs) : $"{string.Join(", ", locs.Take(4))} +{locs.Count - 4} more";
                return $"{v.Name}: {shown}";
            })
            .ToList();

        bool isExclusive = VersionPairs.Any(p => eligible.ContainsKey(p.A) ^ eligible.ContainsKey(p.B));
        return new CatchGuideInfo(profileGames, isExclusive, cached.IsTradeEvo);
    }
}
