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
    ShinyShowcase,
    BoxViewer,
    Overview,
    Pokedex,
    Milestones,
    Options,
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
    private readonly Dictionary<string, SaveAnalysisResult> _profileAnalyses = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, bool> _diskUpdateCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<FileSystemWatcher> _saveWatchers = [];
    private readonly SynchronizationContext? _uiContext = SynchronizationContext.Current;
    private readonly object _watcherLock = new();
    private HashSet<string> _watchedFilePaths = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _scanDebounceCts;
    private CancellationTokenSource? _scanCts;
    private bool _pickerInFlight;
    private volatile bool _disposed;
    private LivingDexReport _cachedLivingDex = LivingDexReport.Empty;

    private SaveAnalysisResult? _currentAnalysis;
    private string? _pendingOverwritePath;
    private string? _pendingOverwriteFileName;
    private byte[]? _pendingOverwriteBytes;
    private SaveAnalysisResult? _pendingOverwriteAnalysis;

    public ProfileViewModel Profile { get; } = new();
    public LivingDexViewModel LivingDex { get; } = new();
    public LivingDexViewModel OriginDex { get; } = new(isOriginDex: true);
    public ShinyShowcaseViewModel ShinyShowcase { get; } = new();
    public BoxViewerViewModel BoxViewer { get; } = new();
    public OverviewViewModel Overview { get; } = new();
    public PokedexViewModel Pokedex { get; } = new();
    public MilestonesViewModel Milestones { get; } = new();
    public OptionsViewModel Options { get; } = new();
    public DualScreenViewModel DualScreen { get; }

    public ObservableCollection<TrainerStarSlot> TrainerCardStarSlots { get; } = [];

    [ObservableProperty]
    private string _activeAccentHex = ThemeCatalog.DefaultHex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLandingState))]
    private bool _hasSave;

    public bool ShowLandingState => !HasSave;
    public SaveSnapshot? CurrentSnapshot => _currentAnalysis?.Snapshot;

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

    public MainViewModel(ISaveFilePicker? filePicker = null)
        : this(new PokemonSaveService(), new ProfileService(), new LivingDexService(), filePicker, dualScreen: null)
    {
    }

    public MainViewModel(
        PokemonSaveService saveService,
        ProfileService? profileService = null,
        LivingDexService? livingDexService = null,
        ISaveFilePicker? filePicker = null,
        DualScreenViewModel? dualScreen = null)
    {
        _saveService = saveService;
        _profileService = profileService ?? new ProfileService();
        _livingDexService = livingDexService ?? new LivingDexService();
        _filePicker = filePicker;
        DualScreen = dualScreen ?? new DualScreenViewModel();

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
        Profile.RefreshGameFromDiskAction = RefreshGameFromDisk;
        Profile.ReplaceGameFromFileAction = gameId => _ = ReplaceGameFromFileAsync(gameId);
        Profile.RemoveGameAction = RemoveProfileSave;
        Profile.OpenLivingDexAction = () => NavigationRequested?.Invoke(this, MainNavTarget.LivingDex);
        Profile.ScanForUpdatesAction = () => ScanForUpdates(silentIfNone: false);

        LivingDex.OpenSourceGameAction = OpenProfileSave;
        OriginDex.OpenSourceGameAction = OpenProfileSave;
        CatchGuideInfo Resolve(int speciesId, bool originOnly) =>
            _livingDexService.GetCatchGuide(speciesId, _profileService.ActiveProfile.Saves.Select(s => s.GameId).ToList(), originOnly);
        LivingDex.CatchGuideResolver = Resolve;
        OriginDex.CatchGuideResolver = Resolve;
        Milestones.CategoriesRebuilt += (_, _) =>
        {
            string? currentId = DualScreen.SelectedMilestoneCategory?.CategoryId;
            DualScreen.SelectedMilestoneCategory =
                Milestones.Categories.FirstOrDefault(c => c.CategoryId == currentId)
                ?? Milestones.Categories.FirstOrDefault();
        };

        Options.ThemeChangedAction = themeId =>
        {
            _profileService.SetAccentTheme(themeId);
            UpdateAccentTheme();
        };
    }

    private void InitializeProfiles()
    {
        try
        {
            _profileService.Load();
            Options.SetSelectedThemeSilent(_profileService.AccentTheme);
            UpdateAccentTheme();
            ReloadActiveProfileAnalyses();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to load profiles: {ex.Message}";
        }
    }

    private void UpdateAccentTheme()
    {
        ActiveAccentHex = ThemeCatalog.ResolveHexColor(_profileService.AccentTheme, Trainer?.GameId);
    }

    [RelayCommand]
    private async Task BrowseSaveFileAsync()
    {
        if (_filePicker is null || _pickerInFlight)
            return;

        _pickerInFlight = true;
        string targetProfileId = _profileService.ActiveProfile.Id;
        try
        {
            var picked = await _filePicker.PickSaveFileAsync("Open Pokémon Save File (Gen I–IX)");
            if (picked is null || !string.Equals(_profileService.ActiveProfile.Id, targetProfileId, StringComparison.Ordinal))
                return;

            if (!string.IsNullOrWhiteSpace(picked.FilePath) && File.Exists(picked.FilePath))
                LoadSaveFile(picked.FilePath);
            else
                LoadSaveBytes(picked.Bytes, picked.FileName, originalFilePath: picked.FilePath);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            _pickerInFlight = false;
        }
    }

    [RelayCommand]
    public void LoadSaveFile(string? filePath)
    {
        LoadSaveFileInternal(filePath, overwriteIfExists: false, preferredGameId: null);
    }

    public void LoadSaveBytes(
        byte[] data,
        string fileName,
        bool overwriteIfExists = false,
        string? preferredGameId = null,
        string? originalFilePath = null)
    {
        if (data is null || data.Length == 0)
            return;

        LoadAnalysisCore(
            load: () => _saveService.LoadSaveBytes(data, fileName, preferredGameId),
            fileName: fileName,
            rawBytes: data,
            originalFilePath: originalFilePath,
            overwriteIfExists: overwriteIfExists);
    }

    internal void LoadSaveFileInternal(string? filePath, bool overwriteIfExists, string? preferredGameId)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        if (!File.Exists(filePath))
        {
            ErrorMessage = $"The selected save file does not exist: {filePath}";
            return;
        }

        byte[] bytes;
        try
        {
            bytes = PokemonSaveService.ReadAllBytesShared(filePath);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            return;
        }

        LoadAnalysisCore(
            load: () => _saveService.LoadSaveBytes(bytes, filePath, preferredGameId),
            fileName: Path.GetFileName(filePath),
            rawBytes: bytes,
            originalFilePath: filePath,
            overwriteIfExists: overwriteIfExists,
            overwriteOnlyGameId: overwriteIfExists ? preferredGameId : null);
    }

    private void LoadAnalysisCore(
        Func<SaveAnalysisResult> load,
        string fileName,
        byte[]? rawBytes,
        string? originalFilePath,
        bool overwriteIfExists,
        string? overwriteOnlyGameId = null)
    {
        try
        {
            ErrorMessage = null;
            StatusMessage = null;
            ClearPendingOverwrite();

            var analysis = load();
            string gameId = analysis.Snapshot.Trainer.GameId;
            var activeProfile = _profileService.ActiveProfile;
            var state = rawBytes is not null
                ? _profileService.GetSaveState(activeProfile.Id, gameId, rawBytes)
                : _profileService.GetSaveState(activeProfile.Id, gameId, originalFilePath!);

            bool allowOverwrite = overwriteIfExists
                && (string.IsNullOrWhiteSpace(overwriteOnlyGameId)
                    || string.Equals(gameId, overwriteOnlyGameId, StringComparison.OrdinalIgnoreCase));

            bool profileChanged = false;
            if (state == ProfileSaveState.NotInProfile || (state == ProfileSaveState.Differs && allowOverwrite))
            {
                _profileAnalyses.TryGetValue(gameId, out var previousAnalysis);
                if (rawBytes is not null)
                    _profileService.ImportSaveBytes(activeProfile.Id, fileName, rawBytes, analysis, originalFilePath: originalFilePath, previousAnalysis: previousAnalysis);
                else
                    _profileService.ImportSave(activeProfile.Id, originalFilePath!, analysis, previousAnalysis);

                _profileAnalyses[gameId] = analysis;
                if (state != ProfileSaveState.NotInProfile)
                    StatusMessage = $"Updated {analysis.Snapshot.Trainer.GameVersionName} in {activeProfile.Name}.";
                RefreshSaveWatchers();
                profileChanged = true;
            }
            else if (state == ProfileSaveState.Differs)
            {
                var existing = _profileService.FindSave(activeProfile.Id, gameId);
                PromptOverwrite(existing, analysis, originalFilePath, fileName, rawBytes, activeProfile.Name);
            }

            ApplyAnalysis(analysis);
            UpdateActiveSaveRefreshState();
            RefreshProfilePresentation(rebuildLivingDex: profileChanged, checkDiskUpdates: profileChanged);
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
            if (_pendingOverwriteBytes is not null && _pendingOverwriteFileName is not null)
                _profileService.ImportSaveBytes(activeProfile.Id, _pendingOverwriteFileName, _pendingOverwriteBytes, _pendingOverwriteAnalysis, originalFilePath: _pendingOverwritePath, previousAnalysis: previousAnalysis);
            else if (_pendingOverwritePath is not null)
                _profileService.ImportSave(activeProfile.Id, _pendingOverwritePath, _pendingOverwriteAnalysis, previousAnalysis);
            else
                return;

            _profileAnalyses[gameId] = _pendingOverwriteAnalysis;

            string gameName = _pendingOverwriteAnalysis.Snapshot.Trainer.GameVersionName;
            var overwritten = _pendingOverwriteAnalysis;
            ClearPendingOverwrite();
            if (HasSave && string.Equals(Trainer?.GameId, gameId, StringComparison.OrdinalIgnoreCase))
                ApplyAnalysis(overwritten, navigateToOverview: false);
            UpdateActiveSaveRefreshState();
            RefreshSaveWatchers();
            RefreshProfilePresentation(checkDiskUpdates: true, rebuildLivingDex: true);
            StatusMessage = $"Updated {gameName} in {activeProfile.Name}.";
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
    private void RefreshActiveSaveFromDisk()
    {
        if (Trainer is null)
            return;

        RefreshGameFromDisk(Trainer.GameId);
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
        DualScreen.SelectedBoxItem = null;
        ErrorMessage = null;
        UpdateAccentTheme();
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

            _profileService.SetActiveProfile(profileId);
            ReloadActiveProfileAnalyses();

            if (HasSave && Trainer is not null && _profileAnalyses.TryGetValue(Trainer.GameId, out var matching))
            {
                ApplyAnalysis(matching, navigateToOverview: false);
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
            RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: false);
        }
    }

    public void CreateProfile(string name)
    {
        try
        {
            ErrorMessage = null;
            ClearPendingOverwrite();

            var created = _profileService.CreateProfile(name);
            ReloadActiveProfileAnalyses();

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
            string removedName = _profileService.ActiveProfile.Name;

            _profileService.DeleteProfile(_profileService.ActiveProfile.Id);
            ReloadActiveProfileAnalyses();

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
        if (_filePicker is null || _pickerInFlight)
            return;

        _pickerInFlight = true;
        var activeProfile = _profileService.ActiveProfile;
        string targetProfileId = activeProfile.Id;
        string targetProfileName = activeProfile.Name;
        string safeName = SanitizeFileName(targetProfileName);
        string suggested = $"{safeName}-{DateTime.Now:yyyy-MM-dd}{ProfileService.BackupFileExtension}";

        try
        {
            string? targetPath = await _filePicker.PickBackupSavePathAsync(
                suggested,
                $"Backup Profile \"{targetProfileName}\"");
            if (string.IsNullOrWhiteSpace(targetPath))
                return;

            var currentProfile = _profileService.Profiles.FirstOrDefault(p => p.Id == targetProfileId);
            if (currentProfile is null)
                return;

            ErrorMessage = null;
            _profileService.ExportProfileBackup(targetProfileId, targetPath);
            int count = currentProfile.Saves.Count;
            string savesLabel = count == 1 ? "1 save" : $"{count} saves";
            StatusMessage = $"Backed up \"{currentProfile.Name}\" ({savesLabel}) to {Path.GetFileName(targetPath)}.";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to back up profile: {ex.Message}";
        }
        finally
        {
            _pickerInFlight = false;
        }
    }

    public async Task BrowseProfileBackupAsync()
    {
        if (_filePicker is null || _pickerInFlight)
            return;

        _pickerInFlight = true;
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
        finally
        {
            _pickerInFlight = false;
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
        try
        {
            ErrorMessage = null;
            var activeProfile = _profileService.ActiveProfile;
            var entry = _profileService.FindSave(activeProfile.Id, gameId);
            if (entry is null || string.IsNullOrWhiteSpace(entry.OriginalFilePath))
            {
                ErrorMessage = "The original save file is no longer available at its previous path. Use Replace to pick a new file.";
                return;
            }

            SaveAnalysisResult analysis;
            if (IsContentUri(entry.OriginalFilePath))
            {
                var source = ReadSource(entry.OriginalFilePath);
                if (source is null || source.Bytes.Length == 0)
                {
                    ErrorMessage = "The original save file is no longer accessible. Use Update to pick it again.";
                    return;
                }

                analysis = _saveService.LoadSaveBytes(source.Bytes, source.FileName, preferredGameId: entry.GameId);
                if (!TrainerMatches(entry, analysis.Snapshot.Trainer))
                {
                    PromptOverwrite(entry, analysis, entry.OriginalFilePath, source.FileName, source.Bytes, activeProfile.Name);
                    return;
                }

                _profileAnalyses.TryGetValue(entry.GameId, out var previousAnalysis);
                _profileService.ImportSaveBytes(activeProfile.Id, source.FileName, source.Bytes, analysis, originalFilePath: entry.OriginalFilePath, previousAnalysis: previousAnalysis);
            }
            else
            {
                if (!File.Exists(entry.OriginalFilePath))
                {
                    ErrorMessage = "The original save file is no longer available at its previous path. Use Replace to pick a new file.";
                    return;
                }

                analysis = _saveService.LoadSave(entry.OriginalFilePath, preferredGameId: entry.GameId);
                if (!TrainerMatches(entry, analysis.Snapshot.Trainer))
                {
                    PromptOverwrite(entry, analysis, entry.OriginalFilePath, Path.GetFileName(entry.OriginalFilePath), null, activeProfile.Name);
                    return;
                }

                _profileAnalyses.TryGetValue(entry.GameId, out var previousAnalysis);
                _profileService.ImportSave(activeProfile.Id, entry.OriginalFilePath, analysis, previousAnalysis);
            }

            _profileAnalyses[entry.GameId] = analysis;

            if (HasSave && string.Equals(Trainer?.GameId, entry.GameId, StringComparison.OrdinalIgnoreCase))
            {
                ApplyAnalysis(analysis, navigateToOverview: false);
                UpdateActiveSaveRefreshState();
            }

            RefreshProfilePresentation(checkDiskUpdates: true, rebuildLivingDex: true);
            StatusMessage = $"Refreshed {analysis.Snapshot.Trainer.GameVersionName} from disk.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public async Task ReplaceGameFromFileAsync(string gameId)
    {
        if (_filePicker is null || _pickerInFlight)
            return;

        _pickerInFlight = true;
        string targetProfileId = _profileService.ActiveProfile.Id;
        try
        {
            var picked = await _filePicker.PickSaveFileAsync("Select Updated Pokémon Save File");
            if (picked is null || !string.Equals(_profileService.ActiveProfile.Id, targetProfileId, StringComparison.Ordinal))
                return;

            if (!string.IsNullOrWhiteSpace(picked.FilePath) && File.Exists(picked.FilePath))
                LoadSaveFileInternal(picked.FilePath, overwriteIfExists: true, preferredGameId: gameId);
            else
                LoadSaveBytes(picked.Bytes, picked.FileName, overwriteIfExists: true, preferredGameId: gameId, originalFilePath: picked.FilePath);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            _pickerInFlight = false;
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
            if (_pendingOverwriteAnalysis is not null && string.Equals(_pendingOverwriteAnalysis.Snapshot.Trainer.GameId, gameId, StringComparison.OrdinalIgnoreCase))
                ClearPendingOverwrite();
            RefreshSaveWatchers();

            if (HasSave && string.Equals(Trainer?.GameId, gameId, StringComparison.OrdinalIgnoreCase))
                CloseSave();

            RefreshProfilePresentation(rebuildLivingDex: true, checkDiskUpdates: false);
            StatusMessage = $"Removed {removedTitle} from {activeProfile.Name}.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    internal void ApplyAnalysis(SaveAnalysisResult analysis, bool navigateToOverview = true)
    {
        int? previousDexSpeciesId = string.Equals(Trainer?.GameId, analysis.Snapshot.Trainer.GameId, StringComparison.OrdinalIgnoreCase)
            ? DualScreen.SelectedDexEntry?.SpeciesId
            : null;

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
        DualScreen.SelectedDexEntry = previousDexSpeciesId is int prevId
            ? analysis.Snapshot.Pokedex.Entries.FirstOrDefault(e => e.SpeciesId == prevId) ?? analysis.Snapshot.Pokedex.Entries.FirstOrDefault()
            : analysis.Snapshot.Pokedex.Entries.FirstOrDefault();
        ApplyActiveTier();
        HasSave = true;
        UpdateAccentTheme();
        if (navigateToOverview)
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

        DualScreen.SelectedBoxItem = null;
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

            bool canRefresh = CanReadSource(entry.OriginalFilePath);
            bool hasDiskUpdate;
            if (checkDiskUpdates)
            {
                hasDiskUpdate = canRefresh && HasSourceDiffers(activeProfile.Id, entry.GameId, entry.OriginalFilePath!);
                _diskUpdateCache[entry.GameId] = hasDiskUpdate;
            }
            else
            {
                hasDiskUpdate = canRefresh && _diskUpdateCache.TryGetValue(entry.GameId, out bool cached) && cached;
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
            });
        }

        if (rebuildLivingDex)
        {
            _cachedLivingDex = _livingDexService.BuildReport(snapshots);
            LivingDex.Load(_cachedLivingDex, activeProfile.Name);
            OriginDex.Load(_cachedLivingDex, activeProfile.Name);
            ShinyShowcase.Load(snapshots);
            BoxViewer.Load(snapshots);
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

        Profile.Update(_profileService.Profiles, activeProfile, cards, _cachedLivingDex, IsAbsoluteMode, totalMinutes, history);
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
        bool exists = entry is not null && CanReadSource(entry.OriginalFilePath);
        CanRefreshActiveSave = exists;
        RefreshActiveSaveTooltip = exists
            ? $"Reload latest save from {entry!.OriginalFilePath}"
            : "Original save path unavailable";
    }

    private static bool IsContentUri(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && path.StartsWith("content://", StringComparison.OrdinalIgnoreCase);

    private bool CanReadSource(string? sourcePath) =>
        !string.IsNullOrWhiteSpace(sourcePath)
        && (_filePicker?.CanReadSourcePath(sourcePath) ?? (!IsContentUri(sourcePath) && File.Exists(sourcePath)));

    private PickedSaveFile? ReadSource(string sourcePath)
    {
        if (_filePicker is not null)
            return _filePicker.TryReadSourcePath(sourcePath);

        if (IsContentUri(sourcePath) || !File.Exists(sourcePath))
            return null;

        return new PickedSaveFile(
            Path.GetFileName(sourcePath),
            PokemonSaveService.ReadAllBytesShared(sourcePath),
            sourcePath);
    }

    private bool HasSourceDiffers(string profileId, string gameId, string sourcePath)
    {
        if (IsContentUri(sourcePath))
        {
            var source = ReadSource(sourcePath);
            return source is not null
                && source.Bytes.Length > 0
                && _profileService.GetSaveState(profileId, gameId, source.Bytes) == ProfileSaveState.Differs;
        }

        return _profileService.GetSaveState(profileId, gameId, sourcePath) == ProfileSaveState.Differs;
    }

    public void ScanForUpdates(bool silentIfNone = false)
    {
        if (_disposed) return;
        RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: true);
        var updated = Profile.GameCards.Where(c => c.HasDiskUpdateAvailable).Select(c => c.GameVersionName).ToList();
        if (updated.Count > 0) StatusMessage = $"Updates available: {string.Join(", ", updated)}. Click Refresh to review.";
        else if (!silentIfNone) StatusMessage = "All saved games are up to date.";
    }

    public async Task ScanForUpdatesAsync(bool silentIfNone = true)
    {
        if (_disposed) return;

        _scanCts?.Cancel();
        _scanCts?.Dispose();
        var cts = new CancellationTokenSource();
        _scanCts = cts;
        var ct = cts.Token;

        var activeProfile = _profileService.ActiveProfile;
        var targets = activeProfile.Saves
            .Where(e => !string.IsNullOrWhiteSpace(e.OriginalFilePath))
            .Select(e => (e.GameId, SourcePath: e.OriginalFilePath!))
            .ToList();

        if (targets.Count == 0)
            return;

        var results = await Task.Run(() =>
        {
            var dict = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (var (gameId, sourcePath) in targets)
            {
                if (_disposed || ct.IsCancellationRequested) break;
                dict[gameId] = CanReadSource(sourcePath) && HasSourceDiffers(activeProfile.Id, gameId, sourcePath);
            }
            return dict;
        }, ct);

        if (_disposed || ct.IsCancellationRequested)
            return;

        var currentProfile = _profileService.ActiveProfile;
        if (!string.Equals(currentProfile.Id, activeProfile.Id, StringComparison.Ordinal))
            return;

        var currentGames = currentProfile.Saves.Select(s => s.GameId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (gameId, differs) in results)
        {
            if (currentGames.Contains(gameId))
                _diskUpdateCache[gameId] = differs;
        }

        RefreshProfilePresentation(rebuildLivingDex: false, checkDiskUpdates: false);
        var updated = Profile.GameCards.Where(c => c.HasDiskUpdateAvailable).Select(c => c.GameVersionName).ToList();
        if (updated.Count > 0) StatusMessage = $"Updates available: {string.Join(", ", updated)}. Click Refresh to review.";
        else if (!silentIfNone) StatusMessage = "All saved games are up to date.";
    }

    private void PromptOverwrite(ProfileSaveEntry? existing, SaveAnalysisResult analysis, string? path, string fileName, byte[]? rawBytes, string profileName)
    {
        var t = analysis.Snapshot.Trainer;
        _pendingOverwritePath = path; _pendingOverwriteFileName = fileName; _pendingOverwriteBytes = rawBytes; _pendingOverwriteAnalysis = analysis;
        string updatedText = existing is not null ? existing.UpdatedAt.ToLocalTime().ToString("MMM d, HH:mm") : "earlier";
        PendingOverwriteMessage = existing is not null && !TrainerMatches(existing, t)
            ? $"Trainer mismatch for {t.GameVersionName}: stored {existing.TrainerName} #{existing.TrainerId:D5}, new {t.Name} #{t.TrainerId:D5}. Overwrite {profileName} with this save?"
            : $"{t.GameVersionName} is already saved in {profileName} (updated {updatedText}). Overwrite it with this save?";
        HasPendingOverwrite = true;
    }

    private static bool TrainerMatches(ProfileSaveEntry e, TrainerProfile t) =>
        e.TrainerId == t.TrainerId && string.Equals(e.TrainerName, t.Name, StringComparison.Ordinal);

    private void RefreshSaveWatchers()
    {
        StopSaveWatchers();
        if (_disposed)
            return;

        var watched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in _profileService.ActiveProfile.Saves)
        {
            if (string.IsNullOrWhiteSpace(s.OriginalFilePath) || IsContentUri(s.OriginalFilePath))
                continue;
            try { watched.Add(Path.GetFullPath(s.OriginalFilePath)); }
            catch { /* Ignore malformed source path so watchers and startup never crash. */ }
        }

        lock (_watcherLock)
            _watchedFilePaths = watched;

        foreach (string dir in watched.Select(Path.GetDirectoryName).Where(d => !string.IsNullOrWhiteSpace(d) && Directory.Exists(d)).Distinct(StringComparer.OrdinalIgnoreCase)!)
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
        if (_disposed)
            return;

        CancellationToken token;
        lock (_watcherLock)
        {
            if (_disposed || !_watchedFilePaths.Contains(fullPath)) return;
            _scanDebounceCts?.Cancel();
            _scanDebounceCts?.Dispose();
            _scanDebounceCts = new CancellationTokenSource();
            token = _scanDebounceCts.Token;
        }

        _ = Task.Delay(750, token).ContinueWith(t =>
        {
            if (t.IsCanceled || _disposed || _uiContext is null) return;
            _uiContext.Post(_ =>
            {
                if (!_disposed)
                    _ = ScanForUpdatesAsync(silentIfNone: true);
            }, null);
        }, TaskScheduler.Default);
    }

    private void StopSaveWatchers()
    {
        lock (_watcherLock)
        {
            _scanDebounceCts?.Cancel();
            _scanDebounceCts?.Dispose();
            _scanDebounceCts = null;
        }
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
        _disposed = true;
        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanCts = null;
        StopSaveWatchers();
        DualScreen.Dispose();
    }
}
