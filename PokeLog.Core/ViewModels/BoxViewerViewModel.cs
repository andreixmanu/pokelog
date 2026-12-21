using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PokeLog.Models;

namespace PokeLog.ViewModels;

public sealed partial class BoxViewerViewModel : ObservableObject
{
    private const string AllSaves = "All Saves";
    private const string AllBoxes = "All Boxes";
    private readonly List<BoxSearchItem> _all = [];

    public ObservableCollection<string> SaveOptions { get; } = [AllSaves];
    public ObservableCollection<string> BoxOptions { get; } = [AllBoxes];
    public ObservableCollection<BoxSearchItem> Results { get; } = [];

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _selectedSave = AllSaves;
    [ObservableProperty] private string _selectedBox = AllBoxes;
    [ObservableProperty] private string _summaryText = "0 Pokémon";

    public void Load(IReadOnlyList<SaveSnapshot> snapshots)
    {
        _all.Clear();
        SaveOptions.Clear();
        SaveOptions.Add(AllSaves);

        foreach (var snap in snapshots)
        {
            SaveOptions.Add(snap.Trainer.GameVersionName);
            var names = snap.Pokedex.Entries.ToDictionary(e => e.SpeciesId, e => e.Name);
            foreach (var pk in snap.OwnedPokemon)
            {
                string speciesName = names.TryGetValue(pk.SpeciesId, out var n) ? n : $"#{pk.SpeciesId:D3}";
                _all.Add(new BoxSearchItem(
                    pk.SpeciesId, speciesName, pk.Nickname, pk.IsNicknamed, pk.Level, pk.Box,
                    pk.IsShiny, pk.HasPokerus, pk.HeldItem, pk.Moves,
                    snap.Trainer.GameVersionName, snap.Trainer.Name));
            }
        }

        BoxOptions.Clear();
        BoxOptions.Add(AllBoxes);
        if (_all.Any(i => i.Box == 0)) BoxOptions.Add("Party");
        foreach (int box in _all.Where(i => i.Box > 0).Select(i => i.Box).Distinct().Order())
            BoxOptions.Add($"Box {box}");

        if (!SaveOptions.Contains(SelectedSave)) SelectedSave = AllSaves;
        if (!BoxOptions.Contains(SelectedBox)) SelectedBox = AllBoxes;
        ApplyFilter();
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();
    partial void OnSelectedSaveChanged(string value) => ApplyFilter();
    partial void OnSelectedBoxChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        string q = SearchQuery.Trim();
        bool matchPokerus = q.Equals("pokerus", StringComparison.OrdinalIgnoreCase)
            || q.Equals("pokérus", StringComparison.OrdinalIgnoreCase)
            || q.Equals("pkrs", StringComparison.OrdinalIgnoreCase);

        Results.Clear();
        foreach (var item in _all)
        {
            if (SelectedSave != AllSaves && item.SaveGameName != SelectedSave) continue;
            if (SelectedBox != AllBoxes && (item.Box == 0 ? "Party" : $"Box {item.Box}") != SelectedBox) continue;

            if (q.Length > 0)
            {
                bool matches = (matchPokerus && item.HasPokerus)
                    || item.SpeciesName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.Nickname.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.DexNumberDisplay.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.HeldItem.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.SaveGameName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.Moves.Any(m => m.Contains(q, StringComparison.OrdinalIgnoreCase));
                if (!matches) continue;
            }
            Results.Add(item);
        }

        SummaryText = $"{Results.Count} / {_all.Count} Pokémon";
    }
}
