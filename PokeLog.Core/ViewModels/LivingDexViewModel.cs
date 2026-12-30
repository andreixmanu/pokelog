using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PokeLog.Models;

namespace PokeLog.ViewModels;

public enum LivingDexFilterMode
{
    All,
    Caught,
    Owned,
    HomeOrigin,
    NonOrigin,
    SeenOnly,
    Missing,
    Gen1,
    Gen2,
    Gen3,
    Gen4,
    Gen5,
    Gen6,
    Gen7,
    Gen8,
    Gen9,
}

public sealed class LivingDexTileItem(
    LivingDexEntry entry,
    string spriteUri,
    double spriteWidth,
    double spriteHeight,
    bool showCaughtIcon = false,
    bool showNonOriginWarning = false)
{
    public LivingDexEntry Entry { get; } = entry;
    public string SpriteUri { get; } = spriteUri;
    public double SpriteWidth { get; } = spriteWidth;
    public double SpriteHeight { get; } = spriteHeight;
    public bool ShowCaughtIcon { get; } = showCaughtIcon;
    public bool ShowNonOriginWarning { get; } = showNonOriginWarning;
}

public sealed class LivingDexRow(IReadOnlyList<LivingDexTileItem> items, int columns)
{
    public IReadOnlyList<LivingDexTileItem> Items { get; } = items;
    public int Columns { get; } = columns;
}

/// <summary>
/// ViewModel for LivingDexPage: cross-save #001–#721 National Living Dex grid
/// with filter pills, search, sprite toggles, and a species Details drawer.
/// </summary>
public sealed partial class LivingDexViewModel(bool isOriginDex = false) : ObservableObject
{
    private readonly List<LivingDexEntry> _allEntries = [];
    private int _columnsPerRow = 7;

    public bool IsOriginDex { get; } = isOriginDex;

    [ObservableProperty]
    private IReadOnlyList<LivingDexRow> _rows = [];

