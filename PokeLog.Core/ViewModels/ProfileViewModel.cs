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
    public string UpdatedAtDisplay => UpdatedAt.Date == DateTimeOffset.Now.Date
        ? $"Updated today {UpdatedAt:HH:mm}"
        : $"Updated {UpdatedAt:MMM d, HH:mm}";

    public string? OriginalFilePath { get; init; }
    public bool CanRefreshFromDisk { get; init; }
    public bool HasDiskUpdateAvailable { get; init; }
    public bool IsCurrentlyOpen { get; init; }

    public CloudSaveStatus CloudStatus { get; init; }
    public bool CanUploadToCloud { get; init; }
    public bool HasCloudUpdateAvailable => CloudStatus is CloudSaveStatus.CloudUpdateAvailable or CloudSaveStatus.Conflict;
    public bool IsCloudLocalAhead => CloudStatus == CloudSaveStatus.LocalAhead;
    public bool IsCloudInSync => CloudStatus == CloudSaveStatus.InSync;
    public bool HasCloudStatus => CloudStatus != CloudSaveStatus.None;
    public string? CloudRemoteSummary { get; init; }
    public bool HasCloudRemoteSummary => !string.IsNullOrWhiteSpace(CloudRemoteSummary);

    public string CloudStatusBadge => CloudStatus switch
    {
        CloudSaveStatus.CloudUpdateAvailable => "Drive update",
        CloudSaveStatus.Conflict => "Sync conflict",
        CloudSaveStatus.LocalAhead => "Not uploaded",
        CloudSaveStatus.InSync => "Synced",
        _ => string.Empty,
    };

    public string RefreshTooltip => HasDiskUpdateAvailable
        ? $"Newer save detected at {OriginalFilePath} — click to update"
        : $"Reload from {OriginalFilePath}";
}

/// <summary>
/// A game save present in the profile's Google Drive folder that has not been downloaded to this device yet.
/// </summary>
public sealed class CloudRemoteSaveItem
{
    public required string GameId { get; init; }
    public required string GameVersionName { get; init; }
    public string GameLogoUri => $"logos/{GameId.ToLowerInvariant()}.png";
    public string TrainerName { get; init; } = string.Empty;
    public ushort TrainerId { get; init; }
    public string FormattedTrainerId => $"#{TrainerId:D5}";
    public string PlaytimeDisplay { get; init; } = string.Empty;
    public DateTimeOffset UploadedAt { get; init; }
    public string UploadedFrom { get; init; } = string.Empty;
    public string Subtitle =>
        $"{TrainerName} {FormattedTrainerId} · {PlaytimeDisplay} · {(string.IsNullOrWhiteSpace(UploadedFrom) ? "Google Drive" : UploadedFrom)} ({(UploadedAt.ToLocalTime().Date == DateTimeOffset.Now.Date ? $"today {UploadedAt.ToLocalTime():HH:mm}" : UploadedAt.ToLocalTime().ToString("MMM d, HH:mm"))})";
}

public sealed record ProfileSaveHistoryItem(
    string GameVersionName,
    DateTimeOffset UploadedAt,
    IReadOnlyList<string> Changes)
{
    public string UploadedAtDisplay => UploadedAt.Date == DateTimeOffset.Now.Date
        ? $"Today, {UploadedAt:HH:mm}"
        : $"{UploadedAt:MMM d, yyyy · HH:mm}";
}

/// <summary>
/// ViewModel for ProfilePage: profile switcher/CRUD, global profile completion percentage,
/// Living Dex summary, per-game save cards, Google Drive sync, and save upload history.
/// </summary>
public sealed partial class ProfileViewModel : ObservableObject
{
    private bool _suppressSelectionChange;

    public ObservableCollection<SaveProfile> Profiles { get; } = [];
    public ObservableCollection<ProfileGameCardItem> GameCards { get; } = [];
    public ObservableCollection<CloudRemoteSaveItem> CloudOnlySaves { get; } = [];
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

    public bool IsEmptyProfile => !HasSavedGames && !HasCloudOnlySaves;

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

