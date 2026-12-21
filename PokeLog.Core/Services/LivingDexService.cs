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
        _ => 6,
    };

    private static IReadOnlyList<SpeciesCatalogItem> BuildCatalog()
    {
        var strings = GameInfo.GetStrings("en");
        var speciesNames = strings.specieslist;
        var typeNames = strings.types;
        var personal = PersonalTable.XY;

        var list = new List<SpeciesCatalogItem>(LivingDexReport.NationalTotal);
        for (ushort species = 1; species <= LivingDexReport.NationalTotal; species++)
        {
            var info = personal.GetFormEntry(species, 0);
            string type1 = info.Type1 < typeNames.Length ? typeNames[info.Type1] : "Normal";
            string? type2 = info.Type2 != info.Type1 && info.Type2 < typeNames.Length ? typeNames[info.Type2] : null;
            string name = species < speciesNames.Length ? speciesNames[species] : $"Species #{species}";

            list.Add(new SpeciesCatalogItem(species, name, type1, type2, GenerationForSpecies(species)));
        }

        return list;
    }

    private sealed record SpeciesCatalogItem(int SpeciesId, string Name, string Type1, string? Type2, int Generation);
}
