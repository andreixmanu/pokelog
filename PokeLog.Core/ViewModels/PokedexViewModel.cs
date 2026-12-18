using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PokeLog.Models;

namespace PokeLog.ViewModels;

public enum PokedexFilterMode
{
    All,
    Caught,
    SeenOnly,
    Missing,
    Johto,
    National484,
    National493,
}

/// <summary>
/// Single Pokédex tile bound with the currently selected sprite variant (Box Icon or HGSS Battle, Regular or Shiny).
/// </summary>
public sealed class DexTileItem(DexEntry entry, string spriteUri, double spriteWidth, double spriteHeight)
{
    public DexEntry Entry { get; } = entry;
    public string SpriteUri { get; } = spriteUri;
    public double SpriteWidth { get; } = spriteWidth;
    public double SpriteHeight { get; } = spriteHeight;
}

/// <summary>
/// Single virtualized row in the responsive Pokédex sprite grid.
/// </summary>
public sealed class DexSpriteRow(IReadOnlyList<DexTileItem> items, int columns)
{
    public IReadOnlyList<DexTileItem> Items { get; } = items;
    public int Columns { get; } = columns;
}

/// <summary>
/// ViewModel for PokedexPage: searchable, virtualized 493-entry sprite tile grid
/// with filter pills (All, Caught, Seen Only, Missing, Johto, National 484, National 493)
/// and Box Icon / HGSS Battle / Shiny sprite toggles.
/// </summary>
public sealed partial class PokedexViewModel : ObservableObject
{
    private readonly List<DexEntry> _allEntries = [];
    private int _columnsPerRow = 7;
    private int _regionalTotal = 256;
    private int _officialNationalTotal = 484;
    private int _maxSpeciesId = 493;