    // --- Per-Profile Local Save Folder ---

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLocalSaveFolder))]
    [NotifyPropertyChangedFor(nameof(LocalSaveFolderSummary))]
    private string? _localSaveFolderDisplay;

    public bool HasLocalSaveFolder => !string.IsNullOrWhiteSpace(LocalSaveFolderDisplay);

    public string LocalSaveFolderSummary => HasLocalSaveFolder
        ? LocalSaveFolderDisplay!
        : "No folder linked (downloads update profile only)";

    // --- Google Drive Cloud Sync ---

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCloudSignedOut))]
    private bool _isCloudSignedIn;

    public bool IsCloudSignedOut => !IsCloudSignedIn;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCloudIdle))]
    private bool _isCloudBusy;

    public bool IsCloudIdle => !IsCloudBusy;

    [ObservableProperty]
    private string _cloudAccountDisplay = "Not connected";

    [ObservableProperty]
    private string _cloudSyncStatusText = "Sign in to sync saves between Windows and Android";

    [ObservableProperty]
    private bool _isEditingCloudSettings;

    [ObservableProperty]
    private string _cloudClientIdDraft = string.Empty;

    [ObservableProperty]
    private string _cloudClientSecretDraft = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCloudUpdates))]
    [NotifyPropertyChangedFor(nameof(CloudUpdatesBannerText))]
    private int _cloudUpdatesCount;

    public bool HasCloudUpdates => CloudUpdatesCount > 0;

    public string CloudUpdatesBannerText => CloudUpdatesCount == 1
        ? "1 game save update available on Google Drive."
        : $"{CloudUpdatesCount} game save updates available on Google Drive.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmptyProfile))]
    private bool _hasCloudOnlySaves;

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

    public Action? PickLocalSaveFolderAction { get; set; }
    public Action? ClearLocalSaveFolderAction { get; set; }
    public Action? SignInCloudAction { get; set; }
    public Action? SignOutCloudAction { get; set; }
    public Action<string, string>? SaveCloudSettingsAction { get; set; }
    public Action? CheckCloudUpdatesAction { get; set; }
    public Action? DownloadAllCloudUpdatesAction { get; set; }
    public Action<string>? UploadGameToCloudAction { get; set; }
    public Action<string>? DownloadGameFromCloudAction { get; set; }

    public void Update(
        IReadOnlyList<SaveProfile> profiles,
        SaveProfile activeProfile,
        IReadOnlyList<ProfileGameCardItem> cards,
        LivingDexReport livingDex,
        bool isAbsoluteMode,
        int totalMinutes,
        IReadOnlyList<ProfileSaveHistoryItem>? history = null,
        IReadOnlyList<CloudRemoteSaveItem>? cloudOnlySaves = null)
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
        LocalSaveFolderDisplay = activeProfile.LocalSaveFolderDisplay ?? activeProfile.LocalSaveFolder;

        GameCards.Clear();
        foreach (var card in cards)
            GameCards.Add(card);

        CloudOnlySaves.Clear();
        if (cloudOnlySaves is not null)
        {
            foreach (var remote in cloudOnlySaves)
                CloudOnlySaves.Add(remote);
        }

        HasCloudOnlySaves = CloudOnlySaves.Count > 0;
        CloudUpdatesCount = cards.Count(c => c.HasCloudUpdateAvailable) + CloudOnlySaves.Count;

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

    public void UpdateCloudAccountState(bool isSignedIn, string? accountEmail, string clientId, string clientSecret, string statusText)
    {
        IsCloudSignedIn = isSignedIn;
        CloudAccountDisplay = isSignedIn ? (string.IsNullOrWhiteSpace(accountEmail) ? "Connected to Google Drive" : accountEmail) : "Not connected";
        if (!IsEditingCloudSettings)
        {
            CloudClientIdDraft = clientId;
            CloudClientSecretDraft = clientSecret;
        }
        CloudSyncStatusText = statusText;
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
        string name = ProfileNameDraft.Trim();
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
    private void PickLocalSaveFolder() => PickLocalSaveFolderAction?.Invoke();

    [RelayCommand]
    private void ClearLocalSaveFolder() => ClearLocalSaveFolderAction?.Invoke();

    [RelayCommand]
    private void ToggleCloudSettings()
    {
        IsEditingCloudSettings = !IsEditingCloudSettings;
    }

    [RelayCommand]
    private void SaveCloudSettings()
    {
        SaveCloudSettingsAction?.Invoke(CloudClientIdDraft.Trim(), CloudClientSecretDraft.Trim());
        IsEditingCloudSettings = false;
    }

    [RelayCommand]
    private void CancelCloudSettings()
    {
        IsEditingCloudSettings = false;
    }

    [RelayCommand]
    private void SignInCloud() => SignInCloudAction?.Invoke();

    [RelayCommand]
    private void SignOutCloud() => SignOutCloudAction?.Invoke();

    [RelayCommand]
    private void CheckCloudUpdates() => CheckCloudUpdatesAction?.Invoke();

    [RelayCommand]
    private void DownloadAllCloudUpdates() => DownloadAllCloudUpdatesAction?.Invoke();

    [RelayCommand]
    private void UploadGameToCloud(ProfileGameCardItem? card)
    {
        if (card is not null)
            UploadGameToCloudAction?.Invoke(card.GameId);
    }

    [RelayCommand]
    private void DownloadGameFromCloud(ProfileGameCardItem? card)
    {
        if (card is not null)
            DownloadGameFromCloudAction?.Invoke(card.GameId);
    }

    [RelayCommand]
    private void DownloadRemoteOnlySave(CloudRemoteSaveItem? item)
    {
        if (item is not null)
            DownloadGameFromCloudAction?.Invoke(item.GameId);
    }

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
