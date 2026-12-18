using System.IO;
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
    private const string StoreFileName = "profiles.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly string _rootDirectory;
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

    public IReadOnlyList<SaveProfile> Profiles => _store.Profiles;

    public SaveProfile ActiveProfile =>
        _store.Profiles.FirstOrDefault(p => p.Id == _store.ActiveProfileId)
        ?? _store.Profiles.FirstOrDefault()
        ?? EnsureDefaultProfile();

    /// <summary>
    /// Loads <c>profiles.json</c> (creating a default profile when none exists) and drops
    /// entries whose stored save copy has gone missing.
    /// </summary>
    public void Load()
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
        }

        if (_store.Profiles.Count == 0)
            EnsureDefaultProfile();

        if (_store.Profiles.All(p => p.Id != _store.ActiveProfileId))
            _store.ActiveProfileId = _store.Profiles[0].Id;

        Persist();
    }

    public SaveProfile CreateProfile(string name)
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

    public void RenameProfile(string profileId, string name)
    {
        var profile = GetProfile(profileId);
        profile.Name = NormalizeName(name, profile.Name);
        Persist();
    }

    /// <summary>
    /// Deletes a profile and its stored save copies. A default profile is recreated when the last one is removed.
    /// </summary>
    public void DeleteProfile(string profileId)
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

    public void SetActiveProfile(string profileId)
    {
        _ = GetProfile(profileId);
        if (_store.ActiveProfileId == profileId)
            return;

        _store.ActiveProfileId = profileId;
        Persist();
    }

    public ProfileSaveEntry? FindSave(string profileId, string gameId) =>
        GetProfile(profileId).Saves.FirstOrDefault(s => string.Equals(s.GameId, gameId, StringComparison.OrdinalIgnoreCase));

    public string GetStoredSavePath(string profileId, ProfileSaveEntry entry) =>
        Path.Combine(GetProfileDirectory(profileId), entry.StoredFileName);

    /// <summary>
    /// Compares a save file on disk with the copy stored in the profile for the same game.
    /// </summary>
    public ProfileSaveState GetSaveState(string profileId, string gameId, string sourcePath)
    {
        var entry = FindSave(profileId, gameId);
        if (entry is null)
            return ProfileSaveState.NotInProfile;

        if (!File.Exists(sourcePath))
            return ProfileSaveState.Differs;

        try
        {
            return GetSaveState(profileId, gameId, PokemonSaveService.ReadAllBytesShared(sourcePath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ProfileSaveState.UpToDate;
        }
    }

    /// <summary>
    /// Compares raw save bytes (e.g. from an Android SAF stream) with the stored profile copy.
    /// </summary>
    public ProfileSaveState GetSaveState(string profileId, string gameId, byte[] data)
    {
        var entry = FindSave(profileId, gameId);
        if (entry is null)
            return ProfileSaveState.NotInProfile;

        string hash = ComputeHash(data);
        return string.Equals(hash, entry.Sha256, StringComparison.OrdinalIgnoreCase)
            ? ProfileSaveState.UpToDate
            : ProfileSaveState.Differs;
    }

    /// <summary>
    /// Copies <paramref name="sourcePath"/> into the profile as the save for its game, replacing
    /// (updating) any save previously stored for that game.
    /// </summary>
    public ProfileSaveEntry ImportSave(string profileId, string sourcePath, SaveAnalysisResult analysis)
    {
        byte[] data = PokemonSaveService.ReadAllBytesShared(sourcePath);
        return ImportSaveBytes(profileId, Path.GetFileName(sourcePath), data, analysis, originalFilePath: sourcePath);
    }

    /// <summary>
    /// Stores raw save bytes into the profile (works on both desktop paths and Android SAF streams).
    /// </summary>
    public ProfileSaveEntry ImportSaveBytes(
        string profileId,
        string fileName,
        byte[] data,
        SaveAnalysisResult analysis,
        string? originalFilePath = null)
    {
        var profile = GetProfile(profileId);
        var trainer = analysis.Snapshot.Trainer;
        string gameId = trainer.GameId.ToLowerInvariant();

        string extension = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(extension))
            extension = ".sav";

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

        // Importing the stored copy itself (e.g. re-saving an opened profile save) must keep the original source.
        bool isStoredCopy = existing is not null
            && !string.IsNullOrWhiteSpace(originalFilePath)
            && string.Equals(Path.GetFullPath(originalFilePath), Path.GetFullPath(GetStoredSavePath(profileId, existing)), StringComparison.OrdinalIgnoreCase);

        var now = DateTimeOffset.Now;
        var entry = existing ?? new ProfileSaveEntry
        {
            GameId = gameId,
            StoredFileName = storedFileName,
            ImportedAt = now,
        };

        entry.StoredFileName = storedFileName;
        entry.GameVersionName = trainer.GameVersionName;
        entry.Generation = trainer.Generation;
        entry.TrainerName = trainer.Name;
        entry.TrainerId = trainer.TrainerId;
        entry.PlaytimeDisplay = trainer.PlaytimeDisplay;
        entry.OriginalFilePath = isStoredCopy
            ? existing!.OriginalFilePath
            : !string.IsNullOrWhiteSpace(originalFilePath) ? Path.GetFullPath(originalFilePath) : null;
        entry.Sha256 = ComputeHash(data);
        entry.UpdatedAt = now;
        entry.OfficialPercent = analysis.Report.OfficialTier.CompletionPercent;
        entry.AbsolutePercent = analysis.Report.AbsoluteTier.CompletionPercent;

        if (existing is null)
            profile.Saves.Add(entry);

        SortSaves(profile);
        Persist();
        return entry;
    }

    public void RemoveSave(string profileId, string gameId)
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

    /// <summary>
    /// Refreshes cached completion values without touching the stored save copy.
    /// </summary>
    public void UpdateCachedProgress(string profileId, string gameId, double officialPercent, double absolutePercent)
    {
        var entry = FindSave(profileId, gameId);
        if (entry is null)
            return;

        entry.OfficialPercent = officialPercent;
        entry.AbsolutePercent = absolutePercent;
        Persist();
    }

    public void Persist()
    {
        Directory.CreateDirectory(_rootDirectory);
        string json = JsonSerializer.Serialize(_store, JsonOptions);
        WriteAtomically(StorePath, System.Text.Encoding.UTF8.GetBytes(json));
    }

    public static string ComputeHash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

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
        string temp = path + ".tmp";
        File.WriteAllBytes(temp, data);
        File.Move(temp, path, overwrite: true);
    }

    private static bool IsSafePathSegment(string? segment) =>
        !string.IsNullOrWhiteSpace(segment)
        && segment is not "." and not ".."
        && !segment.Contains(Path.DirectorySeparatorChar)
        && !segment.Contains(Path.AltDirectorySeparatorChar)
        && !segment.Contains("..", StringComparison.Ordinal);
}