    [ObservableProperty]
    private IReadOnlyList<LivingDexTileItem> _flatItems = [];

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterAll))]
    [NotifyPropertyChangedFor(nameof(IsFilterCaught))]
    [NotifyPropertyChangedFor(nameof(IsFilterOwned))]
    [NotifyPropertyChangedFor(nameof(IsFilterHomeOrigin))]
    [NotifyPropertyChangedFor(nameof(IsFilterNonOrigin))]
    [NotifyPropertyChangedFor(nameof(IsFilterSeenOnly))]
    [NotifyPropertyChangedFor(nameof(IsFilterMissing))]
    [NotifyPropertyChangedFor(nameof(IsFilterGen1))]
    [NotifyPropertyChangedFor(nameof(IsFilterGen2))]
    [NotifyPropertyChangedFor(nameof(IsFilterGen3))]
    [NotifyPropertyChangedFor(nameof(IsFilterGen4))]
    [NotifyPropertyChangedFor(nameof(IsFilterGen5))]
    [NotifyPropertyChangedFor(nameof(IsFilterGen6))]
    [NotifyPropertyChangedFor(nameof(IsFilterGen7))]
    [NotifyPropertyChangedFor(nameof(IsFilterGen8))]
    [NotifyPropertyChangedFor(nameof(IsFilterGen9))]
    private LivingDexFilterMode _activeFilter = LivingDexFilterMode.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIconSpritesMode))]
    private bool _useBattleSprites;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedSpriteUri))]
    private bool _showShinySprites;

    [ObservableProperty]
    private int _caughtCount;

    [ObservableProperty]
    private int _seenOnlyCount;

    [ObservableProperty]
    private int _missingCount = LivingDexReport.NationalTotal;

    [ObservableProperty]
    private int _ownedCount;

    [ObservableProperty]
    private int _saveCount;

    [ObservableProperty]
    private string _caughtPercentDisplay = "0.0%";

    [ObservableProperty]
    private string _counterDisplay = $"0 / {LivingDexReport.NationalTotal}";

    [ObservableProperty]
    private string _profileSummaryLabel = "No saves in profile yet";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedEntry))]
    [NotifyPropertyChangedFor(nameof(SelectedSpriteUri))]
    [NotifyPropertyChangedFor(nameof(SelectedHasSources))]
    [NotifyPropertyChangedFor(nameof(SelectedHasNoSources))]
    [NotifyPropertyChangedFor(nameof(ShowCatchGuide))]
    private LivingDexEntry? _selectedEntry;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCatchGuide))]
    private CatchGuideInfo? _selectedCatchGuide;

    public bool HasSelectedEntry => SelectedEntry is not null;
    public bool SelectedHasSources => SelectedEntry is { Sources.Count: > 0 };
    public bool SelectedHasNoSources => SelectedEntry is { Sources.Count: 0 };
    public bool ShowCatchGuide => SelectedEntry is not null && SelectedCatchGuide is not null && (IsOriginDex ? !SelectedEntry.HasHomeOrigin : SelectedEntry.IsMissing);

    public string? SelectedSpriteUri => SelectedEntry is null
        ? null
        : ShowShinySprites ? SelectedEntry.BattleShinySpriteUri : SelectedEntry.BattleSpriteUri;

    public bool IsFilterAll => ActiveFilter == LivingDexFilterMode.All;
    public bool IsFilterCaught => ActiveFilter == LivingDexFilterMode.Caught;
    public bool IsFilterOwned => ActiveFilter == LivingDexFilterMode.Owned;
    public bool IsFilterHomeOrigin => ActiveFilter == LivingDexFilterMode.HomeOrigin;
    public bool IsFilterNonOrigin => ActiveFilter == LivingDexFilterMode.NonOrigin;
    public bool IsFilterSeenOnly => ActiveFilter == LivingDexFilterMode.SeenOnly;
    public bool IsFilterMissing => ActiveFilter == LivingDexFilterMode.Missing;
    public bool IsFilterGen1 => ActiveFilter == LivingDexFilterMode.Gen1;
    public bool IsFilterGen2 => ActiveFilter == LivingDexFilterMode.Gen2;
    public bool IsFilterGen3 => ActiveFilter == LivingDexFilterMode.Gen3;
    public bool IsFilterGen4 => ActiveFilter == LivingDexFilterMode.Gen4;
    public bool IsFilterGen5 => ActiveFilter == LivingDexFilterMode.Gen5;
    public bool IsFilterGen6 => ActiveFilter == LivingDexFilterMode.Gen6;
    public bool IsFilterGen7 => ActiveFilter == LivingDexFilterMode.Gen7;
    public bool IsFilterGen8 => ActiveFilter == LivingDexFilterMode.Gen8;
    public bool IsFilterGen9 => ActiveFilter == LivingDexFilterMode.Gen9;
    public bool IsIconSpritesMode => !UseBattleSprites;

    public Action<string>? OpenSourceGameAction { get; set; }
    public Action<string>? OpenUrlAction { get; set; }
    public Func<int, bool, CatchGuideInfo>? CatchGuideResolver { get; set; }

    public LivingDexEntry? FindEntry(int speciesId) =>
        _allEntries.FirstOrDefault(e => e.SpeciesId == speciesId);

    public void Load(LivingDexReport report, string profileName)
    {
        int? previousSelectedId = SelectedEntry?.SpeciesId;

        _allEntries.Clear();
        _allEntries.AddRange(report.Entries);

        CaughtCount = report.CaughtCount;
        SeenOnlyCount = report.SeenOnlyCount;
        MissingCount = report.MissingCount;
        OwnedCount = report.OwnedCount;
        SaveCount = report.SaveCount;
        CaughtPercentDisplay = $"{report.CaughtPercent:F1}%";
        UpdateProfileName(profileName);

        if (previousSelectedId is int id)
            SelectedEntry = _allEntries.FirstOrDefault(e => e.SpeciesId == id);
        else
            SelectedEntry = null;

        RebuildRows();
    }

    public void UpdateProfileName(string profileName)
    {
        string prefix = IsOriginDex ? "Origin Dex" : "Aggregated";
        ProfileSummaryLabel = SaveCount == 0
            ? $"{profileName} · Import saves to track your {(IsOriginDex ? "Origin Dex" : "Living Dex")}"
            : $"{profileName} · {prefix} across {SaveCount} {(SaveCount == 1 ? "save" : "saves")}";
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
        if (Enum.TryParse<LivingDexFilterMode>(filterName, ignoreCase: true, out var mode))
            ActiveFilter = mode;
    }

    [RelayCommand]
    private void SelectIconSprites() => UseBattleSprites = false;

    [RelayCommand]
    private void SelectBattleSprites() => UseBattleSprites = true;

    [RelayCommand]
    private void ToggleShinySprites()
    {
        ShowShinySprites = !ShowShinySprites;
        OnPropertyChanged(nameof(SelectedSpriteUri));
    }

    [RelayCommand]
    private void SelectEntry(LivingDexEntry? entry)
    {
        SelectedEntry = entry;
    }

    [RelayCommand]
    private void CloseDetails()
    {
        SelectedEntry = null;
    }

    [RelayCommand]
    private void OpenSourceGame(LivingDexSource? source)
    {
        if (source is not null)
            OpenSourceGameAction?.Invoke(source.GameId);
    }

    [RelayCommand]
    private void OpenBulbapedia()
    {
        if (SelectedEntry is null)
            return;

        string url = SelectedEntry.BulbapediaUrl;
        if (OpenUrlAction is not null)
        {
            OpenUrlAction(url);
            return;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            return;

        try
        {
            using var _ = Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch
        {
            // Ignore shell-launch failures (e.g. no default browser configured).
        }
    }

    partial void OnSelectedEntryChanged(LivingDexEntry? value) =>
        SelectedCatchGuide = value is not null && (IsOriginDex ? !value.HasHomeOrigin : value.IsMissing)
            ? CatchGuideResolver?.Invoke(value.SpeciesId, IsOriginDex)
            : null;

    partial void OnSearchQueryChanged(string value) => RebuildRows();

    partial void OnActiveFilterChanged(LivingDexFilterMode value) => RebuildRows();

    partial void OnUseBattleSpritesChanged(bool value) => RebuildRows();

    partial void OnShowShinySpritesChanged(bool value) => RebuildRows();

    private void RebuildRows()
    {
        double spriteWidth = UseBattleSprites ? 80.0 : 68.0;
        double spriteHeight = UseBattleSprites ? 80.0 : 56.0;
        string q = (SearchQuery ?? string.Empty).Trim();
        string qNoHash = q.TrimStart('#');

        var filtered = new List<LivingDexTileItem>(_allEntries.Count);
        foreach (var entry in _allEntries)
        {
            if (!MatchesFilter(entry, q, qNoHash))
                continue;

            string uri = (UseBattleSprites, ShowShinySprites) switch
            {
                (false, false) => entry.IconSpriteUri,
                (false, true) => $"shiny/{entry.SpeciesId:D3}.png",
                (true, false) => entry.BattleSpriteUri,
                (true, true) => entry.BattleShinySpriteUri,
            };
            bool showCaught = IsOriginDex ? entry.HasHomeOrigin : entry.IsCaught;
            bool showNonOrigin = IsOriginDex && entry.IsCaughtNonOrigin;
            filtered.Add(new LivingDexTileItem(entry, uri, spriteWidth, spriteHeight, showCaught, showNonOrigin));
        }

        int scopeTotal = ActiveFilter switch
        {
            LivingDexFilterMode.Gen1 => 151,
            LivingDexFilterMode.Gen2 => 100,
            LivingDexFilterMode.Gen3 => 135,
            LivingDexFilterMode.Gen4 => 107,
            LivingDexFilterMode.Gen5 => 156,
            LivingDexFilterMode.Gen6 => 72,
            LivingDexFilterMode.Gen7 => 88,
            LivingDexFilterMode.Gen8 => 96,
            LivingDexFilterMode.Gen9 => 120,
            _ => _allEntries.Count,
        };
        CounterDisplay = $"{filtered.Count} / {scopeTotal}";

        var rows = new List<LivingDexRow>((filtered.Count + _columnsPerRow - 1) / _columnsPerRow);
        for (int i = 0; i < filtered.Count; i += _columnsPerRow)
        {
            int sliceLen = Math.Min(_columnsPerRow, filtered.Count - i);
            rows.Add(new LivingDexRow(filtered.GetRange(i, sliceLen), _columnsPerRow));
        }

        FlatItems = filtered;
        Rows = rows;
    }

    private bool MatchesFilter(LivingDexEntry entry, string q, string qNoHash)
    {
        bool passesPill = ActiveFilter switch
        {
            LivingDexFilterMode.Caught => entry.IsCaught,
            LivingDexFilterMode.Owned => entry.IsOwned,
            LivingDexFilterMode.HomeOrigin => entry.HasHomeOrigin,
            LivingDexFilterMode.NonOrigin => entry.IsCaughtNonOrigin,
            LivingDexFilterMode.SeenOnly => entry.IsSeenOnly,
            LivingDexFilterMode.Missing => entry.IsMissing,
            LivingDexFilterMode.Gen1 => entry.Generation == 1,
            LivingDexFilterMode.Gen2 => entry.Generation == 2,
            LivingDexFilterMode.Gen3 => entry.Generation == 3,
            LivingDexFilterMode.Gen4 => entry.Generation == 4,
            LivingDexFilterMode.Gen5 => entry.Generation == 5,
            LivingDexFilterMode.Gen6 => entry.Generation == 6,
            LivingDexFilterMode.Gen7 => entry.Generation == 7,
            LivingDexFilterMode.Gen8 => entry.Generation == 8,
            LivingDexFilterMode.Gen9 => entry.Generation == 9,
            _ => true,
        };

        if (!passesPill)
            return false;

        if (q.Length == 0)
            return true;

        return entry.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || entry.DexNumberDisplay.Contains(q, StringComparison.OrdinalIgnoreCase)
            || (qNoHash.Length > 0 && entry.SpeciesId.ToString().Contains(qNoHash, StringComparison.OrdinalIgnoreCase))
            || entry.Type1.Contains(q, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(entry.Type2) && entry.Type2.Contains(q, StringComparison.OrdinalIgnoreCase));
    }
}
