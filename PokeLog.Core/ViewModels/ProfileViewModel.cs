using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PokeLog.Models;

namespace PokeLog.ViewModels;

/// <summary>
/// Display card for a single game save stored inside the active profile.
/// </summary>
public sealed class ProfileGameCardItem
{
    public required string GameId { get; init; }
    public required string GameVersionName { get; init; }
    public int Generation { get; init; }
    public string GenerationLabel => Generation switch
    {
        1 => "Gen I",
        2 => "Gen II",
        3 => "Gen III",
        4 => "Gen IV",
        5 => "Gen V",
        6 => "Gen VI",
        _ => $"Gen {Generation}",
    };

    public string GameLogoUri => $"logos/{GameId.ToLowerInvariant()}.png";

    public required string TrainerName { get; init; }
    public ushort TrainerId { get; init; }
    public string FormattedTrainerId => $"#{TrainerId:D5}";
    public string PlaytimeDisplay { get; init; } = string.Empty;

    public double OfficialPercent { get; init; }
    public double AbsolutePercent { get; init; }
    public double ActivePercent { get; init; }
    public string FormattedActivePercent => $"{ActivePercent:F1}%";
    public string SecondaryPercentDisplay { get; init; } = string.Empty;

    public string BadgesDisplay { get; init; } = string.Empty;
    public string PokedexDisplay { get; init; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; init; }
    public string UpdatedAtDisplay
    {
        get
        {
            var local = UpdatedAt.ToLocalTime();
            return local.Date == DateTimeOffset.Now.Date
                ? $"Updated today {local:HH:mm}"
                : $"Updated {local:MMM d, HH:mm}";
        }
    }

    public string? OriginalFilePath { get; init; }
    public bool CanRefreshFromDisk { get; init; }
    public bool HasDiskUpdateAvailable { get; init; }
    public bool IsCurrentlyOpen { get; init; }

    public string RefreshTooltip => HasDiskUpdateAvailable
        ? $"Newer save detected at {OriginalFilePath} — click to update"
        : $"Reload from {OriginalFilePath}";
}

public sealed record ProfileSaveHistoryItem(
    string GameVersionName,
    DateTimeOffset UploadedAt,
    IReadOnlyList<string> Changes)
{
    public string UploadedAtDisplay
    {
        get
        {
            var local = UploadedAt.ToLocalTime();
            return local.Date == DateTimeOffset.Now.Date
                ? $"Today, {local:HH:mm}"
                : $"{local:MMM d, yyyy · HH:mm}";
        }
    }
}

/// <summary>
/// ViewModel for ProfilePage: profile switcher/CRUD, global profile completion percentage,
/// Living Dex summary, per-game save cards, and save upload history.
/// </summary>
public sealed partial class ProfileViewModel : ObservableObject
{
    private bool _suppressSelectionChange;

    public ObservableCollection<SaveProfile> Profiles { get; } = [];
    public ObservableCollection<ProfileGameCardItem> GameCards { get; } = [];
    public ObservableCollection<ProfileSaveHistoryItem> SaveHistory { get; } = [];

    [ObservableProperty]
    private SaveProfile? _selectedProfile;

    [ObservableProperty]
    private string _activeProfileName = "Profile 1";

    [ObservableProperty]
    private double _globalCompletionPercent;

    [ObservableProperty]
    private string _formattedGlobalPercent = "0.0%";

    [ObservableProperty]
    private string _activeTierLabel = "Official 100%";

    [ObservableProperty]
    private int _savedGamesCount;

    [ObservableProperty]
    private string _savedGamesSummary = $"0 / {Services.PokemonSaveService.SupportedGameIds.Count} games";

    [ObservableProperty]
    private string _livingDexCaughtDisplay = $"0 / {LivingDexReport.NationalTotal}";

    [ObservableProperty]
    private string _livingDexSeenDisplay = $"0 / {LivingDexReport.NationalTotal}";