    public ObservableCollection<DexSpriteRow> Rows { get; } = [];
    public ObservableCollection<DexTileItem> FlatItems { get; } = [];

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterAll))]
    [NotifyPropertyChangedFor(nameof(IsFilterCaught))]
    [NotifyPropertyChangedFor(nameof(IsFilterSeenOnly))]
    [NotifyPropertyChangedFor(nameof(IsFilterMissing))]
    [NotifyPropertyChangedFor(nameof(IsFilterJohto))]
    [NotifyPropertyChangedFor(nameof(IsFilterNational484))]
    [NotifyPropertyChangedFor(nameof(IsFilterNational493))]
    private PokedexFilterMode _activeFilter = PokedexFilterMode.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIconSpritesMode))]
    private bool _useBattleSprites;

    [ObservableProperty]
    private bool _showShinySprites;

    [ObservableProperty]
    private int _filteredCount;

    [ObservableProperty]
    private string _counterDisplay = "0 / 493";

    [ObservableProperty]
    private string _unownDisplay = "Unown 0/28";

    [ObservableProperty]
    private bool _supportsUnownForms = true;

    [ObservableProperty]
    private string _regionalFilterLabel = "Johto";

    [ObservableProperty]
    private string _nationalOfficialFilterLabel = "National (484)";

    [ObservableProperty]
    private string _nationalFullFilterLabel = "National (493)";

    public bool IsFilterAll => ActiveFilter == PokedexFilterMode.All;
    public bool IsFilterCaught => ActiveFilter == PokedexFilterMode.Caught;
    public bool IsFilterSeenOnly => ActiveFilter == PokedexFilterMode.SeenOnly;
    public bool IsFilterMissing => ActiveFilter == PokedexFilterMode.Missing;
    public bool IsFilterJohto => ActiveFilter == PokedexFilterMode.Johto;
    public bool IsFilterNational484 => ActiveFilter == PokedexFilterMode.National484;
    public bool IsFilterNational493 => ActiveFilter == PokedexFilterMode.National493;
    public bool IsIconSpritesMode => !UseBattleSprites;

    public void Load(PokedexProgress progress)
    {
        _allEntries.Clear();
        _allEntries.AddRange(progress.Entries);
        _maxSpeciesId = progress.MaxSpeciesId > 0 ? progress.MaxSpeciesId : progress.Entries.Count;
        _officialNationalTotal = progress.Official484Total > 0 ? progress.Official484Total : _maxSpeciesId;
        _regionalTotal = progress.Entries.Count(e => e.IsRegional || e.IsJohto);

        RegionalFilterLabel = string.IsNullOrWhiteSpace(progress.RegionalDexName) ? "Regional" : progress.RegionalDexName;
        NationalOfficialFilterLabel = $"National ({_officialNationalTotal})";
        NationalFullFilterLabel = $"National ({_maxSpeciesId})";
        SupportsUnownForms = progress.SupportsUnownForms;
        UnownDisplay = $"Unown {progress.UnownFormsCaught}/28";
        RebuildRows();
    }

    public void Clear()
    {
        _allEntries.Clear();
        Rows.Clear();
        FlatItems.Clear();
        SearchQuery = string.Empty;
        ActiveFilter = PokedexFilterMode.All;
        UseBattleSprites = false;
        ShowShinySprites = false;
        FilteredCount = 0;
        _regionalTotal = 256;
        _officialNationalTotal = 484;
        _maxSpeciesId = 493;
        RegionalFilterLabel = "Johto";
        NationalOfficialFilterLabel = "National (484)";
        NationalFullFilterLabel = "National (493)";
        SupportsUnownForms = true;
        CounterDisplay = "0 / 493";
        UnownDisplay = "Unown 0/28";
    }

    public void SetColumns(int columns)
    {
        int clamped = Math.Clamp(columns, 4, 12);
        if (clamped == _columnsPerRow)
            return;

        _columnsPerRow = clamped;
        RebuildRows();
    }

    [RelayCommand]
    private void SetFilter(string? filterName)
    {
        if (Enum.TryParse<PokedexFilterMode>(filterName, ignoreCase: true, out var mode))
            ActiveFilter = mode;
    }

    [RelayCommand]
    private void SelectIconSprites()
    {
        UseBattleSprites = false;
    }

    [RelayCommand]
    private void SelectBattleSprites()
    {
        UseBattleSprites = true;
    }

    [RelayCommand]
    private void ToggleShinySprites()
    {
        ShowShinySprites = !ShowShinySprites;
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchQuery = string.Empty;
    }

    partial void OnSearchQueryChanged(string value) => RebuildRows();

    partial void OnActiveFilterChanged(PokedexFilterMode value) => RebuildRows();

    partial void OnUseBattleSpritesChanged(bool value) => RebuildRows();

    partial void OnShowShinySpritesChanged(bool value) => RebuildRows();

    private void RebuildRows()
    {
        Rows.Clear();
        FlatItems.Clear();

        double spriteWidth = UseBattleSprites ? 80.0 : 68.0;
        double spriteHeight = UseBattleSprites ? 80.0 : 56.0;

        var filtered = new List<DexTileItem>(_allEntries.Count);
        foreach (var entry in _allEntries)
        {
            if (MatchesFilter(entry))
            {
                string uri = (UseBattleSprites, ShowShinySprites) switch
                {
                    (false, false) => entry.IconSpriteUri,
                    (false, true) => entry.IconShinySpriteUri,
                    (true, false) => entry.BattleSpriteUri,
                    (true, true) => entry.BattleShinySpriteUri,
                };
                var tile = new DexTileItem(entry, uri, spriteWidth, spriteHeight);
                filtered.Add(tile);
                FlatItems.Add(tile);
            }
        }

        FilteredCount = filtered.Count;
        int scopeTotal = ActiveFilter switch
        {
            PokedexFilterMode.Johto => _regionalTotal,
            PokedexFilterMode.National484 => _officialNationalTotal,
            _ => _allEntries.Count,
        };
        CounterDisplay = $"{FilteredCount} / {scopeTotal}";

        for (int i = 0; i < filtered.Count; i += _columnsPerRow)
        {
            int sliceLen = Math.Min(_columnsPerRow, filtered.Count - i);
            var slice = filtered.GetRange(i, sliceLen);
            Rows.Add(new DexSpriteRow(slice, _columnsPerRow));
        }
    }

    private bool MatchesFilter(DexEntry entry)
    {
        bool passesPill = ActiveFilter switch
        {
            PokedexFilterMode.Caught => entry.Status == DexEntryStatus.Caught,
            PokedexFilterMode.SeenOnly => entry.Status == DexEntryStatus.SeenOnly,
            PokedexFilterMode.Missing => entry.Status == DexEntryStatus.Missing,
            PokedexFilterMode.Johto => entry.IsRegional || entry.IsJohto,
            PokedexFilterMode.National484 => entry.IsRequiredForOfficialNational,
            PokedexFilterMode.National493 => true,
            _ => true,
        };

        if (!passesPill)
            return false;

        if (string.IsNullOrWhiteSpace(SearchQuery))
            return true;

        string q = SearchQuery.Trim();
        string qNoHash = q.TrimStart('#');

        return entry.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || entry.DexNumberDisplay.Contains(q, StringComparison.OrdinalIgnoreCase)
            || entry.SpeciesId.ToString().Contains(qNoHash, StringComparison.OrdinalIgnoreCase)
            || entry.TypeDisplay.Contains(q, StringComparison.OrdinalIgnoreCase);
    }
}
