using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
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
/// ViewModel for PokedexPage: searchable, virtualized 493-entry Pokédex tracker
/// with filter pills (All, Caught, Seen Only, Missing, Johto, National 484, National 493).
/// </summary>
public sealed partial class PokedexViewModel : ObservableObject
{
    private readonly ObservableCollection<DexEntry> _allEntries = [];

    public ICollectionView EntriesView { get; }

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
    private int _nationalCaughtCount;

    [ObservableProperty]
    private int _nationalSeenCount;

    [ObservableProperty]
    private int _official484CaughtCount;

    [ObservableProperty]
    private int _johto256CaughtCount;

    [ObservableProperty]
    private int _unownFormsCount;

    [ObservableProperty]
    private int _filteredCount;

    [ObservableProperty]
    private string _scopeSummary = "Showing 0 of 493 Pokémon";

    public bool IsFilterAll => ActiveFilter == PokedexFilterMode.All;
    public bool IsFilterCaught => ActiveFilter == PokedexFilterMode.Caught;
    public bool IsFilterSeenOnly => ActiveFilter == PokedexFilterMode.SeenOnly;
    public bool IsFilterMissing => ActiveFilter == PokedexFilterMode.Missing;
    public bool IsFilterJohto => ActiveFilter == PokedexFilterMode.Johto;
    public bool IsFilterNational484 => ActiveFilter == PokedexFilterMode.National484;
    public bool IsFilterNational493 => ActiveFilter == PokedexFilterMode.National493;

    public PokedexViewModel()
    {
        EntriesView = CollectionViewSource.GetDefaultView(_allEntries);
        EntriesView.Filter = FilterEntry;
    }

    public void Load(PokedexProgress progress)
    {
        _allEntries.Clear();
        foreach (var entry in progress.Entries)
            _allEntries.Add(entry);

        NationalCaughtCount = progress.NationalCaught;
        NationalSeenCount = progress.NationalSeen;
        Official484CaughtCount = progress.Official484Caught;
        Johto256CaughtCount = progress.Johto256Caught;
        UnownFormsCount = progress.UnownFormsCaught;

        RefreshFilter();
    }

    public void Clear()
    {
        _allEntries.Clear();
        SearchQuery = string.Empty;
        ActiveFilter = PokedexFilterMode.All;
        NationalCaughtCount = 0;
        NationalSeenCount = 0;
        Official484CaughtCount = 0;
        Johto256CaughtCount = 0;
        UnownFormsCount = 0;
        FilteredCount = 0;
        ScopeSummary = "Showing 0 of 493 Pokémon";
    }

    [RelayCommand]
    private void SetFilter(string? filterName)
    {
        if (Enum.TryParse<PokedexFilterMode>(filterName, ignoreCase: true, out var mode))
            ActiveFilter = mode;
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchQuery = string.Empty;
    }

    partial void OnSearchQueryChanged(string value) => RefreshFilter();

    partial void OnActiveFilterChanged(PokedexFilterMode value) => RefreshFilter();

    private void RefreshFilter()
    {
        EntriesView.Refresh();
        int count = 0;
        foreach (var _ in EntriesView)
            count++;

        FilteredCount = count;
        int scopeTotal = ActiveFilter switch
        {
            PokedexFilterMode.Johto => 256,
            PokedexFilterMode.National484 => 484,
            _ => _allEntries.Count,
        };
        ScopeSummary = $"Showing {FilteredCount} of {scopeTotal} Pokémon";
    }

    private bool FilterEntry(object obj)
    {
        if (obj is not DexEntry entry)
            return false;

        bool passesPill = ActiveFilter switch
        {
            PokedexFilterMode.Caught => entry.Status == DexEntryStatus.Caught,
            PokedexFilterMode.SeenOnly => entry.Status == DexEntryStatus.SeenOnly,
            PokedexFilterMode.Missing => entry.Status == DexEntryStatus.Missing,
            PokedexFilterMode.Johto => entry.IsJohto,
            PokedexFilterMode.National484 => entry.IsRequiredForOfficial484,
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