    [ObservableProperty]
    private string _totalPlaytimeDisplay = "0h 00m";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmptyProfile))]
    private bool _hasSavedGames;

    public bool IsEmptyProfile => !HasSavedGames;

    [ObservableProperty]
    private bool _isEditingProfileName;

    [ObservableProperty]
    private bool _isCreatingProfile;

    [ObservableProperty]
    private string _profileNameDraft = string.Empty;

    [ObservableProperty]
    private string _profileEditorPrompt = "New profile name";

    [ObservableProperty]
    private bool _canDeleteProfile;

    [ObservableProperty]
    private bool _hasSaveHistory;

    public Action<string>? SwitchProfileAction { get; set; }
    public Action<string>? CreateProfileAction { get; set; }
    public Action<string>? RenameActiveProfileAction { get; set; }
    public Action? DeleteActiveProfileAction { get; set; }
    public Action? ExportProfileBackupAction { get; set; }
    public Action? ImportProfileBackupAction { get; set; }
    public Action? ImportSaveAction { get; set; }
    public Action<string>? OpenGameAction { get; set; }
    public Action<string>? RefreshGameFromDiskAction { get; set; }
    public Action<string>? ReplaceGameFromFileAction { get; set; }
    public Action<string>? RemoveGameAction { get; set; }
    public Action? OpenLivingDexAction { get; set; }
    public Action? ScanForUpdatesAction { get; set; }

    public void Update(
        IReadOnlyList<SaveProfile> profiles,
        SaveProfile activeProfile,
        IReadOnlyList<ProfileGameCardItem> cards,
        LivingDexReport livingDex,
        bool isAbsoluteMode,
        int totalMinutes,
        IReadOnlyList<ProfileSaveHistoryItem>? history = null)
    {
        _suppressSelectionChange = true;
        try
        {
            Profiles.Clear();
            foreach (var p in profiles)
                Profiles.Add(p);
            SelectedProfile = activeProfile;
        }
        finally
        {
            _suppressSelectionChange = false;
        }

        ActiveProfileName = activeProfile.Name;
        CanDeleteProfile = profiles.Count > 1 || activeProfile.Saves.Count > 0;

        GameCards.Clear();
        foreach (var card in cards)
            GameCards.Add(card);

        SaveHistory.Clear();
        if (history is not null)
        {
            foreach (var item in history)
                SaveHistory.Add(item);
        }

        HasSaveHistory = SaveHistory.Count > 0;

        SavedGamesCount = cards.Count;
        HasSavedGames = cards.Count > 0;
        SavedGamesSummary = $"{cards.Count} / {Services.PokemonSaveService.SupportedGameIds.Count} games";
        ActiveTierLabel = isAbsoluteMode ? "Absolute 100%" : "Official 100%";

        double globalPct = cards.Count == 0
            ? 0.0
            : cards.Average(c => c.ActivePercent);

        GlobalCompletionPercent = globalPct;
        FormattedGlobalPercent = $"{globalPct:F1}%";

        LivingDexCaughtDisplay = $"{livingDex.CaughtCount} / {LivingDexReport.NationalTotal}";
        LivingDexSeenDisplay = $"{livingDex.SeenCount} / {LivingDexReport.NationalTotal}";

        int hours = totalMinutes / 60;
        int mins = totalMinutes % 60;
        TotalPlaytimeDisplay = $"{hours}h {mins:D2}m";
    }

    partial void OnSelectedProfileChanged(SaveProfile? value)
    {
        if (_suppressSelectionChange || value is null)
            return;

        IsEditingProfileName = false;
        SwitchProfileAction?.Invoke(value.Id);
    }

    [RelayCommand]
    private void StartCreateProfile()
    {
        IsCreatingProfile = true;
        ProfileEditorPrompt = "New profile name";
        ProfileNameDraft = $"Profile {Profiles.Count + 1}";
        IsEditingProfileName = true;
    }

    [RelayCommand]
    private void StartRenameProfile()
    {
        IsCreatingProfile = false;
        ProfileEditorPrompt = "Rename profile";
        ProfileNameDraft = ActiveProfileName;
        IsEditingProfileName = true;
    }

    [RelayCommand]
    private void ConfirmProfileName()
    {
        string name = (ProfileNameDraft ?? string.Empty).Trim();
        IsEditingProfileName = false;
        if (string.IsNullOrWhiteSpace(name))
            return;

        if (IsCreatingProfile)
            CreateProfileAction?.Invoke(name);
        else
            RenameActiveProfileAction?.Invoke(name);
    }

    [RelayCommand]
    private void CancelProfileName()
    {
        IsEditingProfileName = false;
    }

    [RelayCommand]
    private void DeleteActiveProfile()
    {
        IsEditingProfileName = false;
        DeleteActiveProfileAction?.Invoke();
    }

    [RelayCommand]
    private void ExportProfileBackup()
    {
        IsEditingProfileName = false;
        ExportProfileBackupAction?.Invoke();
    }

    [RelayCommand]
    private void ImportProfileBackup()
    {
        IsEditingProfileName = false;
        ImportProfileBackupAction?.Invoke();
    }

    [RelayCommand]
    private void ImportSave()
    {
        ImportSaveAction?.Invoke();
    }

    [RelayCommand]
    private void ScanForUpdates() => ScanForUpdatesAction?.Invoke();

    [RelayCommand]
    private void OpenGame(ProfileGameCardItem? card)
    {
        if (card is not null)
            OpenGameAction?.Invoke(card.GameId);
    }

    [RelayCommand]
    private void RefreshGameFromDisk(ProfileGameCardItem? card)
    {
        if (card is not null)
            RefreshGameFromDiskAction?.Invoke(card.GameId);
    }

    [RelayCommand]
    private void ReplaceGameFromFile(ProfileGameCardItem? card)
    {
        if (card is not null)
            ReplaceGameFromFileAction?.Invoke(card.GameId);
    }

    [RelayCommand]
    private void RemoveGame(ProfileGameCardItem? card)
    {
        if (card is not null)
            RemoveGameAction?.Invoke(card.GameId);
    }

    [RelayCommand]
    private void OpenLivingDex()
    {
        OpenLivingDexAction?.Invoke();
    }
}
