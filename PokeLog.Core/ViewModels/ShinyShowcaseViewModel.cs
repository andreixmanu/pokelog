using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PokeLog.Models;

namespace PokeLog.ViewModels;

public sealed partial class ShinyShowcaseViewModel : ObservableObject
{
    public ObservableCollection<ShinyShowcaseEntry> Shinies { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private bool _hasShinies;

    public bool IsEmpty => !HasShinies;

    [ObservableProperty]
    private string _summaryText = "No shiny Pokémon stored in this profile yet.";

    public void Load(IReadOnlyList<SaveSnapshot> snapshots)
    {
        Shinies.Clear();
        var items = new List<ShinyShowcaseEntry>();
        foreach (var snap in snapshots)
        {
            var names = snap.Pokedex.Entries.ToDictionary(e => e.SpeciesId, e => e.Name);
            foreach (var pk in snap.OwnedPokemon.Where(p => p.IsShiny))
            {
                string speciesName = names.TryGetValue(pk.SpeciesId, out var n) ? n : $"#{pk.SpeciesId:D3}";
                items.Add(new ShinyShowcaseEntry(
                    pk.SpeciesId, speciesName, pk.Nickname, pk.IsNicknamed, pk.Level, pk.Box,
                    snap.Trainer.GameVersionName, snap.Trainer.Name,
                    pk.OriginGame, pk.MetLocation, pk.BallName, pk.Nature, pk.Ribbons));
            }
        }

        foreach (var item in items.OrderBy(i => i.SpeciesId).ThenBy(i => i.SaveGameName))
            Shinies.Add(item);

        HasShinies = Shinies.Count > 0;
        SummaryText = Shinies.Count == 0
            ? "No shiny Pokémon stored in this profile yet."
            : $"{Shinies.Count} {(Shinies.Count == 1 ? "shiny" : "shinies")} across {snapshots.Count} {(snapshots.Count == 1 ? "save" : "saves")}";
    }
}
