using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using PokeLog.Models;

namespace PokeLog.Services;

/// <summary>
/// Persists multi-save profiles under <c>%LocalAppData%\PokeLog\profiles</c>.
/// Each profile keeps at most one save per game: a byte-for-byte copy of the imported
/// <c>.sav</c> / <c>.dsv</c> file plus lightweight metadata in <c>profiles.json</c>.
/// Original save files are only ever read, never modified.
/// </summary>
public sealed class ProfileService
{
    public const string DefaultProfileName = "Profile 1";
    public const string BackupFileExtension = ".pkl";
    private const string StoreFileName = "profiles.json";
    private const string BackupManifestEntryName = "profile.json";
    private const string BackupSavesPrefix = "saves/";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly string _rootDirectory;
    private readonly object _gate = new();
    private ProfileStore _store = new();

    public ProfileService(string? rootDirectory = null)
    {
        _rootDirectory = rootDirectory ?? DefaultRootDirectory;
    }

    public static string DefaultRootDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PokeLog",
        "profiles");

    public string RootDirectory => _rootDirectory;

    public IReadOnlyList<SaveProfile> Profiles
    {
        get
        {
            lock (_gate)
                return _store.Profiles.ToList();
        }
    }

    public SaveProfile ActiveProfile
    {
        get
        {
            lock (_gate)
                return _store.Profiles.FirstOrDefault(p => p.Id == _store.ActiveProfileId)
                    ?? _store.Profiles.FirstOrDefault()
                    ?? EnsureDefaultProfile();
        }
    }

    public string AccentTheme
    {
        get
        {
            lock (_gate)
                return ThemeCatalog.NormalizeThemeId(_store.AccentTheme);
        }
    }

    public void SetAccentTheme(string? themeId)
    {
        lock (_gate)
        {
            string normalized = ThemeCatalog.NormalizeThemeId(themeId);
            if (string.Equals(_store.AccentTheme, normalized, StringComparison.OrdinalIgnoreCase))
                return;

            _store.AccentTheme = normalized;
            Persist();
        }
    }

    /// <summary>
    /// Loads <c>profiles.json</c> (creating a default profile when none exists) and drops
    /// entries whose stored save copy has gone missing.
    /// </summary>
    public void Load()
    {
        lock (_gate)
        {
            string path = StorePath;
            ProfileStore? loaded = null;

            if (File.Exists(path))
            {
                try
                {
                    loaded = JsonSerializer.Deserialize<ProfileStore>(File.ReadAllText(path), JsonOptions);
                }
                catch (JsonException)
                {
                    // Keep the unreadable file for manual recovery and start fresh.
                    File.Copy(path, path + ".corrupt", overwrite: true);
                }
            }

            _store = loaded ?? new ProfileStore();
            _store.Profiles ??= [];
            _store.Profiles.RemoveAll(p => p is null || !IsSafePathSegment(p.Id));

            foreach (var profile in _store.Profiles)
            {
                profile.Name = NormalizeName(profile.Name, DefaultProfileName);
                profile.Saves ??= [];
                profile.Saves.RemoveAll(s =>
                    s is null
                    || string.IsNullOrWhiteSpace(s.GameId)
                    || !IsSafePathSegment(s.StoredFileName)
                    || !File.Exists(GetStoredSavePath(profile.Id, s)));

                foreach (var save in profile.Saves)
                {
                    save.History ??= [];
                    save.History.RemoveAll(h => h is null);
                    foreach (var h in save.History)
                        h.Changes ??= [];
                }
            }

            if (_store.Profiles.Count == 0)
                EnsureDefaultProfile();

            if (_store.Profiles.All(p => p.Id != _store.ActiveProfileId))
                _store.ActiveProfileId = _store.Profiles[0].Id;

            Persist();
        }
    }

    public SaveProfile CreateProfile(string name)
    {
        lock (_gate)
        {
            var profile = new SaveProfile
            {
                Id = Guid.NewGuid().ToString("N")[..12],
                Name = NormalizeName(name, $"Profile {_store.Profiles.Count + 1}"),
                CreatedAt = DateTimeOffset.Now,
            };

            _store.Profiles.Add(profile);
            _store.ActiveProfileId = profile.Id;
            Persist();
            return profile;
        }
    }

    public void RenameProfile(string profileId, string name)
    {
        lock (_gate)
        {
            var profile = GetProfile(profileId);
            profile.Name = NormalizeName(name, profile.Name);
            Persist();
        }
    }

    /// <summary>
    /// Deletes a profile and its stored save copies. A default profile is recreated when the last one is removed.
    /// </summary>
    public void DeleteProfile(string profileId)
    {
        lock (_gate)
        {
            var profile = GetProfile(profileId);
            _store.Profiles.Remove(profile);

            if (IsSafePathSegment(profileId))
            {
                string rootFull = Path.GetFullPath(_rootDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                string dirFull = Path.GetFullPath(GetProfileDirectory(profileId));
                if (dirFull.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) && Directory.Exists(dirFull))
                    Directory.Delete(dirFull, recursive: true);
            }

            if (_store.Profiles.Count == 0)
                EnsureDefaultProfile();

            if (_store.ActiveProfileId == profileId)
                _store.ActiveProfileId = _store.Profiles[0].Id;

            Persist();
        }
    }

    public void SetActiveProfile(string profileId)
    {
        lock (_gate)
        {
            _ = GetProfile(profileId);
            if (_store.ActiveProfileId == profileId)
                return;

            _store.ActiveProfileId = profileId;
            Persist();
        }
    }

    public ProfileSaveEntry? FindSave(string profileId, string gameId)
    {
        lock (_gate)
            return GetProfile(profileId).Saves.FirstOrDefault(s => string.Equals(s.GameId, gameId, StringComparison.OrdinalIgnoreCase));
    }

    public string GetStoredSavePath(string profileId, ProfileSaveEntry entry) =>
        Path.Combine(GetProfileDirectory(profileId), entry.StoredFileName);

    /// <summary>
    /// Compares a save file on disk with the copy stored in the profile for the same game.
    /// </summary>
    public ProfileSaveState GetSaveState(string profileId, string gameId, string sourcePath)
    {
        ProfileSaveEntry? entry;
        lock (_gate)
            entry = FindSave(profileId, gameId);

        if (entry is null)
            return ProfileSaveState.NotInProfile;

        if (!File.Exists(sourcePath))
            return ProfileSaveState.Differs;

        try
        {
            return GetSaveState(profileId, gameId, PokemonSaveService.ReadAllBytesShared(sourcePath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return ProfileSaveState.Differs;
        }
    }

    /// <summary>
    /// Compares raw save bytes (e.g. from an Android SAF stream) with the stored profile copy.
    /// </summary>
    public ProfileSaveState GetSaveState(string profileId, string gameId, byte[] data)
    {
        string expectedHash;
        lock (_gate)
        {
            var entry = FindSave(profileId, gameId);
            if (entry is null)
                return ProfileSaveState.NotInProfile;
            expectedHash = entry.Sha256;
        }

        string hash = ComputeHash(data);
        return string.Equals(hash, expectedHash, StringComparison.OrdinalIgnoreCase)
            ? ProfileSaveState.UpToDate
            : ProfileSaveState.Differs;
    }

    /// <summary>
    /// Copies <paramref name="sourcePath"/> into the profile as the save for its game, replacing
    /// (updating) any save previously stored for that game.
    /// </summary>
    public ProfileSaveEntry ImportSave(
        string profileId,
        string sourcePath,
        SaveAnalysisResult analysis,
        SaveAnalysisResult? previousAnalysis = null)
    {
        byte[] data = PokemonSaveService.ReadAllBytesShared(sourcePath);
        return ImportSaveBytes(
            profileId,
            Path.GetFileName(sourcePath),
            data,
            analysis,
            originalFilePath: sourcePath,
            previousAnalysis: previousAnalysis);
    }

    /// <summary>
    /// Stores raw save bytes into the profile (works on both desktop paths and Android SAF streams).
    /// </summary>
    public ProfileSaveEntry ImportSaveBytes(
        string profileId,
        string fileName,
        byte[] data,
        SaveAnalysisResult analysis,
        string? originalFilePath = null,
        SaveAnalysisResult? previousAnalysis = null)
    {
        var profile = GetProfile(profileId);
        var trainer = analysis.Snapshot.Trainer;
        string gameId = trainer.GameId.ToLowerInvariant();

        string extension = Path.GetExtension((fileName ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(extension)
            || extension.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || !IsSafePathSegment(gameId + extension))
        {
            extension = ".sav";
        }

        string storedFileName = $"{gameId}{extension.ToLowerInvariant()}";
        string dir = GetProfileDirectory(profileId);
        Directory.CreateDirectory(dir);

        var existing = FindSave(profileId, gameId);
        string? oldPathToDelete = existing is not null
            && !string.Equals(existing.StoredFileName, storedFileName, StringComparison.OrdinalIgnoreCase)
            ? GetStoredSavePath(profileId, existing)
            : null;

        // Write the new copy atomically before removing any prior extension copy so a failed write cannot lose data.
        WriteAtomically(Path.Combine(dir, storedFileName), data);
        if (oldPathToDelete is not null && File.Exists(oldPathToDelete))
            File.Delete(oldPathToDelete);

        bool isContentUri = !string.IsNullOrWhiteSpace(originalFilePath)
            && originalFilePath.StartsWith("content://", StringComparison.OrdinalIgnoreCase);

        string? normalizedOriginalPath = null;
        if (!string.IsNullOrWhiteSpace(originalFilePath))
        {
            if (isContentUri)
            {
                normalizedOriginalPath = originalFilePath;
            }
            else
            {
                try { normalizedOriginalPath = Path.GetFullPath(originalFilePath); }
                catch { /* Ignore malformed source paths. */ }
            }
        }

        lock (_gate)
        {
            // Importing the stored copy itself (e.g. re-saving an opened profile save) must keep the original source.
            bool isStoredCopy = existing is not null
                && !isContentUri
                && normalizedOriginalPath is not null
                && string.Equals(normalizedOriginalPath, Path.GetFullPath(GetStoredSavePath(profileId, existing)), StringComparison.OrdinalIgnoreCase);

            var now = DateTimeOffset.Now;
            string newHash = ComputeHash(data);
            bool hashChanged = existing is null || !string.Equals(existing.Sha256, newHash, StringComparison.OrdinalIgnoreCase);

            var entry = existing ?? new ProfileSaveEntry
            {
                GameId = gameId,
                StoredFileName = storedFileName,
                ImportedAt = now,
            };

            entry.History ??= [];
            if (hashChanged)
                entry.History.Add(BuildHistoryEntry(analysis, previousAnalysis, existing, now));

            entry.StoredFileName = storedFileName;
            entry.GameVersionName = trainer.GameVersionName;
            entry.Generation = trainer.Generation;
            entry.TrainerName = trainer.Name;
            entry.TrainerId = trainer.TrainerId;
            entry.PlaytimeDisplay = trainer.PlaytimeDisplay;
            entry.OriginalFilePath = isStoredCopy ? existing!.OriginalFilePath : normalizedOriginalPath;
            entry.Sha256 = newHash;
            entry.UpdatedAt = now;
            entry.OfficialPercent = analysis.Report.OfficialTier.CompletionPercent;
            entry.AbsolutePercent = analysis.Report.AbsoluteTier.CompletionPercent;

            if (existing is null)
                profile.Saves.Add(entry);

            SortSaves(profile);
            Persist();
            return entry;
        }
    }

    public void RemoveSave(string profileId, string gameId)
    {
        lock (_gate)
        {
            var profile = GetProfile(profileId);
            var entry = FindSave(profileId, gameId);
            if (entry is null)
                return;

            string path = GetStoredSavePath(profileId, entry);
            if (File.Exists(path))
                File.Delete(path);

            profile.Saves.Remove(entry);
            Persist();
        }
    }

    /// <summary>
    /// Refreshes cached completion values without touching the stored save copy.
    /// </summary>
    public void UpdateCachedProgress(string profileId, string gameId, double officialPercent, double absolutePercent)
    {
        lock (_gate)
        {
            var entry = FindSave(profileId, gameId);
            if (entry is null)
                return;

            entry.OfficialPercent = officialPercent;
            entry.AbsolutePercent = absolutePercent;
            Persist();
        }
    }

    /// <summary>
    /// Exports a profile (metadata + all stored save copies) into a single portable <c>.pkl</c> archive.
    /// </summary>
    public void ExportProfileBackup(string profileId, string destinationPath)
    {
        if (string.IsNullOrWhiteSpace(destinationPath))
            throw new ArgumentException("Backup destination path cannot be empty.", nameof(destinationPath));

        var source = GetProfile(profileId);
        string fullDest = Path.GetFullPath(destinationPath);
        string? parentDir = Path.GetDirectoryName(fullDest);
        if (!string.IsNullOrWhiteSpace(parentDir))
            Directory.CreateDirectory(parentDir);

        var exportProfile = new SaveProfile
        {
            Id = source.Id,
            Name = source.Name,
            CreatedAt = source.CreatedAt,
            Saves = [],
        };

        var filesToPack = new List<(string EntryName, string SourcePath)>();
        foreach (var save in source.Saves)
        {
            string storedPath = GetStoredSavePath(profileId, save);
            if (!File.Exists(storedPath))
                continue;

            string safeFileName = Path.GetFileName(save.StoredFileName);
            if (string.IsNullOrWhiteSpace(safeFileName))
                continue;

            exportProfile.Saves.Add(new ProfileSaveEntry
            {
                GameId = save.GameId,
                GameVersionName = save.GameVersionName,
                Generation = save.Generation,
                TrainerName = save.TrainerName,
                TrainerId = save.TrainerId,
                PlaytimeDisplay = save.PlaytimeDisplay,
                StoredFileName = safeFileName,
                OriginalFilePath = save.OriginalFilePath,
                Sha256 = save.Sha256,
                ImportedAt = save.ImportedAt,
                UpdatedAt = save.UpdatedAt,
                OfficialPercent = save.OfficialPercent,
                AbsolutePercent = save.AbsolutePercent,
                History = CloneHistory(save.History),
            });

            filesToPack.Add((BackupSavesPrefix + safeFileName, storedPath));
        }

        var manifest = new ProfileBackupManifest
        {
            SchemaVersion = 1,
            ExportedAt = DateTimeOffset.UtcNow,
            AppVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? string.Empty,
            Profile = exportProfile,
        };

        string tempPath = $"{fullDest}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var manifestEntry = archive.CreateEntry(BackupManifestEntryName, CompressionLevel.Optimal);
                using (var entryStream = manifestEntry.Open())
                {
                    byte[] manifestBytes = System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifest, JsonOptions));
                    entryStream.Write(manifestBytes, 0, manifestBytes.Length);
                }

                foreach (var (entryName, sourcePath) in filesToPack)
                {
                    byte[] saveBytes = PokemonSaveService.ReadAllBytesShared(sourcePath);
                    var saveEntry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                    using var entryStream = saveEntry.Open();
                    entryStream.Write(saveBytes, 0, saveBytes.Length);
                }
            }

            File.Move(tempPath, fullDest, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); }
                catch { }
            }

            throw;
        }
    }

    private const int MaxBackupManifestBytes = 2 * 1024 * 1024;
    private const int MaxBackupSaveEntries = 64;

    /// <summary>
    /// Restores a profile from a portable <c>.pkl</c> backup archive as a new active profile.
    /// </summary>
    public SaveProfile ImportProfileBackup(string backupFilePath)
    {
        if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
            throw new FileNotFoundException("The selected profile backup file does not exist.", backupFilePath);

        using var fs = new FileStream(backupFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        ZipArchive archive;
        try
        {
            archive = new ZipArchive(fs, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException)
        {
            throw new InvalidDataException("The selected file is not a valid PokéLog profile backup (.pkl).");
        }

        using (archive)
        {
            var manifestEntry = archive.GetEntry(BackupManifestEntryName)
                ?? throw new InvalidDataException("This archive is not a valid PokéLog profile backup (missing profile.json).");

            ProfileBackupManifest? manifest;
            try
            {
                using var manifestStream = manifestEntry.Open();
                byte[] manifestBytes = PokemonSaveService.ReadBoundedBytes(manifestStream, MaxBackupManifestBytes, "profile manifest");
                manifest = JsonSerializer.Deserialize<ProfileBackupManifest>(manifestBytes, JsonOptions);
            }
            catch (JsonException)
            {
                throw new InvalidDataException("This profile backup contains a corrupted profile.json manifest.");
            }

            if (manifest?.Profile is null)
                throw new InvalidDataException("This profile backup does not contain valid profile data.");

            var sourceSaves = manifest.Profile.Saves ?? [];
            if (sourceSaves.Count > MaxBackupSaveEntries)
                throw new InvalidDataException($"This profile backup contains too many save entries ({sourceSaves.Count}).");

            string newId = Guid.NewGuid().ToString("N")[..12];
            string newDir = GetProfileDirectory(newId);
            string newDirFull = Path.GetFullPath(newDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string restoredName = MakeUniqueProfileName(NormalizeName(manifest.Profile.Name, $"Profile {_store.Profiles.Count + 1}"));

            var imported = new SaveProfile
            {
                Id = newId,
                Name = restoredName,
                CreatedAt = manifest.Profile.CreatedAt == default ? DateTimeOffset.Now : manifest.Profile.CreatedAt,
                Saves = [],
            };

            try
            {
                var seenGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var save in sourceSaves)
                {
                    if (save is null || string.IsNullOrWhiteSpace(save.GameId) || string.IsNullOrWhiteSpace(save.StoredFileName))
                        continue;

                    string normalizedGameId = save.GameId.Trim().ToLowerInvariant();
                    if (!seenGames.Add(normalizedGameId))
                        continue;

                    string safeFileName = Path.GetFileName(save.StoredFileName);
                    if (!IsSafePathSegment(safeFileName))
                        continue;

                    string targetPath = Path.GetFullPath(Path.Combine(newDir, safeFileName));
                    if (!targetPath.StartsWith(newDirFull, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var zipSaveEntry = archive.GetEntry(BackupSavesPrefix + safeFileName)
                        ?? archive.Entries.FirstOrDefault(e =>
                            string.Equals(e.FullName.Replace('\\', '/'), BackupSavesPrefix + safeFileName, StringComparison.OrdinalIgnoreCase));
                    if (zipSaveEntry is null)
                        continue;

                    byte[] bytes;
                    using (var zs = zipSaveEntry.Open())
                        bytes = PokemonSaveService.ReadBoundedBytes(zs, PokemonSaveService.MaxSaveFileBytes, $"backup save '{safeFileName}'");

                    Directory.CreateDirectory(newDir);
                    WriteAtomically(targetPath, bytes);

                    string? sanitizedOriginalPath = null;
                    if (!string.IsNullOrWhiteSpace(save.OriginalFilePath))
                    {
                        if (save.OriginalFilePath.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
                        {
                            sanitizedOriginalPath = save.OriginalFilePath;
                        }
                        else
                        {
                            try { sanitizedOriginalPath = Path.GetFullPath(save.OriginalFilePath); }
                            catch { /* Drop malformed source path from untrusted backup manifest. */ }
                        }
                    }

                    imported.Saves.Add(new ProfileSaveEntry
                    {
                        GameId = normalizedGameId,
                        GameVersionName = save.GameVersionName,
                        Generation = save.Generation,
                        TrainerName = save.TrainerName,
                        TrainerId = save.TrainerId,
                        PlaytimeDisplay = save.PlaytimeDisplay,
                        StoredFileName = safeFileName,
                        OriginalFilePath = sanitizedOriginalPath,
                        Sha256 = ComputeHash(bytes),
                        ImportedAt = save.ImportedAt == default ? DateTimeOffset.Now : save.ImportedAt,
                        UpdatedAt = save.UpdatedAt == default ? DateTimeOffset.Now : save.UpdatedAt,
                        OfficialPercent = save.OfficialPercent,
                        AbsolutePercent = save.AbsolutePercent,
                        History = CloneHistory(save.History),
                    });
                }

                SortSaves(imported);
                lock (_gate)
                {
                    imported.Name = MakeUniqueProfileName(imported.Name);
                    _store.Profiles.Add(imported);
                    _store.ActiveProfileId = imported.Id;
                    Persist();
                }
                return imported;
            }
            catch
            {
                if (Directory.Exists(newDir))
                {
                    try { Directory.Delete(newDir, recursive: true); }
                    catch { }
                }

                throw;
            }
        }
    }

    public void Persist()
    {
        lock (_gate)
        {
            Directory.CreateDirectory(_rootDirectory);
            string json = JsonSerializer.Serialize(_store, JsonOptions);
            WriteAtomically(StorePath, System.Text.Encoding.UTF8.GetBytes(json));
        }
    }

    public static string ComputeHash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

    private string MakeUniqueProfileName(string baseName)
    {
        if (_store.Profiles.All(p => !string.Equals(p.Name, baseName, StringComparison.OrdinalIgnoreCase)))
            return baseName;

        for (int suffix = 2; suffix < 1000; suffix++)
        {
            string suffixText = $" ({suffix})";
            int maxBaseLen = Math.Max(1, 40 - suffixText.Length);
            string trimmedBase = baseName.Length > maxBaseLen ? baseName[..maxBaseLen].TrimEnd() : baseName;
            string candidate = trimmedBase + suffixText;

            if (_store.Profiles.All(p => !string.Equals(p.Name, candidate, StringComparison.OrdinalIgnoreCase)))
                return candidate;
        }

        return NormalizeName($"{baseName} ({Guid.NewGuid().ToString("N")[..4]})", baseName);
    }

    private string StorePath => Path.Combine(_rootDirectory, StoreFileName);

    private string GetProfileDirectory(string profileId) => Path.Combine(_rootDirectory, profileId);

    private SaveProfile GetProfile(string profileId) =>
        _store.Profiles.FirstOrDefault(p => p.Id == profileId)
        ?? throw new KeyNotFoundException($"Profile '{profileId}' does not exist.");

    private SaveProfile EnsureDefaultProfile()
    {
        var profile = new SaveProfile
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            Name = DefaultProfileName,
            CreatedAt = DateTimeOffset.Now,
        };
        _store.Profiles.Add(profile);
        _store.ActiveProfileId ??= profile.Id;
        return profile;
    }

    private static void SortSaves(SaveProfile profile)
    {
        var order = PokemonSaveService.SupportedGameIds.ToList();
        profile.Saves.Sort((a, b) =>
        {
            int ia = order.IndexOf(a.GameId);
            int ib = order.IndexOf(b.GameId);
            return (ia < 0 ? int.MaxValue : ia).CompareTo(ib < 0 ? int.MaxValue : ib);
        });
    }

    private static string NormalizeName(string? name, string fallback)
    {
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            return fallback;
        return trimmed.Length > 40 ? trimmed[..40] : trimmed;
    }

    private static void WriteAtomically(string path, byte[] data)
    {
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temp, data);
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            if (File.Exists(temp))
            {
                try { File.Delete(temp); }
                catch { }
            }

            throw;
        }
    }

    private static List<SaveHistoryEntry> CloneHistory(List<SaveHistoryEntry>? history) =>
        history?.Where(h => h is not null).Select(h => new SaveHistoryEntry { UploadedAt = h.UploadedAt, Changes = [.. (h.Changes ?? [])] }).ToList() ?? [];

    private static SaveHistoryEntry BuildHistoryEntry(
        SaveAnalysisResult current,
        SaveAnalysisResult? previous,
        ProfileSaveEntry? previousMeta,
        DateTimeOffset uploadedAt)
    {
        var changes = new List<string>();
        var ct = current.Snapshot.Trainer;
        var cd = current.Snapshot.Pokedex;
        double cOff = current.Report.OfficialTier.CompletionPercent;
        double cAbs = current.Report.AbsoluteTier.CompletionPercent;

        if (previous is not null)
        {
            var pt = previous.Snapshot.Trainer;
            var pd = previous.Snapshot.Pokedex;
            int dMin = (ct.PlayedHours * 60 + ct.PlayedMinutes) - (pt.PlayedHours * 60 + pt.PlayedMinutes);
            if (dMin != 0)
                changes.Add($"Playtime {(dMin >= 0 ? "+" : "-")}{Math.Abs(dMin) / 60}h {Math.Abs(dMin) % 60:D2}m ({pt.PlaytimeDisplay} → {ct.PlaytimeDisplay})");

            double pOff = previous.Report.OfficialTier.CompletionPercent;
            double pAbs = previous.Report.AbsoluteTier.CompletionPercent;
            if (Math.Abs(cOff - pOff) >= 0.05) changes.Add($"Official 100% {(cOff >= pOff ? "+" : "")}{cOff - pOff:F1}% ({pOff:F1}% → {cOff:F1}%)");
            if (Math.Abs(cAbs - pAbs) >= 0.05) changes.Add($"Absolute 100% {(cAbs >= pAbs ? "+" : "")}{cAbs - pAbs:F1}% ({pAbs:F1}% → {cAbs:F1}%)");

            var pBadges = pt.Badges.Where(b => b.IsEarned).Select(b => b.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var gained = ct.Badges.Where(b => b.IsEarned && !pBadges.Contains(b.Name)).Select(b => b.Name).ToList();
            if (gained.Count > 0) changes.Add($"Badges +{gained.Count} ({pBadges.Count} → {ct.TotalBadgeCount}): {string.Join(", ", gained)}");

            var pCaught = pd.Entries.Where(e => e.IsCaught).Select(e => e.SpeciesId).ToHashSet();
            var newSpecies = cd.Entries.Where(e => e.IsCaught && !pCaught.Contains(e.SpeciesId)).Select(e => e.Name).ToList();
            int dCaught = cd.NationalCaught - pd.NationalCaught;
            if (dCaught != 0) changes.Add($"Pokédex {(dCaught > 0 ? "+" : "")}{dCaught} caught ({pd.NationalCaught} → {cd.NationalCaught})" + (newSpecies.Count > 0 ? $": {JoinMax(newSpecies, 6)}" : ""));
            if (cd.NationalSeen != pd.NationalSeen) changes.Add($"Pokédex {(cd.NationalSeen > pd.NationalSeen ? "+" : "")}{cd.NationalSeen - pd.NationalSeen} seen ({pd.NationalSeen} → {cd.NationalSeen})");

            long dMoney = (long)ct.Money - pt.Money;
            if (dMoney != 0) changes.Add($"Money {(dMoney > 0 ? "+" : "-")}₽{Math.Abs(dMoney):N0}");

            var pDone = DoneMilestones(previous.Report).Select(m => m.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var newDone = DoneMilestones(current.Report).Where(m => !pDone.Contains(m.Id)).Select(m => m.Title).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (newDone.Count > 0) changes.Add($"Milestones ({newDone.Count}): {JoinMax(newDone, 5)}");
        }
        else if (previousMeta is not null)
        {
            if (previousMeta.PlaytimeDisplay != ct.PlaytimeDisplay) changes.Add($"Playtime {previousMeta.PlaytimeDisplay} → {ct.PlaytimeDisplay}");
            if (Math.Abs(cOff - previousMeta.OfficialPercent) >= 0.05) changes.Add($"Official 100% {previousMeta.OfficialPercent:F1}% → {cOff:F1}%");
            if (Math.Abs(cAbs - previousMeta.AbsolutePercent) >= 0.05) changes.Add($"Absolute 100% {previousMeta.AbsolutePercent:F1}% → {cAbs:F1}%");
        }
        else
        {
            changes.Add($"Initial import — {ct.TotalBadgeCount}/{ct.MaxBadgeCount} badges, {cd.NationalCaught}/{cd.MaxSpeciesId} caught, {cOff:F1}% Official / {cAbs:F1}% Absolute");
        }

        if (changes.Count == 0)
            changes.Add("Save updated (no tracked stat changes)");

        return new SaveHistoryEntry { UploadedAt = uploadedAt, Changes = changes };
    }

    private static IEnumerable<(string Id, string Title)> DoneMilestones(CompletionReport report) =>
        new[] { report.OfficialTier, report.AbsoluteTier }
            .SelectMany(t => t.Categories)
            .SelectMany(c => c.Items)
            .Where(i => i.IsDone)
            .Select(i => (i.ItemId, i.Title));

    private static string JoinMax(List<string> items, int max) =>
        items.Count <= max ? string.Join(", ", items) : $"{string.Join(", ", items.Take(max))} +{items.Count - max} more";

    private static bool IsSafePathSegment(string? segment) =>
        !string.IsNullOrWhiteSpace(segment)
        && segment is not "." and not ".."
        && !segment.Contains(Path.DirectorySeparatorChar)
        && !segment.Contains(Path.AltDirectorySeparatorChar)
        && !segment.Contains("..", StringComparison.Ordinal);
}
