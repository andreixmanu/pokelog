using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using PokeLog.Models;
using PokeLog.Services;

namespace PokeLog.ViewModels;

/// <summary>
/// Single star slot displayed in the persistent Trainer Card Header.
/// </summary>
public sealed record TrainerStarSlot(int StarIndex, string Title, bool IsEarned, string ProgressTooltip);

/// <summary>
/// Root ViewModel managing save loading, Official vs. Absolute 100% mode toggle,
/// persistent Trainer Card header state, and child page ViewModels.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly PokemonSaveService _saveService;
    private SaveAnalysisResult? _currentAnalysis;

    public OverviewViewModel Overview { get; } = new();
    public PokedexViewModel Pokedex { get; } = new();
    public MilestonesViewModel Milestones { get; } = new();

    public ObservableCollection<TrainerStarSlot> TrainerCardStarSlots { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLandingState))]
    private bool _hasSave;

    public bool ShowLandingState => !HasSave;

    [ObservableProperty]
    private bool _isDragOver;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOfficialMode))]
    private bool _isAbsoluteMode;

    public bool IsOfficialMode => !IsAbsoluteMode;

    [ObservableProperty]
    private TrainerProfile? _trainer;

    [ObservableProperty]
    private TierEvaluation? _activeTier;

    [ObservableProperty]
    private int _earnedStarCount;

    [ObservableProperty]
    private string _trainerCardColorLabel = "Normal Card";

    [ObservableProperty]
    private string _officialModeTooltip = "Official 100% — In-game Trainer Card & League completion";

    [ObservableProperty]
    private string _absoluteModeTooltip = "Absolute 100% — Full Living Dex, Frontier, Contests & Collectibles";

    public event EventHandler? SaveLoaded;

    public MainViewModel() : this(new PokemonSaveService())
    {
    }

    public MainViewModel(PokemonSaveService saveService)
    {
        _saveService = saveService;
    }

    [RelayCommand]
    private void BrowseSaveFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open Pokémon Save File (Gen III / Gen IV)",
            Filter = "Pokémon Save Files (*.sav;*.dsv)|*.sav;*.dsv|Raw Save (*.sav)|*.sav|DeSmuME Save (*.dsv)|*.dsv|All Files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };

        if (dialog.ShowDialog() == true)
            LoadSaveFile(dialog.FileName);
    }

    [RelayCommand]
    public void LoadSaveFile(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        try
        {
            ErrorMessage = null;
            var analysis = _saveService.LoadSave(filePath);
            ApplyAnalysis(analysis);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void SelectOfficialMode()
    {
        IsAbsoluteMode = false;
    }

    [RelayCommand]
    private void SelectAbsoluteMode()
    {
        IsAbsoluteMode = true;
    }

    [RelayCommand]
    private void DismissError()
    {
        ErrorMessage = null;
    }

    [RelayCommand]
    private void CloseSave()
    {
        _currentAnalysis = null;
        Trainer = null;
        ActiveTier = null;
        HasSave = false;
        EarnedStarCount = 0;
        TrainerCardColorLabel = "Normal Card";
        TrainerCardStarSlots.Clear();
        Overview.Clear();
        Pokedex.Clear();
        Milestones.Clear();
        ErrorMessage = null;
    }

    internal void ApplyAnalysis(SaveAnalysisResult analysis)
    {
        _currentAnalysis = analysis;
        Trainer = analysis.Snapshot.Trainer;

        var official = analysis.Report.OfficialTier;
        var absolute = analysis.Report.AbsoluteTier;
        EarnedStarCount = official.EarnedStarCount;
        OfficialModeTooltip = $"Official 100% — {official.TierSubtitle}";
        AbsoluteModeTooltip = $"Absolute 100% — {absolute.TierSubtitle}";

        TrainerCardColorLabel = Trainer.Generation == 3
            ? EarnedStarCount switch
            {
                >= 4 => "Gold Trainer Card",
                3 => "Silver Trainer Card",
                2 => "Copper Trainer Card",
                1 => "Bronze Trainer Card",
                _ => "Normal Card",
            }
            : EarnedStarCount switch
            {
                >= 5 => "Black Trainer Card",
                4 => "Gold Trainer Card",
                3 => "Silver Trainer Card",
                2 => "Bronze Trainer Card",
                1 => "Blue Trainer Card",
                _ => "Normal Card",
            };

        TrainerCardStarSlots.Clear();
        foreach (var star in official.TrainerCardStars)
        {
            TrainerCardStarSlots.Add(new TrainerStarSlot(
                star.StarIndex ?? 0,
                star.Title,
                star.IsDone,
                $"{star.Title}: {star.DisplayProgress}"));
        }

        Pokedex.Load(analysis.Snapshot.Pokedex);
        ApplyActiveTier();
        HasSave = true;
        SaveLoaded?.Invoke(this, EventArgs.Empty);
    }

    partial void OnIsAbsoluteModeChanged(bool value)
    {
        ApplyActiveTier();
    }

    private void ApplyActiveTier()
    {
        if (_currentAnalysis is null)
            return;

        var tier = IsAbsoluteMode
            ? _currentAnalysis.Report.AbsoluteTier
            : _currentAnalysis.Report.OfficialTier;

        ActiveTier = tier;
        Overview.Update(_currentAnalysis.Snapshot, tier);
        Milestones.Update(tier);
    }
}
