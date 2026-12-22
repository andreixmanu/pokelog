using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PokeLog.Models;
using PokeLog.Services;

namespace PokeLog.ViewModels;

/// <summary>
/// Single star slot displayed in the persistent Trainer Card Header.
/// </summary>
public sealed record TrainerStarSlot(int StarIndex, string Title, bool IsEarned, string ProgressTooltip);

/// <summary>
/// Top-level navigation targets managed by platform shells (WPF MainWindow / Android AppShell).
/// </summary>
public enum MainNavTarget
{
    Profile,
    LivingDex,
    OriginDex,
    Overview,
    Pokedex,
    Milestones,
}

/// <summary>
/// Root ViewModel managing multi-save profiles, Global Living Dex, active save loading,
/// Official vs. Absolute 100% mode toggle, persistent Trainer Card header state, and child ViewModels.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly PokemonSaveService _saveService;
    private readonly ProfileService _profileService;
    private readonly LivingDexService _livingDexService;
    private readonly ISaveFilePicker? _filePicker;
    private readonly GoogleDriveSyncService _cloudSyncService;
    private readonly bool _ownsCloudSyncService;
    private readonly ILocalSaveFolderStore _localFolderStore;
    private readonly IGoogleAuthBroker? _googleAuthBroker;
    private readonly Dictionary<string, SaveAnalysisResult> _profileAnalyses = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, bool> _diskUpdateCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LocalFolderSaveFile> _discoveredFolderFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<FileSystemWatcher> _saveWatchers = [];
    private readonly SynchronizationContext? _uiContext = SynchronizationContext.Current;
    private HashSet<string> _watchedFilePaths = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _scanDebounceCts;
    private LivingDexReport _cachedLivingDex = LivingDexReport.Empty;
    private CloudProfileCheckResult? _lastCloudCheck;

    private SaveAnalysisResult? _currentAnalysis;
    private string? _pendingOverwritePath;
    private string? _pendingOverwriteFileName;
    private byte[]? _pendingOverwriteBytes;
    private SaveAnalysisResult? _pendingOverwriteAnalysis;
    private string? _pendingCloudUploadGameId;

    public ProfileViewModel Profile { get; } = new();
    public LivingDexViewModel LivingDex { get; } = new();
    public LivingDexViewModel OriginDex { get; } = new(isOriginDex: true);
    public OverviewViewModel Overview { get; } = new();
    public PokedexViewModel Pokedex { get; } = new();
    public MilestonesViewModel Milestones { get; } = new();
    public DualScreenViewModel DualScreen { get; }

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
    [NotifyPropertyChangedFor(nameof(HasStatusMessage))]
    private string? _statusMessage;

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    [ObservableProperty]
    private bool _hasPendingOverwrite;

    [ObservableProperty]
    private string _pendingOverwriteMessage = string.Empty;

    [ObservableProperty]
    private bool _hasPendingCloudUpload;

    [ObservableProperty]
    private string _pendingCloudUploadMessage = string.Empty;

    [ObservableProperty]
    private bool _canRefreshActiveSave;

    [ObservableProperty]
    private string _refreshActiveSaveTooltip = "Reload latest save from disk";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOfficialMode))]
    private bool _isAbsoluteMode;

    public bool IsOfficialMode => !IsAbsoluteMode;

    [ObservableProperty]
    private TrainerProfile? _trainer;

    [ObservableProperty]
    private TierEvaluation? _activeTier;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StarRatingSubtitle))]
    private int _earnedStarCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StarRatingSubtitle))]
    private int _maxStarCount = 5;

    public string StarRatingSubtitle => $"{EarnedStarCount} / {MaxStarCount} Stars";

    [ObservableProperty]
    private string _trainerCardColorLabel = "Normal Card";

    [ObservableProperty]
    private string _officialModeTooltip = "Official 100% — In-game Trainer Card & League completion";

    [ObservableProperty]
    private string _absoluteModeTooltip = "Absolute 100% — Full Living Dex, Frontier, Contests & Collectibles";

    [ObservableProperty]
    private string _activeProfileName = ProfileService.DefaultProfileName;

    [ObservableProperty]
    private string _globalCompletionBadge = "0.0%";

    public event EventHandler? SaveLoaded;
    public event EventHandler<MainNavTarget>? NavigationRequested;

    public MainViewModel(
        ISaveFilePicker? filePicker = null,
        ILocalSaveFolderStore? localFolderStore = null,
        IGoogleAuthBroker? googleAuthBroker = null,
        GoogleDriveSyncService? cloudSyncService = null)
        : this(new PokemonSaveService(), new ProfileService(), new LivingDexService(), filePicker, dualScreen: null, cloudSyncService, localFolderStore, googleAuthBroker)
    {
    }

    public MainViewModel(
        PokemonSaveService saveService,
        ProfileService? profileService = null,
        LivingDexService? livingDexService = null,
        ISaveFilePicker? filePicker = null,
        DualScreenViewModel? dualScreen = null,
        GoogleDriveSyncService? cloudSyncService = null,
        ILocalSaveFolderStore? localFolderStore = null,
        IGoogleAuthBroker? googleAuthBroker = null)
    {
        _saveService = saveService;
        _profileService = profileService ?? new ProfileService();
        _livingDexService = livingDexService ?? new LivingDexService();
        _filePicker = filePicker;
        DualScreen = dualScreen ?? new DualScreenViewModel();
        _localFolderStore = localFolderStore ?? new FileSystemSaveFolderStore();
        _googleAuthBroker = googleAuthBroker;

        if (cloudSyncService is not null)
        {
            _cloudSyncService = cloudSyncService;
            _ownsCloudSyncService = false;
        }
        else
        {
            string? configDir = profileService is not null
                ? Path.GetDirectoryName(_profileService.RootDirectory)
                : null;
            _cloudSyncService = new GoogleDriveSyncService(configDir);
            _ownsCloudSyncService = true;
        }

        WireChildCommands();
        InitializeProfiles();
    }

    private void WireChildCommands()
    {
        Profile.SwitchProfileAction = SwitchProfile;
        Profile.CreateProfileAction = CreateProfile;
        Profile.RenameActiveProfileAction = RenameActiveProfile;
        Profile.DeleteActiveProfileAction = DeleteActiveProfile;
        Profile.ExportProfileBackupAction = () => _ = ExportActiveProfileBackupAsync();
        Profile.ImportProfileBackupAction = () => _ = BrowseProfileBackupAsync();
        Profile.ImportSaveAction = () => _ = BrowseSaveFileAsync();
        Profile.OpenGameAction = OpenProfileSave;
        Profile.RefreshGameFromDiskAction = gameId => _ = RefreshGameFromDiskAsync(gameId);
        Profile.ReplaceGameFromFileAction = gameId => _ = ReplaceGameFromFileAsync(gameId);
        Profile.RemoveGameAction = RemoveProfileSave;
        Profile.OpenLivingDexAction = () => NavigationRequested?.Invoke(this, MainNavTarget.LivingDex);
        Profile.ScanForUpdatesAction = () => _ = ScanForUpdatesAsync(silentIfNone: false);

        Profile.PickLocalSaveFolderAction = () => _ = PickLocalSaveFolderAsync();
        Profile.ClearLocalSaveFolderAction = ClearLocalSaveFolder;
        Profile.SignInCloudAction = () => _ = SignInCloudAsync();
        Profile.SignOutCloudAction = SignOutCloud;
        Profile.SaveCloudSettingsAction = SaveCloudSettings;
        Profile.CheckCloudUpdatesAction = () => _ = CheckCloudUpdatesAsync(silentIfNone: false);
        Profile.DownloadAllCloudUpdatesAction = () => _ = DownloadAllCloudUpdatesAsync();
        Profile.UploadGameToCloudAction = gameId => _ = UploadGameToCloudAsync(gameId);
        Profile.DownloadGameFromCloudAction = gameId => _ = DownloadGameFromCloudAsync(gameId);

        LivingDex.OpenSourceGameAction = OpenProfileSave;
        OriginDex.OpenSourceGameAction = OpenProfileSave;
    }

    private void InitializeProfiles()
    {
        try
        {
            _profileService.Load();
            ReloadActiveProfileAnalyses();
            RefreshCloudAccountPresentation();
            TriggerAutomaticChecks();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to load profiles: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task BrowseSaveFileAsync()
    {
        if (_filePicker is null)
            return;

        try
        {
            var picked = await _filePicker.PickSaveFileAsync("Open Pokémon Save File (Gen I–VI)");
            if (picked is null)
                return;

            if (!string.IsNullOrWhiteSpace(picked.FilePath) && File.Exists(picked.FilePath))
                LoadSaveFile(picked.FilePath);
            else
                LoadSaveBytes(picked.Bytes, picked.FileName);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    public void LoadSaveFile(string? filePath)
    {
        LoadSaveFileInternal(filePath, overwriteIfExists: false, preferredGameId: null);
    }

    public void LoadSaveBytes(byte[] data, string fileName, bool overwriteIfExists = false, string? preferredGameId = null)
    {
        if (data is null || data.Length == 0)
            return;

        LoadAnalysisCore(
            load: () => _saveService.LoadSaveBytes(data, fileName, preferredGameId),
            fileName: fileName,
            rawBytes: data,
            originalFilePath: null,
            overwriteIfExists: overwriteIfExists);
    }

    internal void LoadSaveFileInternal(string? filePath, bool overwriteIfExists, string? preferredGameId)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        LoadAnalysisCore(
            load: () => _saveService.LoadSave(filePath, preferredGameId),
            fileName: Path.GetFileName(filePath),
            rawBytes: null,
            originalFilePath: filePath,
            overwriteIfExists: overwriteIfExists);
    }

    private void LoadAnalysisCore(
        Func<SaveAnalysisResult> load,
        string fileName,
        byte[]? rawBytes,
        string? originalFilePath,
        bool overwriteIfExists)
    {
        try
        {
            ErrorMessage = null;
            StatusMessage = null;
            ClearPendingOverwrite();

            var analysis = load();
            string gameId = analysis.Snapshot.Trainer.GameId;
            var activeProfile = _profileService.ActiveProfile;
            var state = originalFilePath is not null
                ? _profileService.GetSaveState(activeProfile.Id, gameId, originalFilePath)
                : _profileService.GetSaveState(activeProfile.Id, gameId, rawBytes!);

            if (state == ProfileSaveState.NotInProfile || (state == ProfileSaveState.Differs && overwriteIfExists))
            {
                _profileAnalyses.TryGetValue(gameId, out var previousAnalysis);
                if (originalFilePath is not null)
                    _profileService.ImportSave(activeProfile.Id, originalFilePath, analysis, previousAnalysis);
                else
                    _profileService.ImportSaveBytes(activeProfile.Id, fileName, rawBytes!, analysis, originalFilePath: null, previousAnalysis: previousAnalysis);

                _profileAnalyses[gameId] = analysis;
                StatusMessage = state == ProfileSaveState.NotInProfile
                    ? $"Added {analysis.Snapshot.Trainer.GameVersionName} to {activeProfile.Name}."
                    : $"Updated {analysis.Snapshot.Trainer.GameVersionName} in {activeProfile.Name}.";
                RefreshSaveWatchers();
                PromptPendingCloudUpload(gameId, analysis.Snapshot.Trainer.GameVersionName, activeProfile.Name);
            }
            else if (state == ProfileSaveState.Differs)
            {
                var existing = _profileService.FindSave(activeProfile.Id, gameId);
                PromptOverwrite(existing, analysis, originalFilePath, fileName, rawBytes, activeProfile.Name);
            }

            ApplyAnalysis(analysis);
            UpdateActiveSaveRefreshState();
            RefreshProfilePresentation();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void OverwriteActiveSaveInProfile()
    {
        if (_pendingOverwriteAnalysis is null)
            return;

        try
        {
            ErrorMessage = null;
            var activeProfile = _profileService.ActiveProfile;
            string gameId = _pendingOverwriteAnalysis.Snapshot.Trainer.GameId;

            _profileAnalyses.TryGetValue(gameId, out var previousAnalysis);
            if (_pendingOverwritePath is not null && !IsContentUri(_pendingOverwritePath))
                _profileService.ImportSave(activeProfile.Id, _pendingOverwritePath, _pendingOverwriteAnalysis, previousAnalysis);
            else if (_pendingOverwriteBytes is not null && _pendingOverwriteFileName is not null)
                _profileService.ImportSaveBytes(activeProfile.Id, _pendingOverwriteFileName, _pendingOverwriteBytes, _pendingOverwriteAnalysis, originalFilePath: _pendingOverwritePath, previousAnalysis: previousAnalysis);
            else
                return;

            _profileAnalyses[gameId] = _pendingOverwriteAnalysis;

            string gameName = _pendingOverwriteAnalysis.Snapshot.Trainer.GameVersionName;
            var overwritten = _pendingOverwriteAnalysis;
            ClearPendingOverwrite();
            if (HasSave && string.Equals(Trainer?.GameId, gameId, StringComparison.OrdinalIgnoreCase))
                ApplyAnalysis(overwritten);
            UpdateActiveSaveRefreshState();
            RefreshSaveWatchers();
            RefreshProfilePresentation(checkDiskUpdates: true, rebuildLivingDex: true);
            StatusMessage = $"Updated {gameName} in {activeProfile.Name}.";
            PromptPendingCloudUpload(gameId, gameName, activeProfile.Name);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void DismissOverwritePrompt()
    {
        ClearPendingOverwrite();
    }

    [RelayCommand]
    private async Task ConfirmPendingCloudUploadAsync()
    {
        string? gameId = _pendingCloudUploadGameId;
        ClearPendingCloudUpload();
        if (!string.IsNullOrWhiteSpace(gameId))
            await UploadGameToCloudAsync(gameId);
    }

    [RelayCommand]
    private void DismissPendingCloudUpload()
    {
        ClearPendingCloudUpload();
    }

    [RelayCommand]
    private void RefreshActiveSaveFromDisk()
    {
        if (Trainer is null)
            return;

        _ = RefreshGameFromDiskAsync(Trainer.GameId);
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
    private void DismissStatus()
    {
        StatusMessage = null;
    }

    [RelayCommand]
    private void CloseSave()
    {
        _currentAnalysis = null;
        Trainer = null;
        ActiveTier = null;
        HasSave = false;
        CanRefreshActiveSave = false;
        EarnedStarCount = 0;
        MaxStarCount = 5;
        TrainerCardColorLabel = "Normal Card";
        TrainerCardStarSlots.Clear();
        ClearPendingOverwrite();
        Overview.Clear();
        Pokedex.Clear();
        Milestones.Clear();
        DualScreen.SelectedDexEntry = null;
        DualScreen.SelectedMilestoneCategory = null;
        ErrorMessage = null;
        RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: false);
        NavigationRequested?.Invoke(this, MainNavTarget.Profile);
    }

    public void SwitchProfile(string profileId)
    {
        try
        {
            ErrorMessage = null;
            StatusMessage = null;
            ClearPendingOverwrite();
            ClearPendingCloudUpload();
            _lastCloudCheck = null;

            _profileService.SetActiveProfile(profileId);
            ReloadActiveProfileAnalyses();
            RefreshCloudAccountPresentation();
            TriggerAutomaticChecks();

            if (HasSave && Trainer is not null && _profileAnalyses.TryGetValue(Trainer.GameId, out var matching))
            {
                ApplyAnalysis(matching);
                UpdateActiveSaveRefreshState();
            }
            else if (HasSave)
            {
                CloseSave();
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public void CreateProfile(string name)
    {
        try
        {
            ErrorMessage = null;
            ClearPendingOverwrite();
            ClearPendingCloudUpload();
            _lastCloudCheck = null;

            var created = _profileService.CreateProfile(name);
            ReloadActiveProfileAnalyses();
            RefreshCloudAccountPresentation();
            TriggerAutomaticChecks();

            if (HasSave)
                CloseSave();

            StatusMessage = $"Created profile \"{created.Name}\".";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public void RenameActiveProfile(string name)
    {
        try
        {
            ErrorMessage = null;
            _profileService.RenameProfile(_profileService.ActiveProfile.Id, name);
            _lastCloudCheck = null;
            RefreshCloudAccountPresentation();
            RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: false);
            StatusMessage = $"Renamed profile to \"{_profileService.ActiveProfile.Name}\".";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public void DeleteActiveProfile()
    {
        try
        {
            ErrorMessage = null;
            ClearPendingOverwrite();
            ClearPendingCloudUpload();
            _lastCloudCheck = null;
            string removedName = _profileService.ActiveProfile.Name;

            _profileService.DeleteProfile(_profileService.ActiveProfile.Id);
            ReloadActiveProfileAnalyses();
            RefreshCloudAccountPresentation();
            TriggerAutomaticChecks();

            if (HasSave)
                CloseSave();

            StatusMessage = $"Deleted profile \"{removedName}\".";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public async Task ExportActiveProfileBackupAsync()
    {
        if (_filePicker is null)
            return;

        var activeProfile = _profileService.ActiveProfile;
        string safeName = SanitizeFileName(activeProfile.Name);
        string suggested = $"{safeName}-{DateTime.Now:yyyy-MM-dd}{ProfileService.BackupFileExtension}";

        try
        {
            string? targetPath = await _filePicker.PickBackupSavePathAsync(
                suggested,
                $"Backup Profile \"{activeProfile.Name}\"");
            if (string.IsNullOrWhiteSpace(targetPath))
                return;

            ErrorMessage = null;
            _profileService.ExportProfileBackup(activeProfile.Id, targetPath);
            int count = activeProfile.Saves.Count;
            string savesLabel = count == 1 ? "1 save" : $"{count} saves";
            StatusMessage = $"Backed up \"{activeProfile.Name}\" ({savesLabel}) to {Path.GetFileName(targetPath)}.";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to back up profile: {ex.Message}";
        }
    }

    public async Task BrowseProfileBackupAsync()
    {
        if (_filePicker is null)
            return;

        try
        {
            string? path = await _filePicker.PickBackupRestorePathAsync("Restore PokéLog Profile Backup");
            if (!string.IsNullOrWhiteSpace(path))
                ImportProfileBackupFile(path);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to restore profile backup: {ex.Message}";
        }
    }

    public void ImportProfileBackupFile(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        try
        {
            ErrorMessage = null;
            StatusMessage = null;
            ClearPendingOverwrite();

            var imported = _profileService.ImportProfileBackup(filePath);
            ReloadActiveProfileAnalyses();

            if (HasSave)
                CloseSave();
            else
                NavigationRequested?.Invoke(this, MainNavTarget.Profile);

            int count = imported.Saves.Count;
            string savesLabel = count == 1 ? "1 save" : $"{count} saves";
            StatusMessage = $"Restored profile \"{imported.Name}\" ({savesLabel}).";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to restore profile backup: {ex.Message}";
        }
    }

    private static string SanitizeFileName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = new(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        cleaned = cleaned.Trim().Trim('.');
        return string.IsNullOrWhiteSpace(cleaned) ? "PokeLog-Profile" : cleaned;
    }

    public void OpenProfileSave(string gameId)
    {
        try
        {
            ErrorMessage = null;
            StatusMessage = null;
            ClearPendingOverwrite();

            var activeProfile = _profileService.ActiveProfile;
            bool loadedFresh = false;
            if (!_profileAnalyses.TryGetValue(gameId, out var analysis))
            {
                var entry = _profileService.FindSave(activeProfile.Id, gameId);
                if (entry is null)
                    return;

                string storedPath = _profileService.GetStoredSavePath(activeProfile.Id, entry);
                analysis = _saveService.LoadSave(storedPath, preferredGameId: entry.GameId);
                _profileAnalyses[gameId] = analysis;
                loadedFresh = true;
            }

            ApplyAnalysis(analysis);
            UpdateActiveSaveRefreshState();
            RefreshProfilePresentation(rebuildLivingDex: loadedFresh, checkDiskUpdates: false);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public void RefreshGameFromDisk(string gameId)
    {
        RefreshGameFromDiskAsync(gameId).GetAwaiter().GetResult();
    }

    public async Task RefreshGameFromDiskAsync(string gameId)
    {
        try
        {
            ErrorMessage = null;
            var activeProfile = _profileService.ActiveProfile;
            var entry = _profileService.FindSave(activeProfile.Id, gameId);
            if (entry is null)
                return;

            string? sourceRef = null;
            string? sourceName = null;
            byte[]? loadedBytes = null;

            if (_discoveredFolderFiles.TryGetValue(gameId, out var discovered))
            {
                sourceRef = discovered.FileRef;
                sourceName = discovered.FileName;
                loadedBytes = await _localFolderStore.ReadFileAsync(discovered.FileRef);
            }
            else if (!string.IsNullOrWhiteSpace(entry.OriginalFilePath))
            {
                if (IsContentUri(entry.OriginalFilePath))
                {
                    sourceRef = entry.OriginalFilePath;
                    sourceName = entry.LocalFileName ?? entry.StoredFileName;
                    loadedBytes = await _localFolderStore.ReadFileAsync(entry.OriginalFilePath);
                }
                else if (File.Exists(entry.OriginalFilePath))
                {
                    sourceRef = entry.OriginalFilePath;
                    sourceName = Path.GetFileName(entry.OriginalFilePath);
                }
            }

            if (string.IsNullOrWhiteSpace(sourceRef) || (IsContentUri(sourceRef) && loadedBytes is null))
            {
                ErrorMessage = "The original save file is no longer available at its previous path. Use Replace to pick a new file.";
                return;
            }

            SaveAnalysisResult analysis = loadedBytes is not null
                ? _saveService.LoadSaveBytes(loadedBytes, sourceName ?? entry.StoredFileName, preferredGameId: entry.GameId)
                : _saveService.LoadSave(sourceRef, preferredGameId: entry.GameId);

            if (!TrainerMatches(entry, analysis.Snapshot.Trainer))
            {
                PromptOverwrite(entry, analysis, sourceRef, sourceName ?? entry.StoredFileName, loadedBytes, activeProfile.Name);
                return;
            }

            _profileAnalyses.TryGetValue(entry.GameId, out var previousAnalysis);
            if (loadedBytes is not null)
                _profileService.ImportSaveBytes(activeProfile.Id, sourceName ?? entry.StoredFileName, loadedBytes, analysis, originalFilePath: sourceRef, previousAnalysis: previousAnalysis);
            else
                _profileService.ImportSave(activeProfile.Id, sourceRef, analysis, previousAnalysis);

            _profileAnalyses[entry.GameId] = analysis;
            _diskUpdateCache[entry.GameId] = false;

            if (HasSave && string.Equals(Trainer?.GameId, entry.GameId, StringComparison.OrdinalIgnoreCase))
            {
                ApplyAnalysis(analysis);
                UpdateActiveSaveRefreshState();
            }

            RefreshProfilePresentation(checkDiskUpdates: !IsContentUri(sourceRef), rebuildLivingDex: true);
            StatusMessage = $"Refreshed {analysis.Snapshot.Trainer.GameVersionName} from disk.";
            PromptPendingCloudUpload(entry.GameId, analysis.Snapshot.Trainer.GameVersionName, activeProfile.Name);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public async Task ReplaceGameFromFileAsync(string gameId)
    {
        if (_filePicker is null)
            return;

        try
        {
            var picked = await _filePicker.PickSaveFileAsync("Select Updated Pokémon Save File");
            if (picked is null)
                return;

            if (!string.IsNullOrWhiteSpace(picked.FilePath) && File.Exists(picked.FilePath))
                LoadSaveFileInternal(picked.FilePath, overwriteIfExists: true, preferredGameId: gameId);
            else
                LoadSaveBytes(picked.Bytes, picked.FileName, overwriteIfExists: true, preferredGameId: gameId);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public void RemoveProfileSave(string gameId)
    {
        try
        {
            ErrorMessage = null;
            var activeProfile = _profileService.ActiveProfile;
            string removedTitle = _profileService.FindSave(activeProfile.Id, gameId)?.GameVersionName ?? gameId;

            _profileService.RemoveSave(activeProfile.Id, gameId);
            _profileAnalyses.Remove(gameId);
            _diskUpdateCache.Remove(gameId);
            RefreshSaveWatchers();

            if (HasSave && string.Equals(Trainer?.GameId, gameId, StringComparison.OrdinalIgnoreCase))
            {
                CloseSave();
                RefreshProfilePresentation(rebuildLivingDex: true, checkDiskUpdates: false);
            }
            else
            {
                RefreshProfilePresentation(rebuildLivingDex: true, checkDiskUpdates: false);
            }

            StatusMessage = $"Removed {removedTitle} from {activeProfile.Name}.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    internal void ApplyAnalysis(SaveAnalysisResult analysis)
    {
        _currentAnalysis = analysis;
        Trainer = analysis.Snapshot.Trainer;

        var official = analysis.Report.OfficialTier;
        var absolute = analysis.Report.AbsoluteTier;
        EarnedStarCount = official.EarnedStarCount;
        MaxStarCount = Math.Max(1, official.TrainerCardStars.Count > 0 ? official.TrainerCardStars.Count : Trainer.MaxTrainerCardStars);
        TrainerCardColorLabel = FormatTrainerCardColorLabel(EarnedStarCount, MaxStarCount);
        OfficialModeTooltip = $"Official 100% — {official.TierSubtitle}";
        AbsoluteModeTooltip = $"Absolute 100% — {absolute.TierSubtitle}";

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
        DualScreen.SelectedDexEntry = analysis.Snapshot.Pokedex.Entries.FirstOrDefault();
        ApplyActiveTier();
        HasSave = true;
        SaveLoaded?.Invoke(this, EventArgs.Empty);
    }

    public static string FormatTrainerCardColorLabel(int earnedStars, int maxStars) => maxStars switch
    {
        3 => earnedStars switch
        {
            <= 0 => "Normal Card",
            1 => "Bronze Card",
            2 => "Silver Card",
            _ => "Gold Card",
        },
        4 => earnedStars switch
        {
            <= 0 => "Normal Card",
            1 => "Bronze Card",
            2 => "Copper Card",
            3 => "Silver Card",
            _ => "Gold Card",
        },
        _ => earnedStars switch
        {
            <= 0 => "Normal Card",
            1 => "Blue Card",
            2 => "Bronze Card",
            3 => "Silver Card",
            4 => "Gold Card",
            _ => "Black Card",
        },
    };

    partial void OnIsAbsoluteModeChanged(bool value)
    {
        ApplyActiveTier();
        RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: false);
    }

    private void ApplyActiveTier()
    {
        if (_currentAnalysis is null)
            return;

        string? previousCategoryId = DualScreen.SelectedMilestoneCategory?.CategoryId;

        var tier = IsAbsoluteMode
            ? _currentAnalysis.Report.AbsoluteTier
            : _currentAnalysis.Report.OfficialTier;

        ActiveTier = tier;
        Overview.Update(_currentAnalysis.Snapshot, tier);
        Milestones.Update(tier);

        DualScreen.SelectedMilestoneCategory = Milestones.Categories.FirstOrDefault(c => c.CategoryId == previousCategoryId)
            ?? Milestones.Categories.FirstOrDefault();
    }

    private void ReloadActiveProfileAnalyses()
    {
        _profileAnalyses.Clear();
        _diskUpdateCache.Clear();
        _discoveredFolderFiles.Clear();
        var activeProfile = _profileService.ActiveProfile;

        foreach (var entry in activeProfile.Saves)
        {
            string storedPath = _profileService.GetStoredSavePath(activeProfile.Id, entry);
            if (!File.Exists(storedPath))
                continue;

            try
            {
                var analysis = _saveService.LoadSave(storedPath, preferredGameId: entry.GameId);
                _profileAnalyses[entry.GameId] = analysis;

                double off = analysis.Report.OfficialTier.CompletionPercent;
                double abs = analysis.Report.AbsoluteTier.CompletionPercent;
                if (Math.Abs(entry.OfficialPercent - off) > 0.01 || Math.Abs(entry.AbsolutePercent - abs) > 0.01)
                    _profileService.UpdateCachedProgress(activeProfile.Id, entry.GameId, off, abs);
            }
            catch
            {
                // Skip unreadable stored save so one corrupt file doesn't block the whole profile.
            }
        }

        RefreshSaveWatchers();
        RefreshProfilePresentation(rebuildLivingDex: true, checkDiskUpdates: true);
    }

    private void RefreshProfilePresentation(bool rebuildLivingDex = true, bool checkDiskUpdates = true)
    {
        var activeProfile = _profileService.ActiveProfile;
        ActiveProfileName = activeProfile.Name;

        var snapshots = new List<SaveSnapshot>(_profileAnalyses.Count);
        var cards = new List<ProfileGameCardItem>(activeProfile.Saves.Count);
        int totalMinutes = 0;

        foreach (var entry in activeProfile.Saves)
        {
            _profileAnalyses.TryGetValue(entry.GameId, out var analysis);
            if (analysis is not null)
            {
                snapshots.Add(analysis.Snapshot);
                totalMinutes += analysis.Snapshot.Trainer.PlayedHours * 60 + analysis.Snapshot.Trainer.PlayedMinutes;
            }

            double officialPct = analysis?.Report.OfficialTier.CompletionPercent ?? entry.OfficialPercent;
            double absolutePct = analysis?.Report.AbsoluteTier.CompletionPercent ?? entry.AbsolutePercent;
            double activePct = IsAbsoluteMode ? absolutePct : officialPct;

            bool hasDirectFsFile = !string.IsNullOrWhiteSpace(entry.OriginalFilePath)
                && !IsContentUri(entry.OriginalFilePath)
                && File.Exists(entry.OriginalFilePath);
            bool hasDiscoveredFile = _discoveredFolderFiles.ContainsKey(entry.GameId);
            bool hasContentUri = IsContentUri(entry.OriginalFilePath);
            bool canRefresh = hasDirectFsFile || hasDiscoveredFile || hasContentUri;

            bool hasDiskUpdate;
            if (checkDiskUpdates && hasDirectFsFile)
            {
                hasDiskUpdate = _profileService.GetSaveState(activeProfile.Id, entry.GameId, entry.OriginalFilePath!) == ProfileSaveState.Differs;
                _diskUpdateCache[entry.GameId] = hasDiskUpdate;
            }
            else
            {
                hasDiskUpdate = canRefresh && _diskUpdateCache.TryGetValue(entry.GameId, out bool cached) && cached;
            }

            CloudSaveMetadata? remoteMeta = null;
            CloudSaveStatus cloudStatus = CloudSaveStatus.None;
            if (_cloudSyncService.IsSignedIn)
            {
                if (_lastCloudCheck is not null)
                {
                    _lastCloudCheck.RemoteByGameId.TryGetValue(entry.GameId, out remoteMeta);
                    cloudStatus = GoogleDriveSyncService.ClassifySaveStatus(entry, remoteMeta);
                }
                else
                {
                    cloudStatus = string.Equals(entry.Sha256, entry.LastSyncedSha256, StringComparison.OrdinalIgnoreCase)
                        ? CloudSaveStatus.InSync
                        : CloudSaveStatus.LocalAhead;
                }
            }

            string? cloudSummary = null;
            if (remoteMeta is not null && cloudStatus is CloudSaveStatus.CloudUpdateAvailable or CloudSaveStatus.Conflict)
            {
                var localTime = remoteMeta.UploadedAt.ToLocalTime();
                string when = localTime.Date == DateTimeOffset.Now.Date ? $"today {localTime:HH:mm}" : localTime.ToString("MMM d, HH:mm");
                string from = string.IsNullOrWhiteSpace(remoteMeta.UploadedFrom) ? "Google Drive" : remoteMeta.UploadedFrom;
                cloudSummary = $"Drive ({from}, {when}): {remoteMeta.TrainerName} #{remoteMeta.TrainerId:D5} · {remoteMeta.PlaytimeDisplay}";
            }

            string badges = analysis is not null
                ? $"{analysis.Snapshot.Trainer.TotalBadgeCount}/{analysis.Snapshot.Trainer.MaxBadgeCount}"
                : "—";
            string pokedex = analysis is not null
                ? $"{analysis.Snapshot.Pokedex.NationalCaught}/{analysis.Snapshot.Pokedex.MaxSpeciesId}"
                : "—";

            cards.Add(new ProfileGameCardItem
            {
                GameId = entry.GameId,
                GameVersionName = string.IsNullOrWhiteSpace(entry.GameVersionName) ? entry.GameId : entry.GameVersionName,
                Generation = entry.Generation,
                TrainerName = entry.TrainerName,
                TrainerId = entry.TrainerId,
                PlaytimeDisplay = entry.PlaytimeDisplay,
                OfficialPercent = officialPct,
                AbsolutePercent = absolutePct,
                ActivePercent = activePct,
                SecondaryPercentDisplay = IsAbsoluteMode
                    ? $"Official {officialPct:F1}%"
                    : $"Absolute {absolutePct:F1}%",
                BadgesDisplay = badges,
                PokedexDisplay = pokedex,
                UpdatedAt = entry.UpdatedAt,
                OriginalFilePath = entry.OriginalFilePath,
                CanRefreshFromDisk = canRefresh,
                HasDiskUpdateAvailable = hasDiskUpdate,
                IsCurrentlyOpen = HasSave && string.Equals(Trainer?.GameId, entry.GameId, StringComparison.OrdinalIgnoreCase),
                CloudStatus = cloudStatus,
                CanUploadToCloud = _cloudSyncService.IsSignedIn,
                CloudRemoteSummary = cloudSummary,
            });
        }

        var cloudOnlySaves = new List<CloudRemoteSaveItem>();
        if (_cloudSyncService.IsSignedIn && _lastCloudCheck is not null)
        {
            var localGameIds = activeProfile.Saves.Select(s => s.GameId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var remote in _lastCloudCheck.RemoteByGameId.Values.OrderBy(r => r.GameVersionName, StringComparer.OrdinalIgnoreCase))
            {
                if (localGameIds.Contains(remote.GameId))
                    continue;

                cloudOnlySaves.Add(new CloudRemoteSaveItem
                {
                    GameId = remote.GameId,
                    GameVersionName = string.IsNullOrWhiteSpace(remote.GameVersionName) ? remote.GameId : remote.GameVersionName,
                    TrainerName = remote.TrainerName,
                    TrainerId = remote.TrainerId,
                    PlaytimeDisplay = remote.PlaytimeDisplay,
                    UploadedAt = remote.UploadedAt,
                    UploadedFrom = remote.UploadedFrom,
                });
            }
        }

        if (rebuildLivingDex)
        {
            _cachedLivingDex = _livingDexService.BuildReport(snapshots);
            LivingDex.Load(_cachedLivingDex, activeProfile.Name);
            OriginDex.Load(_cachedLivingDex, activeProfile.Name);
        }
        else
        {
            LivingDex.UpdateProfileName(activeProfile.Name);
            OriginDex.UpdateProfileName(activeProfile.Name);
        }

        var history = activeProfile.Saves
            .SelectMany(e => (e.History ?? []).Select(h => new ProfileSaveHistoryItem(
                string.IsNullOrWhiteSpace(e.GameVersionName) ? e.GameId : e.GameVersionName,
                h.UploadedAt,
                h.Changes is { Count: > 0 } ? h.Changes : ["Save updated"])))
            .OrderByDescending(h => h.UploadedAt)
            .ToList();

        Profile.Update(_profileService.Profiles, activeProfile, cards, _cachedLivingDex, IsAbsoluteMode, totalMinutes, history, cloudOnlySaves);
        GlobalCompletionBadge = Profile.FormattedGlobalPercent;
    }

    private void UpdateActiveSaveRefreshState()
    {
        if (Trainer is null)
        {
            CanRefreshActiveSave = false;
            return;
        }

        var entry = _profileService.FindSave(_profileService.ActiveProfile.Id, Trainer.GameId);
        bool exists = entry is not null
            && ((!string.IsNullOrWhiteSpace(entry.OriginalFilePath) && (IsContentUri(entry.OriginalFilePath) || File.Exists(entry.OriginalFilePath)))
                || _discoveredFolderFiles.ContainsKey(Trainer.GameId));
        CanRefreshActiveSave = exists;
        RefreshActiveSaveTooltip = exists
            ? $"Reload latest save from {entry!.LocalFileName ?? entry.OriginalFilePath}"
            : "Original save path unavailable";
    }

    public void ScanForUpdates(bool silentIfNone = false)
    {
        RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: true);
        var updated = Profile.GameCards.Where(c => c.HasDiskUpdateAvailable).Select(c => c.GameVersionName).ToList();
        if (updated.Count > 0) StatusMessage = $"Updates available: {string.Join(", ", updated)}. Click Refresh to review.";
        else if (!silentIfNone) StatusMessage = "All saved games are up to date.";
    }

    public async Task ScanForUpdatesAsync(bool silentIfNone = false)
    {
        try
        {
            await ScanLocalFolderEntriesAsync();
            RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: true);

            var updated = Profile.GameCards.Where(c => c.HasDiskUpdateAvailable).Select(c => c.GameVersionName).ToList();
            if (updated.Count > 0) StatusMessage = $"Updates available: {string.Join(", ", updated)}. Click Refresh to review.";
            else if (!silentIfNone) StatusMessage = "All saved games are up to date.";
        }
        catch (Exception ex)
        {
            if (!silentIfNone)
                ErrorMessage = $"Failed to scan local save folder: {ex.Message}";
        }
    }

    public async Task PickLocalSaveFolderAsync()
    {
        try
        {
            ErrorMessage = null;
            var activeProfile = _profileService.ActiveProfile;
            var picked = await _localFolderStore.PickFolderAsync($"Select Save Folder for \"{activeProfile.Name}\"");
            if (picked is null)
                return;

            _profileService.SetProfileLocalFolder(activeProfile.Id, picked.FolderRef, picked.DisplayName);
            RefreshSaveWatchers();
            await ScanForUpdatesAsync(silentIfNone: true);
            StatusMessage = $"Linked save folder \"{picked.DisplayName}\" to {activeProfile.Name}.";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to select save folder: {ex.Message}";
        }
    }

    public void ClearLocalSaveFolder()
    {
        try
        {
            ErrorMessage = null;
            var activeProfile = _profileService.ActiveProfile;
            _profileService.SetProfileLocalFolder(activeProfile.Id, null, null);
            _discoveredFolderFiles.Clear();
            RefreshSaveWatchers();
            RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: true);
            StatusMessage = $"Unlinked local save folder from {activeProfile.Name}.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public void SaveCloudSettings(string clientId, string clientSecret)
    {
        _cloudSyncService.UpdateCredentials(clientId, clientSecret);
        RefreshCloudAccountPresentation();
        StatusMessage = "Saved Google Drive sync settings.";
    }

    public async Task SignInCloudAsync()
    {
        if (_googleAuthBroker is null) { ErrorMessage = "Google sign-in is not available on this platform."; return; }
        try
        {
            ErrorMessage = null;
            if (Profile.IsEditingCloudSettings || !string.IsNullOrWhiteSpace(Profile.CloudClientIdDraft))
            {
                _cloudSyncService.UpdateCredentials(Profile.CloudClientIdDraft, Profile.CloudClientSecretDraft);
                Profile.IsEditingCloudSettings = false;
            }
            if (!_cloudSyncService.HasClientId)
            {
                Profile.IsEditingCloudSettings = true;
                ErrorMessage = "Enter your Google OAuth Client ID first, then click Sign In.";
                return;
            }

            Profile.IsCloudBusy = true;
            Profile.CloudSyncStatusText = "Waiting for Google sign-in in browser...";
            string email = await _cloudSyncService.SignInAsync(_googleAuthBroker);
            RefreshCloudAccountPresentation($"Signed in as {email}");
            StatusMessage = $"Connected to Google Drive as {email}.";
            await CheckCloudUpdatesAsync(silentIfNone: false);
        }
        catch (OperationCanceledException) { RefreshCloudAccountPresentation("Sign-in cancelled"); }
        catch (Exception ex) { RefreshCloudAccountPresentation(); ErrorMessage = ex.Message; }
        finally { Profile.IsCloudBusy = false; }
    }

    public void SignOutCloud()
    {
        _cloudSyncService.SignOut();
        _lastCloudCheck = null;
        ClearPendingCloudUpload();
        RefreshCloudAccountPresentation();
        RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: false);
        StatusMessage = "Signed out of Google Drive.";
    }

    public async Task CheckCloudUpdatesAsync(bool silentIfNone = false)
    {
        if (!_cloudSyncService.IsSignedIn)
        {
            if (!silentIfNone) ErrorMessage = "Sign in to Google Drive first to check for cloud updates.";
            return;
        }
        try
        {
            ErrorMessage = null;
            Profile.IsCloudBusy = true;
            var activeProfile = _profileService.ActiveProfile;
            var result = await _cloudSyncService.CheckProfileUpdatesAsync(activeProfile);
            if (!string.Equals(_profileService.ActiveProfile.Id, activeProfile.Id, StringComparison.Ordinal)) return;

            _lastCloudCheck = result;
            RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: false);
            RefreshCloudAccountPresentation($"Checked {result.CheckedAt.ToLocalTime():HH:mm} · PokeLog/{result.CloudFolderName}");
            if (Profile.CloudUpdatesCount > 0) StatusMessage = Profile.CloudUpdatesBannerText;
            else if (!silentIfNone) StatusMessage = $"Google Drive is up to date for {activeProfile.Name}.";
        }
        catch (Exception ex)
        {
            RefreshCloudAccountPresentation("Sync check failed");
            if (!silentIfNone) ErrorMessage = $"Google Drive sync check failed: {ex.Message}";
        }
        finally { Profile.IsCloudBusy = false; }
    }

    public async Task UploadGameToCloudAsync(string gameId)
    {
        if (!_cloudSyncService.IsSignedIn) { ErrorMessage = "Sign in to Google Drive before uploading saves."; return; }
        try
        {
            ErrorMessage = null;
            var activeProfile = _profileService.ActiveProfile;
            var entry = _profileService.FindSave(activeProfile.Id, gameId);
            if (entry is null) return;
            string storedPath = _profileService.GetStoredSavePath(activeProfile.Id, entry);
            if (!File.Exists(storedPath)) { ErrorMessage = $"Stored save for {entry.GameVersionName} is missing."; return; }

            Profile.IsCloudBusy = true;
            var uploaded = await _cloudSyncService.UploadSaveAsync(activeProfile, entry, PokemonSaveService.ReadAllBytesShared(storedPath));
            _profileService.MarkSaveSynced(activeProfile.Id, entry.GameId, uploaded.Sha256, uploaded.UploadedAt);
            UpdateCachedRemoteEntry(activeProfile.Name, uploaded);
            if (string.Equals(_pendingCloudUploadGameId, gameId, StringComparison.OrdinalIgnoreCase)) ClearPendingCloudUpload();

            RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: false);
            RefreshCloudAccountPresentation($"Uploaded {entry.GameVersionName} · {uploaded.UploadedAt.ToLocalTime():HH:mm}");
            StatusMessage = $"Uploaded {entry.GameVersionName} to Google Drive (PokeLog/{activeProfile.Name}).";
        }
        catch (Exception ex) { ErrorMessage = $"Google Drive upload failed: {ex.Message}"; }
        finally { Profile.IsCloudBusy = false; }
    }

    public async Task DownloadGameFromCloudAsync(string gameId)
    {
        if (!_cloudSyncService.IsSignedIn) { ErrorMessage = "Sign in to Google Drive first."; return; }
        try
        {
            ErrorMessage = null;
            Profile.IsCloudBusy = true;
            var activeProfile = _profileService.ActiveProfile;
            if (_lastCloudCheck is null || !_lastCloudCheck.RemoteByGameId.TryGetValue(gameId, out var remote))
            {
                _lastCloudCheck = await _cloudSyncService.CheckProfileUpdatesAsync(activeProfile);
                if (!_lastCloudCheck.RemoteByGameId.TryGetValue(gameId, out remote))
                {
                    ErrorMessage = $"No Google Drive save found for {gameId} in PokeLog/{activeProfile.Name}.";
                    return;
                }
            }

            byte[] saveBytes = await _cloudSyncService.DownloadSaveAsync(remote);
            var existing = _profileService.FindSave(activeProfile.Id, remote.GameId);
            string preferredFileName = existing?.LocalFileName ?? remote.OriginalFileName ?? remote.FileName;
            // Parse and validate before overwriting any local file on disk.
            var analysis = _saveService.LoadSaveBytes(saveBytes, preferredFileName, preferredGameId: remote.GameId);

            LocalSaveWriteResult? writeResult = null;
            bool hasTarget = !string.IsNullOrWhiteSpace(activeProfile.LocalSaveFolder)
                || (existing is not null && !string.IsNullOrWhiteSpace(existing.OriginalFilePath) && (IsContentUri(existing.OriginalFilePath) || File.Exists(existing.OriginalFilePath)));
            if (hasTarget)
                writeResult = await _localFolderStore.WriteWithBackupAsync(activeProfile.LocalSaveFolder, existing?.OriginalFilePath, preferredFileName, saveBytes);

            _profileAnalyses.TryGetValue(remote.GameId, out var previousAnalysis);
            string importedFileName = writeResult?.WrittenFileName ?? preferredFileName;
            string? importedFileRef = writeResult?.WrittenFileRef ?? existing?.OriginalFilePath;
            var updated = _profileService.ImportSaveBytes(activeProfile.Id, importedFileName, saveBytes, analysis, importedFileRef, previousAnalysis);
            _profileService.MarkSaveSynced(activeProfile.Id, updated.GameId, updated.Sha256, DateTimeOffset.UtcNow, importedFileRef, importedFileName);

            _profileAnalyses[updated.GameId] = analysis;
            _diskUpdateCache[updated.GameId] = false;
            _discoveredFolderFiles.Remove(updated.GameId);
            if (HasSave && string.Equals(Trainer?.GameId, updated.GameId, StringComparison.OrdinalIgnoreCase))
            {
                ApplyAnalysis(analysis);
                UpdateActiveSaveRefreshState();
            }

            RefreshSaveWatchers();
            RefreshProfilePresentation(checkDiskUpdates: false, rebuildLivingDex: true);
            string gameName = analysis.Snapshot.Trainer.GameVersionName;
            RefreshCloudAccountPresentation($"Downloaded {gameName} · {DateTimeOffset.Now:HH:mm}");
            StatusMessage = writeResult?.BackupFileName is not null
                ? $"Downloaded {gameName}. Previous file backed up to {ILocalSaveFolderStore.BackupSubfolderName}/{writeResult.BackupFileName}."
                : writeResult is not null
                    ? $"Downloaded {gameName} to {writeResult.WrittenFileName}."
                    : $"Downloaded {gameName} to {activeProfile.Name}. Set a local save folder to also write saves to your emulator folder.";
        }
        catch (Exception ex) { ErrorMessage = $"Google Drive download failed: {ex.Message}"; }
        finally { Profile.IsCloudBusy = false; }
    }

    public async Task DownloadAllCloudUpdatesAsync()
    {
        if (!_cloudSyncService.IsSignedIn) return;
        if (_lastCloudCheck is null) await CheckCloudUpdatesAsync(silentIfNone: true);
        foreach (string gameId in Profile.GameCards.Where(c => c.HasCloudUpdateAvailable).Select(c => c.GameId)
            .Concat(Profile.CloudOnlySaves.Select(r => r.GameId)).Distinct(StringComparer.OrdinalIgnoreCase).ToList())
        {
            await DownloadGameFromCloudAsync(gameId);
            if (HasError) break;
        }
    }

    private void TriggerAutomaticChecks()
    {
        if (_cloudSyncService.IsSignedIn) _ = CheckCloudUpdatesAsync(silentIfNone: true);
        if (!string.IsNullOrWhiteSpace(_profileService.ActiveProfile.LocalSaveFolder)) _ = ScanForUpdatesAsync(silentIfNone: true);
    }

    private async Task ScanLocalFolderEntriesAsync()
    {
        var activeProfile = _profileService.ActiveProfile;
        _discoveredFolderFiles.Clear();
        foreach (var entry in activeProfile.Saves.Where(e => IsContentUri(e.OriginalFilePath)))
        {
            byte[]? bytes = await _localFolderStore.ReadFileAsync(entry.OriginalFilePath!);
            if (bytes is not null) _diskUpdateCache[entry.GameId] = _profileService.GetSaveState(activeProfile.Id, entry.GameId, bytes) == ProfileSaveState.Differs;
        }
        if (string.IsNullOrWhiteSpace(activeProfile.LocalSaveFolder)) return;

        var files = await _localFolderStore.ListSaveFilesAsync(activeProfile.LocalSaveFolder);
        foreach (var entry in activeProfile.Saves)
        {
            var match = files.FirstOrDefault(f => string.Equals(f.FileRef, entry.OriginalFilePath, StringComparison.OrdinalIgnoreCase))
                ?? files.FirstOrDefault(f => !string.IsNullOrWhiteSpace(entry.LocalFileName) && string.Equals(f.FileName, entry.LocalFileName, StringComparison.OrdinalIgnoreCase))
                ?? files.FirstOrDefault(f => string.Equals(f.FileName, entry.StoredFileName, StringComparison.OrdinalIgnoreCase));
            if (match is null) continue;
            _discoveredFolderFiles[entry.GameId] = match;
            byte[]? bytes = await _localFolderStore.ReadFileAsync(match.FileRef);
            if (bytes is not null) _diskUpdateCache[entry.GameId] = _profileService.GetSaveState(activeProfile.Id, entry.GameId, bytes) == ProfileSaveState.Differs;
        }
    }

    private void RefreshCloudAccountPresentation(string? statusOverride = null)
    {
        string status = statusOverride ?? (_cloudSyncService.IsSignedIn
            ? $"Connected · PokeLog/{_profileService.ActiveProfile.Name}"
            : _cloudSyncService.HasClientId ? "Sign in with Google to sync saves across devices" : "Configure your Google OAuth Client ID to enable Drive sync");
        Profile.UpdateCloudAccountState(_cloudSyncService.IsSignedIn, _cloudSyncService.AccountEmail, _cloudSyncService.Config.ClientId, _cloudSyncService.Config.ClientSecret, status);
    }

    private void UpdateCachedRemoteEntry(string cloudFolderName, CloudSaveMetadata uploaded)
    {
        var remote = _lastCloudCheck is not null ? new Dictionary<string, CloudSaveMetadata>(_lastCloudCheck.RemoteByGameId, StringComparer.OrdinalIgnoreCase) : new(StringComparer.OrdinalIgnoreCase);
        var status = _lastCloudCheck is not null ? new Dictionary<string, CloudSaveStatus>(_lastCloudCheck.StatusByGameId, StringComparer.OrdinalIgnoreCase) : new(StringComparer.OrdinalIgnoreCase);
        remote[uploaded.GameId] = uploaded;
        status[uploaded.GameId] = CloudSaveStatus.InSync;
        _lastCloudCheck = new CloudProfileCheckResult(cloudFolderName, DateTimeOffset.UtcNow, status, remote);
    }

    private void PromptPendingCloudUpload(string gameId, string gameVersionName, string profileName)
    {
        if (!_cloudSyncService.IsSignedIn)
            return;

        _pendingCloudUploadGameId = gameId;
        PendingCloudUploadMessage = $"Updated {gameVersionName} in {profileName}. Also upload to Google Drive?";
        HasPendingCloudUpload = true;
    }

    private void ClearPendingCloudUpload()
    {
        HasPendingCloudUpload = false;
        PendingCloudUploadMessage = string.Empty;
        _pendingCloudUploadGameId = null;
    }

    private void PromptOverwrite(ProfileSaveEntry? existing, SaveAnalysisResult analysis, string? path, string fileName, byte[]? rawBytes, string profileName)
    {
        var t = analysis.Snapshot.Trainer;
        _pendingOverwritePath = path; _pendingOverwriteFileName = fileName; _pendingOverwriteBytes = rawBytes; _pendingOverwriteAnalysis = analysis;
        PendingOverwriteMessage = existing is not null && !TrainerMatches(existing, t)
            ? $"Trainer mismatch for {t.GameVersionName}: stored {existing.TrainerName} #{existing.TrainerId:D5}, new {t.Name} #{t.TrainerId:D5}. Overwrite {profileName} with this save?"
            : $"{t.GameVersionName} is already saved in {profileName} (updated {existing?.UpdatedAt.ToString("MMM d, HH:mm") ?? "earlier"}). Overwrite it with this save?";
        HasPendingOverwrite = true;
    }

    private static bool TrainerMatches(ProfileSaveEntry e, TrainerProfile t) =>
        e.TrainerId == t.TrainerId && string.Equals(e.TrainerName, t.Name, StringComparison.Ordinal);

    private static bool IsContentUri(string? path) =>
        !string.IsNullOrWhiteSpace(path) && path.StartsWith("content://", StringComparison.OrdinalIgnoreCase);

    private void RefreshSaveWatchers()
    {
        StopSaveWatchers();
        var activeProfile = _profileService.ActiveProfile;
        _watchedFilePaths = activeProfile.Saves
            .Select(s => s.OriginalFilePath)
            .Where(p => !string.IsNullOrWhiteSpace(p) && !IsContentUri(p))
            .Select(p => Path.GetFullPath(p!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var dirs = _watchedFilePaths
            .Select(Path.GetDirectoryName)
            .Where(d => !string.IsNullOrWhiteSpace(d) && Directory.Exists(d))
            .Select(d => d!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(activeProfile.LocalSaveFolder)
            && !IsContentUri(activeProfile.LocalSaveFolder)
            && Directory.Exists(activeProfile.LocalSaveFolder))
        {
            dirs.Add(Path.GetFullPath(activeProfile.LocalSaveFolder));
        }

        foreach (string dir in dirs)
        {
            try
            {
                var w = new FileSystemWatcher(dir) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size, EnableRaisingEvents = true };
                w.Changed += (_, e) => OnWatchedPathChanged(e.FullPath);
                w.Created += (_, e) => OnWatchedPathChanged(e.FullPath);
                w.Renamed += (_, e) => OnWatchedPathChanged(e.FullPath);
                _saveWatchers.Add(w);
            }
            catch { /* Ignore inaccessible folders; manual Scan still works. */ }
        }
    }

    private void OnWatchedPathChanged(string fullPath)
    {
        bool isTrackedFile = _watchedFilePaths.Contains(fullPath);
        if (!isTrackedFile)
        {
            string? folder = _profileService.ActiveProfile.LocalSaveFolder;
            bool inProfileFolder = !string.IsNullOrWhiteSpace(folder)
                && !IsContentUri(folder)
                && string.Equals(Path.GetDirectoryName(fullPath), Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase)
                && FileSystemSaveFolderStore.IsSupportedSaveFile(fullPath);
            if (!inProfileFolder)
                return;
        }

        _scanDebounceCts?.Cancel(); _scanDebounceCts?.Dispose();
        var cts = _scanDebounceCts = new CancellationTokenSource();
        _ = Task.Delay(750, cts.Token).ContinueWith(t =>
        {
            if (t.IsCanceled) return;
            if (_uiContext is not null) _uiContext.Post(_ => _ = ScanForUpdatesAsync(silentIfNone: true), null);
            else _ = ScanForUpdatesAsync(silentIfNone: true);
        }, TaskScheduler.Default);
    }

    private void StopSaveWatchers()
    {
        _scanDebounceCts?.Cancel(); _scanDebounceCts?.Dispose(); _scanDebounceCts = null;
        foreach (var w in _saveWatchers) { w.EnableRaisingEvents = false; w.Dispose(); }
        _saveWatchers.Clear();
    }

    private void ClearPendingOverwrite()
    {
        HasPendingOverwrite = false;
        PendingOverwriteMessage = string.Empty;
        _pendingOverwritePath = null;
        _pendingOverwriteFileName = null;
        _pendingOverwriteBytes = null;
        _pendingOverwriteAnalysis = null;
    }

    public void Dispose()
    {
        StopSaveWatchers();
        if (_ownsCloudSyncService)
            _cloudSyncService.Dispose();
    }
}
