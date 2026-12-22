namespace PokeLog.Models;

public sealed class GoogleDriveConfig
{
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string? RefreshToken { get; set; }
    public string? AccessToken { get; set; }
    public DateTimeOffset AccessTokenExpiresAt { get; set; }
    public string? AccountEmail { get; set; }
    public bool IsSignedIn => !string.IsNullOrWhiteSpace(RefreshToken);
}

public sealed class CloudProfileManifest
{
    public string ProfileName { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<CloudSaveMetadata> Saves { get; set; } = [];
}

public sealed class CloudSaveMetadata
{
    public required string GameId { get; set; }
    public string GameVersionName { get; set; } = string.Empty;
    public required string FileName { get; set; }
    public string? OriginalFileName { get; set; }
    public string DriveFileId { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public string TrainerName { get; set; } = string.Empty;
    public ushort TrainerId { get; set; }
    public string PlaytimeDisplay { get; set; } = string.Empty;
    public DateTimeOffset UploadedAt { get; set; } = DateTimeOffset.UtcNow;
    public string UploadedFrom { get; set; } = string.Empty;
}

public enum CloudSaveStatus { None = 0, InSync = 1, CloudUpdateAvailable = 2, LocalAhead = 3, Conflict = 4 }

public sealed record CloudProfileCheckResult(
    string CloudFolderName,
    DateTimeOffset CheckedAt,
    IReadOnlyDictionary<string, CloudSaveStatus> StatusByGameId,
    IReadOnlyDictionary<string, CloudSaveMetadata> RemoteByGameId);
