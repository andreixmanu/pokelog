namespace PokeLog.Models;

/// <summary>
/// Root document persisted to <c>profiles.json</c>: every profile plus the currently active one.
/// </summary>
public sealed class ProfileStore
{
    public int SchemaVersion { get; set; } = 1;
    public string? ActiveProfileId { get; set; }
    public List<SaveProfile> Profiles { get; set; } = [];
}

/// <summary>
/// Named collection of game saves (at most one stored save per game).
/// </summary>
public sealed class SaveProfile
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public List<ProfileSaveEntry> Saves { get; set; } = [];

    /// <summary>Device-local emulator save folder (Windows path or Android SAF tree URI).</summary>
    public string? LocalSaveFolder { get; set; }
    public string? LocalSaveFolderDisplay { get; set; }

    public override string ToString() => Name;
}

/// <summary>
/// Metadata for a save stored inside a profile. The raw save bytes live next to
/// <c>profiles.json</c> in <c>&lt;profileId&gt;/&lt;StoredFileName&gt;</c>, so the save can be
/// re-analyzed at any time with the latest manifests.
/// </summary>
public sealed class ProfileSaveEntry
{
    public required string GameId { get; set; }
    public string GameVersionName { get; set; } = string.Empty;
    public int Generation { get; set; }
    public string TrainerName { get; set; } = string.Empty;
    public ushort TrainerId { get; set; }
    public string PlaytimeDisplay { get; set; } = string.Empty;

    public required string StoredFileName { get; set; }
    public string? OriginalFilePath { get; set; }
    public string? LocalFileName { get; set; }
    public string Sha256 { get; set; } = string.Empty;

    public DateTimeOffset ImportedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;

    public string? LastSyncedSha256 { get; set; }
    public DateTimeOffset? LastSyncedAt { get; set; }

    // Cached completion values (refreshed whenever the profile is analyzed).
    public double OfficialPercent { get; set; }
    public double AbsolutePercent { get; set; }

    public List<SaveHistoryEntry> History { get; set; } = [];
}

public sealed class SaveHistoryEntry
{
    public DateTimeOffset UploadedAt { get; set; } = DateTimeOffset.Now;
    public List<string> Changes { get; set; } = [];
}

/// <summary>
/// Relationship between the currently opened save and the active profile.
/// </summary>
public enum ProfileSaveState
{
    /// <summary>No save opened.</summary>
    None = 0,

    /// <summary>The active profile has no save for this game yet.</summary>
    NotInProfile = 1,

    /// <summary>The profile already stores this exact save.</summary>
    UpToDate = 2,

    /// <summary>The profile stores a different save for this game (older or from another file).</summary>
    Differs = 3,
}

/// <summary>
/// Manifest written as <c>profile.json</c> inside a portable <c>.pkl</c> backup archive.
/// </summary>
public sealed class ProfileBackupManifest
{
    public int SchemaVersion { get; set; } = 1;
    public DateTimeOffset ExportedAt { get; set; } = DateTimeOffset.UtcNow;
    public string AppVersion { get; set; } = string.Empty;
    public required SaveProfile Profile { get; set; }
}
