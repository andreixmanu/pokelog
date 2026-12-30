using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PokeLog.Models;

namespace PokeLog.ViewModels;

public sealed partial class BoxViewerViewModel : ObservableObject
{
    // Subtle dark-mode PKHeX wallpaper palette indexed by in-game wallpaper ID.
    private static readonly string[] WallpaperHex =
    [
        "#1D3326", "#252B36", "#362C1E", "#2F2B1D", "#2E2722", "#3A221E", "#22303A", "#262328",
        "#1E3438", "#172638", "#1B2E3C", "#202D40", "#342636", "#2B2430", "#222A2E", "#1B222C",
    ];

    private readonly List<BoxSearchItem> _all = [];
    private readonly Dictionary<string, IReadOnlyList<BoxInfo>> _boxesBySave = new(StringComparer.OrdinalIgnoreCase);
    private bool _isLoading;

    public ObservableCollection<string> SaveOptions { get; } = [];
    public ObservableCollection<string> BoxOptions { get; } = [];

    [ObservableProperty] private IReadOnlyList<BoxSlotView> _boxSlots = [];
    [ObservableProperty] private IReadOnlyList<BoxSearchItem> _results = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedPokemon))]
    private BoxSearchItem? _selectedPokemon;

    public bool HasSelectedPokemon => SelectedPokemon is not null;

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _selectedSave = string.Empty;
    [ObservableProperty] private int _selectedBoxIndex = -1;
    [ObservableProperty] private int _boxColumns = 6;
    [ObservableProperty] private string _boxBackgroundHex = WallpaperHex[0];
    [ObservableProperty] private string _summaryText = "No saves loaded";
    [ObservableProperty] private bool _hasSaves;
    [ObservableProperty] private bool _isSearching;
    [ObservableProperty] private bool _isShowingBox;

    public void Load(IReadOnlyList<SaveSnapshot> snapshots)
    {
        _isLoading = true;
        try
        {
            string previousSave = SelectedSave;
            _all.Clear();
            _boxesBySave.Clear();
            SaveOptions.Clear();

            foreach (var snap in snapshots)
            {
                string saveName = snap.Trainer.GameVersionName;
                SaveOptions.Add(saveName);
                _boxesBySave[saveName] = snap.Boxes.Count > 0
                    ? snap.Boxes
                    : Enumerable.Range(1, Math.Max(1, snap.OwnedPokemon.Select(p => p.Box).DefaultIfEmpty(1).Max()))
                        .Select(b => new BoxInfo(b, $"Box {b}", (b - 1) % WallpaperHex.Length, 30)).ToList();

                var names = snap.Pokedex.Entries.ToDictionary(e => e.SpeciesId, e => e.Name);
                foreach (var pk in snap.OwnedPokemon)
                {
                    string speciesName = names.TryGetValue(pk.SpeciesId, out var n) ? n : $"#{pk.SpeciesId:D3}";
                    _all.Add(new BoxSearchItem(
                        pk.SpeciesId, speciesName, pk.Nickname, pk.IsNicknamed, pk.Level, pk.Box, pk.Slot,
                        pk.IsShiny, pk.HasPokerus, pk.HeldItem, pk.Moves, saveName, snap.Trainer.Name)
                    {
                        Ability = pk.Ability,
                        Nature = pk.Nature,
                        IvHp = pk.IvHp,
                        IvAtk = pk.IvAtk,
                        IvDef = pk.IvDef,
                        IvSpA = pk.IvSpA,
                        IvSpD = pk.IvSpD,
                        IvSpe = pk.IvSpe,
                        EvHp = pk.EvHp,
                        EvAtk = pk.EvAtk,
                        EvDef = pk.EvDef,
                        EvSpA = pk.EvSpA,
                        EvSpD = pk.EvSpD,
                        EvSpe = pk.EvSpe,
                    });
                }
            }

            HasSaves = SaveOptions.Count > 0;
            string? matchedSave = SaveOptions.FirstOrDefault(s => string.Equals(s, previousSave, StringComparison.OrdinalIgnoreCase));
            SelectedSave = matchedSave ?? SaveOptions.FirstOrDefault() ?? string.Empty;
            RebuildBoxOptions();
        }
        finally
        {
            _isLoading = false;
        }

        UpdateView();
    }

    [RelayCommand]
    private void SelectPokemon(BoxSearchItem? item)
    {
        if (item is not null)
            SelectedPokemon = item;
    }

    [RelayCommand]
    private void PrevBox()
    {
        if (BoxOptions.Count > 0)
        {
            int cur = SelectedBoxIndex < 0 ? 0 : SelectedBoxIndex % BoxOptions.Count;
            SelectedBoxIndex = (cur - 1 + BoxOptions.Count) % BoxOptions.Count;
        }
    }

    [RelayCommand]
    private void NextBox()
    {
        if (BoxOptions.Count > 0)
        {
            int cur = SelectedBoxIndex < 0 ? -1 : SelectedBoxIndex % BoxOptions.Count;
            SelectedBoxIndex = (cur + 1) % BoxOptions.Count;
        }
    }

    partial void OnSearchQueryChanged(string value) { if (!_isLoading) UpdateView(); }
    partial void OnSelectedSaveChanged(string value)
    {
        if (_isLoading) return;
        _isLoading = true;
        try { RebuildBoxOptions(); }
        finally { _isLoading = false; }
        UpdateView();
    }
    partial void OnSelectedBoxIndexChanged(int value) { if (!_isLoading) UpdateView(); }

    private void RebuildBoxOptions()
    {
        BoxOptions.Clear();
        if (!string.IsNullOrEmpty(SelectedSave) && _boxesBySave.TryGetValue(SelectedSave, out var boxes))
        {
            foreach (var b in boxes) BoxOptions.Add(b.Name);
        }
        SelectedBoxIndex = BoxOptions.Count > 0 ? 0 : -1;
    }

    private void UpdateView()
    {
        string q = (SearchQuery ?? string.Empty).Trim();
        IsSearching = q.Length > 0;
        IsShowingBox = !IsSearching && HasSaves;

        if (IsSearching)
        {
            BoxSlots = [];
            bool matchPokerus = q.Equals("pokerus", StringComparison.OrdinalIgnoreCase)
                || q.Equals("pokérus", StringComparison.OrdinalIgnoreCase)
                || q.Equals("pkrs", StringComparison.OrdinalIgnoreCase);

            var matches = new List<BoxSearchItem>();
            foreach (var item in _all)
            {
                bool hit = (matchPokerus && item.HasPokerus)
                    || item.SpeciesName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.Nickname.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.DexNumberDisplay.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.HeldItem.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.SaveGameName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.Moves.Any(m => m.Contains(q, StringComparison.OrdinalIgnoreCase));
                if (hit) matches.Add(item);
            }
            Results = matches;
            SummaryText = $"{matches.Count} match{(matches.Count == 1 ? "" : "es")}";
            return;
        }

        Results = [];
        if (string.IsNullOrEmpty(SelectedSave) || !_boxesBySave.TryGetValue(SelectedSave, out var boxes) || boxes.Count == 0)
        {
            BoxSlots = [];
            SummaryText = "No saves loaded";
            return;
        }

        int idx = Math.Clamp(SelectedBoxIndex, 0, boxes.Count - 1);
        var box = boxes[idx];
        BoxColumns = box.SlotCount <= 20 ? 5 : 6;
        BoxBackgroundHex = WallpaperHex[(uint)box.WallpaperId % (uint)WallpaperHex.Length];

        var bySlot = _all
            .Where(p => string.Equals(p.SaveGameName, SelectedSave, StringComparison.OrdinalIgnoreCase) && p.Box == box.Index)
            .GroupBy(p => p.Slot)
            .ToDictionary(g => g.Key, g => g.First());

        var slots = new List<BoxSlotView>(box.SlotCount);
        int occupied = 0;
        for (int s = 0; s < box.SlotCount; s++)
        {
            bySlot.TryGetValue(s, out var pk);
            if (pk is not null) occupied++;
            slots.Add(new BoxSlotView(s, pk));
        }

        BoxSlots = slots;
        SummaryText = $"{occupied} / {box.SlotCount}";
        if (SelectedPokemon is null || !slots.Any(s => s.Pokemon == SelectedPokemon))
            SelectedPokemon = slots.FirstOrDefault(s => s.IsOccupied)?.Pokemon;
    }
}
