using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PokeLog.DualScreen;
using PokeLog.Models;

namespace PokeLog.ViewModels;

/// <summary>
/// Shared dual-screen controller state bound by both primary Android pages and the companion
/// <c>SecondScreenPage</c>. Keeps single-screen phone mode and dual-screen handheld mode
/// (AYN Thor, Anbernic RG DDS, RG DS) seamlessly switchable at runtime.
/// </summary>
public sealed partial class DualScreenViewModel : ObservableObject, IDisposable
{
    private readonly ISecondaryDisplay? _secondaryDisplay;
    private readonly Action<DisplayModePreference>? _savePreference;

    public SecondScreenRoutes Routes { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAutoMode))]
    [NotifyPropertyChangedFor(nameof(IsSingleScreenMode))]
    [NotifyPropertyChangedFor(nameof(IsDualScreenMode))]
    [NotifyPropertyChangedFor(nameof(ModeShortLabel))]
    [NotifyPropertyChangedFor(nameof(ModeStatusText))]
    private DisplayModePreference _preference = DisplayModePreference.Auto;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowInlineCompanionSections))]
    [NotifyPropertyChangedFor(nameof(ModeShortLabel))]
    [NotifyPropertyChangedFor(nameof(ModeStatusText))]
    private bool _isDualScreenActive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ModeStatusText))]
    private bool _isHardwareAvailable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PrimaryDexColumns))]
    [NotifyPropertyChangedFor(nameof(CompanionSpriteSize))]
    [NotifyPropertyChangedFor(nameof(IsCompactSecondary))]
    [NotifyPropertyChangedFor(nameof(DeviceProfileBadge))]
    [NotifyPropertyChangedFor(nameof(ModeStatusText))]
    private DisplayLayoutMetrics _metrics = DualScreenLayout.ResolveMetrics(
        new ScreenPanel(0, 1080, 2400, 2.75),
        second: null,
        dualScreenActive: false);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdleOwner))]
    [NotifyPropertyChangedFor(nameof(IsProfileOwner))]
    [NotifyPropertyChangedFor(nameof(IsProfileOrIdle))]
    [NotifyPropertyChangedFor(nameof(IsLivingDexOwner))]
    [NotifyPropertyChangedFor(nameof(IsOverviewOwner))]
    [NotifyPropertyChangedFor(nameof(IsPokedexOwner))]
    [NotifyPropertyChangedFor(nameof(IsMilestonesOwner))]
    [NotifyPropertyChangedFor(nameof(IsBoxViewerOwner))]
    private SecondScreenOwner _currentOwner = SecondScreenOwner.Idle;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedDexEntry))]
    [NotifyPropertyChangedFor(nameof(SelectedDexSpriteUri))]
    private DexEntry? _selectedDexEntry;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedDexSpriteUri))]
    private bool _showShinyInspector;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedMilestoneCategory))]
    private MilestoneCategoryGroupViewModel? _selectedMilestoneCategory;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedBoxItem))]
    private BoxSearchItem? _selectedBoxItem;

    public bool IsAutoMode => Preference == DisplayModePreference.Auto;
    public bool IsSingleScreenMode => Preference == DisplayModePreference.SingleScreen;
    public bool IsDualScreenMode => Preference == DisplayModePreference.DualScreen;

    /// <summary>True when single-screen mode is active so inline panels (Next Up, Details) stay visible.</summary>
    public bool ShowInlineCompanionSections => !IsDualScreenActive;

    public int PrimaryDexColumns => Metrics.PrimaryDexColumns;
    public double CompanionSpriteSize => Metrics.CompanionSpriteSize;
    public bool IsCompactSecondary => Metrics.IsCompactSecondary;
    public string DeviceProfileBadge => $"{Metrics.DeviceLabel} · {Metrics.ResolutionSummary}";

    public string ModeShortLabel => Preference switch
    {
        DisplayModePreference.SingleScreen => "1-Screen",
        DisplayModePreference.DualScreen => "2-Screen",
        _ => IsDualScreenActive ? "Auto (2)" : "Auto (1)",
    };

    public string ModeStatusText => IsDualScreenActive
        ? $"{Metrics.DeviceLabel} ({Metrics.ResolutionSummary})"
        : IsHardwareAvailable
            ? "Single-Screen Mode (2nd screen paused)"
            : Preference == DisplayModePreference.DualScreen
                ? "Dual-Screen requested · waiting for 2nd display"
                : "Phone / Single-Screen";

    public bool IsIdleOwner => CurrentOwner == SecondScreenOwner.Idle;
    public bool IsProfileOwner => CurrentOwner == SecondScreenOwner.Profile;
    public bool IsProfileOrIdle => CurrentOwner is SecondScreenOwner.Profile or SecondScreenOwner.Idle;
    public bool IsLivingDexOwner => CurrentOwner == SecondScreenOwner.LivingDex;
    public bool IsOverviewOwner => CurrentOwner == SecondScreenOwner.Overview;
    public bool IsPokedexOwner => CurrentOwner == SecondScreenOwner.Pokedex;
    public bool IsMilestonesOwner => CurrentOwner == SecondScreenOwner.Milestones;
    public bool IsBoxViewerOwner => CurrentOwner == SecondScreenOwner.BoxViewer;

    public bool HasSelectedDexEntry => SelectedDexEntry is not null;
    public bool HasSelectedMilestoneCategory => SelectedMilestoneCategory is not null;
    public bool HasSelectedBoxItem => SelectedBoxItem is not null;

    public string? SelectedDexSpriteUri => SelectedDexEntry is null
        ? null
        : ShowShinyInspector ? SelectedDexEntry.BattleShinySpriteUri : SelectedDexEntry.BattleSpriteUri;

    public DualScreenViewModel(
        SecondScreenRoutes? routes = null,
        ISecondaryDisplay? secondaryDisplay = null,
        DisplayModePreference initialPreference = DisplayModePreference.Auto,
        Action<DisplayModePreference>? savePreference = null)
    {
        Routes = routes ?? new SecondScreenRoutes();
        _secondaryDisplay = secondaryDisplay;
        _savePreference = savePreference;
        _preference = initialPreference;

        Routes.CurrentChanged += OnRouteChanged;
        CurrentOwner = Routes.Current;

        if (_secondaryDisplay is not null)
        {
            _secondaryDisplay.StateChanged += OnSecondaryDisplayStateChanged;
            SyncFromHost();
        }
    }

    private void OnRouteChanged(object? sender, SecondScreenOwner e) => CurrentOwner = Routes.Current;

    private void OnSecondaryDisplayStateChanged(object? sender, EventArgs e) => SyncFromHost();

    public void Dispose()
    {
        Routes.CurrentChanged -= OnRouteChanged;
        if (_secondaryDisplay is not null)
            _secondaryDisplay.StateChanged -= OnSecondaryDisplayStateChanged;
    }

    [RelayCommand]
    public async Task SetModeAsync(string? modeName)
    {
        if (!Enum.TryParse<DisplayModePreference>(modeName, ignoreCase: true, out var pref) || !Enum.IsDefined(pref))
            return;

        await SetPreferenceAsync(pref);
    }

    [RelayCommand]
    public async Task ToggleSingleDualAsync()
    {
        var next = IsDualScreenActive || Preference == DisplayModePreference.DualScreen
            ? DisplayModePreference.SingleScreen
            : DisplayModePreference.DualScreen;
        await SetPreferenceAsync(next);
    }

    public async Task SetPreferenceAsync(DisplayModePreference preference)
    {
        Preference = preference;
        _savePreference?.Invoke(preference);

        if (_secondaryDisplay is not null)
            await _secondaryDisplay.ApplyPreferenceAsync(preference);

        SyncFromHost();
    }

    [RelayCommand]
    private void SelectDexEntry(DexEntry? entry)
    {
        SelectedDexEntry = entry;
    }

    [RelayCommand]
    private void ToggleShinyInspector()
    {
        ShowShinyInspector = !ShowShinyInspector;
    }

    [RelayCommand]
    private void SelectMilestoneCategory(MilestoneCategoryGroupViewModel? category)
    {
        SelectedMilestoneCategory = category;
    }

    [RelayCommand]
    private void SelectBoxItem(BoxSearchItem? item)
    {
        SelectedBoxItem = item;
    }

    public void SyncFromHost()
    {
        if (_secondaryDisplay is null)
            return;

        IsHardwareAvailable = _secondaryDisplay.IsHardwareAvailable;
        IsDualScreenActive = _secondaryDisplay.IsActive;
        Metrics = _secondaryDisplay.Metrics;
        OnPropertyChanged(nameof(ModeShortLabel));
    }
}
