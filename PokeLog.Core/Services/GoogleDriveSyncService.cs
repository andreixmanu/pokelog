using System.IO;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using PokeLog.Models;

namespace PokeLog.Services;

/// <summary>Google Drive API v3 sync service using OAuth 2.0 + PKCE (<c>drive.file</c> scope).</summary>
public sealed class GoogleDriveSyncService : IDisposable
{
    public const string RootDriveFolderName = "PokeLog";
    public const string ManifestFileName = "manifest.json";
    public const string DriveFileScope = "https://www.googleapis.com/auth/drive.file";

    private const string AuthEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    private const string DriveApiBase = "https://www.googleapis.com/drive/v3";
    private const string DriveUploadBase = "https://www.googleapis.com/upload/drive/v3";
    private const string FolderMimeType = "application/vnd.google-apps.folder";
    private const int MaxManifestBytes = 2 * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _configPath;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private GoogleDriveConfig _config = new();

    public GoogleDriveSyncService(string? configDirectory = null, HttpClient? httpClient = null)
    {
        _configPath = Path.Combine(configDirectory ?? DefaultConfigDirectory, "cloud-sync.json");
        _ownsHttp = httpClient is null;
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        if (File.Exists(_configPath))
        {
            try { _config = JsonSerializer.Deserialize<GoogleDriveConfig>(File.ReadAllText(_configPath), JsonOptions) ?? new(); }
            catch (JsonException) { _config = new(); }
        }
    }

    public static string DefaultConfigDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PokeLog");

    public GoogleDriveConfig Config => _config;
    public bool IsSignedIn => _config.IsSignedIn;
    public bool HasClientId => !string.IsNullOrWhiteSpace(EffectiveClientId);
    public string? AccountEmail => _config.AccountEmail;

    public string EffectiveClientId => FirstNonEmpty(_config.ClientId, ReadMeta("GoogleDriveClientId"), Environment.GetEnvironmentVariable("POKELOG_GDRIVE_CLIENT_ID"));
    public string EffectiveClientSecret => FirstNonEmpty(_config.ClientSecret, ReadMeta("GoogleDriveClientSecret"), Environment.GetEnvironmentVariable("POKELOG_GDRIVE_CLIENT_SECRET"));

    public void UpdateCredentials(string clientId, string? clientSecret = null)
    {
        _config.ClientId = (clientId ?? string.Empty).Trim();
        if (clientSecret is not null) _config.ClientSecret = clientSecret.Trim();
        SaveConfig();
    }

    public async Task<string> SignInAsync(IGoogleAuthBroker authBroker, CancellationToken ct = default)
    {
        string clientId = EffectiveClientId;
        if (string.IsNullOrWhiteSpace(clientId))
            throw new InvalidOperationException("Enter your Google OAuth Client ID first in Google Drive Settings.");

        string verifier = B64Url(RandomNumberGenerator.GetBytes(32));
        string challenge = B64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        string state = B64Url(RandomNumberGenerator.GetBytes(16));

        var auth = await authBroker.AuthorizeAsync(redirect => new Uri(
            $"{AuthEndpoint}?client_id={Uri.EscapeDataString(clientId)}&redirect_uri={Uri.EscapeDataString(redirect)}" +
            $"&response_type=code&scope={Uri.EscapeDataString(DriveFileScope)}&code_challenge={Uri.EscapeDataString(challenge)}" +
            $"&code_challenge_method=S256&state={Uri.EscapeDataString(state)}&access_type=offline&prompt=consent"), ct).ConfigureAwait(false);

        if (!string.Equals(auth.State, state, StringComparison.Ordinal))
            throw new InvalidOperationException("Google sign-in state mismatch. Please try again.");

        var form = new Dictionary<string, string>
        {
            ["code"] = auth.Code,
            ["client_id"] = clientId,
            ["redirect_uri"] = auth.RedirectUri,
            ["code_verifier"] = verifier,
            ["grant_type"] = "authorization_code",
        };
        if (!string.IsNullOrWhiteSpace(EffectiveClientSecret)) form["client_secret"] = EffectiveClientSecret;

        var token = await PostTokenAsync(form, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(token.AccessToken)) throw new InvalidOperationException("Google did not return an access token.");
        _config.AccessToken = token.AccessToken;
        _config.AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, token.ExpiresIn));
        if (!string.IsNullOrWhiteSpace(token.RefreshToken)) _config.RefreshToken = token.RefreshToken;
        else if (string.IsNullOrWhiteSpace(_config.RefreshToken)) throw new InvalidOperationException("Google did not return a refresh token. Revoke PokéLog access and sign in again.");

        var about = await SendJsonAsync<DriveAboutResponse>(HttpMethod.Get, $"{DriveApiBase}/about?fields=user(emailAddress,displayName)", null, ct).ConfigureAwait(false);
        _config.AccountEmail = about?.User?.EmailAddress ?? about?.User?.DisplayName ?? "Google Drive";
        SaveConfig();
        return _config.AccountEmail;
    }

    public void SignOut()
    {
        _config.AccessToken = _config.RefreshToken = _config.AccountEmail = null;
        _config.AccessTokenExpiresAt = default;
        SaveConfig();
    }

    public async Task<CloudProfileCheckResult> CheckProfileUpdatesAsync(SaveProfile profile, CancellationToken ct = default)
    {
        EnsureSignedIn();
        string folderName = SanitizeDriveFolderName(profile.Name);
        string? rootId = await FindItemIdAsync(RootDriveFolderName, "root", isFolder: true, ct).ConfigureAwait(false);
        string? profileFolderId = rootId is null ? null : await FindItemIdAsync(folderName, rootId, isFolder: true, ct).ConfigureAwait(false);
        var (_, manifest) = profileFolderId is null ? (null, null) : await ReadManifestAsync(profileFolderId, ct).ConfigureAwait(false);

        var remoteByGame = (manifest?.Saves ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s.GameId) && !string.IsNullOrWhiteSpace(s.DriveFileId))
            .GroupBy(s => s.GameId.Trim().ToLowerInvariant(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);

        var localByGame = profile.Saves.ToDictionary(s => s.GameId, StringComparer.OrdinalIgnoreCase);
        var statusByGame = localByGame.Keys.Union(remoteByGame.Keys, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(id => id, id => ClassifySaveStatus(localByGame.GetValueOrDefault(id), remoteByGame.GetValueOrDefault(id)), StringComparer.OrdinalIgnoreCase);

        return new CloudProfileCheckResult(folderName, DateTimeOffset.UtcNow, statusByGame, remoteByGame);
    }

    public async Task<CloudSaveMetadata> UploadSaveAsync(SaveProfile profile, ProfileSaveEntry entry, byte[] saveBytes, CancellationToken ct = default)
    {
        EnsureSignedIn();
        if (saveBytes.Length is 0 or > PokemonSaveService.MaxSaveFileBytes)
            throw new InvalidOperationException($"Save size ({saveBytes.Length} bytes) is out of bounds.");

        string folderName = SanitizeDriveFolderName(profile.Name);
        string rootId = await FindItemIdAsync(RootDriveFolderName, "root", isFolder: true, ct).ConfigureAwait(false)
            ?? await CreateFolderAsync(RootDriveFolderName, null, ct).ConfigureAwait(false);
        string profileFolderId = await FindItemIdAsync(folderName, rootId, isFolder: true, ct).ConfigureAwait(false)
            ?? await CreateFolderAsync(folderName, rootId, ct).ConfigureAwait(false);

        var (manifestFileId, manifest) = await ReadManifestAsync(profileFolderId, ct).ConfigureAwait(false);
        manifest ??= new CloudProfileManifest { ProfileName = profile.Name };
        string fileName = FileSystemSaveFolderStore.SanitizeSingleFileName(entry.StoredFileName);
        string? driveFileId = manifest.Saves.FirstOrDefault(s => string.Equals(s.GameId, entry.GameId, StringComparison.OrdinalIgnoreCase))?.DriveFileId
            ?? await FindItemIdAsync(fileName, profileFolderId, isFolder: false, ct).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(driveFileId))
        {
            try { driveFileId = await PatchMediaAsync(driveFileId, saveBytes, "application/octet-stream", ct).ConfigureAwait(false); }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound) { driveFileId = await CreateMultipartAsync(fileName, profileFolderId, saveBytes, "application/octet-stream", ct).ConfigureAwait(false); }
        }
        else
        {
            driveFileId = await CreateMultipartAsync(fileName, profileFolderId, saveBytes, "application/octet-stream", ct).ConfigureAwait(false);
        }

        var meta = new CloudSaveMetadata
        {
            GameId = entry.GameId.ToLowerInvariant(),
            GameVersionName = entry.GameVersionName,
            FileName = fileName,
            OriginalFileName = !string.IsNullOrWhiteSpace(entry.LocalFileName) ? entry.LocalFileName : fileName,
            DriveFileId = driveFileId,
            Sha256 = ProfileService.ComputeHash(saveBytes),
            TrainerName = entry.TrainerName,
            TrainerId = entry.TrainerId,
            PlaytimeDisplay = entry.PlaytimeDisplay,
            UploadedAt = DateTimeOffset.UtcNow,
            UploadedFrom = OperatingSystem.IsAndroid() ? "Android" : Environment.MachineName,
        };

        manifest.ProfileName = profile.Name;
        manifest.UpdatedAt = meta.UploadedAt;
        manifest.Saves.RemoveAll(s => string.Equals(s.GameId, meta.GameId, StringComparison.OrdinalIgnoreCase));
        manifest.Saves.Add(meta);

        byte[] manifestBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifest, JsonOptions));
        if (!string.IsNullOrWhiteSpace(manifestFileId))
            await PatchMediaAsync(manifestFileId, manifestBytes, "application/json", ct).ConfigureAwait(false);
        else
            await CreateMultipartAsync(ManifestFileName, profileFolderId, manifestBytes, "application/json", ct).ConfigureAwait(false);

        return meta;
    }

    public async Task<byte[]> DownloadSaveAsync(CloudSaveMetadata remote, CancellationToken ct = default)
    {
        EnsureSignedIn();
        if (string.IsNullOrWhiteSpace(remote.DriveFileId))
            throw new InvalidOperationException("Remote save entry is missing its Google Drive file ID.");

        byte[] bytes = await DownloadBytesAsync(remote.DriveFileId, PokemonSaveService.MaxSaveFileBytes, remote.FileName, ct).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(remote.Sha256) && !string.Equals(ProfileService.ComputeHash(bytes), remote.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Downloaded save '{remote.FileName}' failed integrity check (SHA-256 mismatch). Local files were not modified.");
        return bytes;
    }

    public static CloudSaveStatus ClassifySaveStatus(ProfileSaveEntry? local, CloudSaveMetadata? remote)
    {
        if (local is null && remote is null) return CloudSaveStatus.None;
        if (local is null) return CloudSaveStatus.CloudUpdateAvailable;
        if (remote is null) return CloudSaveStatus.LocalAhead;
        if (string.Equals(local.Sha256, remote.Sha256, StringComparison.OrdinalIgnoreCase)) return CloudSaveStatus.InSync;

        if (!string.IsNullOrWhiteSpace(local.LastSyncedSha256))
        {
            bool localChanged = !string.Equals(local.Sha256, local.LastSyncedSha256, StringComparison.OrdinalIgnoreCase);
            bool remoteChanged = !string.Equals(remote.Sha256, local.LastSyncedSha256, StringComparison.OrdinalIgnoreCase);
            if (remoteChanged && !localChanged) return CloudSaveStatus.CloudUpdateAvailable;
            if (localChanged && !remoteChanged) return CloudSaveStatus.LocalAhead;
            if (localChanged && remoteChanged) return CloudSaveStatus.Conflict;
        }

        return remote.UploadedAt > local.UpdatedAt ? CloudSaveStatus.CloudUpdateAvailable : CloudSaveStatus.LocalAhead;
    }

    private void EnsureSignedIn()
    {
        if (!IsSignedIn) throw new InvalidOperationException("Not signed in to Google Drive.");
    }

    private async Task<string> EnsureAccessTokenAsync(CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(_config.AccessToken) && _config.AccessTokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(2))
            return _config.AccessToken;

        await _tokenLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!string.IsNullOrWhiteSpace(_config.AccessToken) && _config.AccessTokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(2))
                return _config.AccessToken;
            if (string.IsNullOrWhiteSpace(_config.RefreshToken)) throw new InvalidOperationException("Google Drive session expired. Please sign in again.");
            if (string.IsNullOrWhiteSpace(EffectiveClientId)) throw new InvalidOperationException("Google OAuth Client ID is missing.");

            var form = new Dictionary<string, string> { ["refresh_token"] = _config.RefreshToken, ["client_id"] = EffectiveClientId, ["grant_type"] = "refresh_token" };
            if (!string.IsNullOrWhiteSpace(EffectiveClientSecret)) form["client_secret"] = EffectiveClientSecret;

            var token = await PostTokenAsync(form, ct).ConfigureAwait(false);
            _config.AccessToken = token.AccessToken ?? throw new InvalidOperationException("Failed to refresh Google Drive access token.");
            _config.AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, token.ExpiresIn));
            if (!string.IsNullOrWhiteSpace(token.RefreshToken)) _config.RefreshToken = token.RefreshToken;
            SaveConfig();
            return _config.AccessToken;
        }
        finally { _tokenLock.Release(); }
    }

    private async Task<OAuthTokenResponse> PostTokenAsync(Dictionary<string, string> fields, CancellationToken ct)
    {
        using var resp = await _http.PostAsync(TokenEndpoint, new FormUrlEncodedContent(fields), ct).ConfigureAwait(false);
        string body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"Google OAuth failed: {ExtractError(body) ?? $"HTTP {(int)resp.StatusCode}"}");
        return JsonSerializer.Deserialize<OAuthTokenResponse>(body, JsonOptions) ?? throw new InvalidOperationException("Google OAuth returned an empty response.");
    }

    private async Task<string?> FindItemIdAsync(string name, string parentId, bool isFolder, CancellationToken ct)
    {
        string mime = isFolder ? $" and mimeType = '{FolderMimeType}'" : string.Empty;
        string q = $"name = '{EscapeQ(name)}'{mime} and '{EscapeQ(parentId)}' in parents and trashed = false";
        var list = await SendJsonAsync<DriveFileList>(HttpMethod.Get, $"{DriveApiBase}/files?q={Uri.EscapeDataString(q)}&fields=files(id)&pageSize=1", null, ct).ConfigureAwait(false);
        return list?.Files?.FirstOrDefault()?.Id;
    }

    private async Task<string> CreateFolderAsync(string name, string? parentId, CancellationToken ct)
    {
        object payload = parentId is null ? new { name, mimeType = FolderMimeType } : new { name, mimeType = FolderMimeType, parents = new[] { parentId } };
        using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        var created = await SendJsonAsync<DriveFileItem>(HttpMethod.Post, $"{DriveApiBase}/files?fields=id", content, ct).ConfigureAwait(false);
        return created?.Id ?? throw new InvalidOperationException($"Google Drive did not return a folder ID for '{name}'.");
    }

    private async Task<(string? FileId, CloudProfileManifest? Manifest)> ReadManifestAsync(string profileFolderId, CancellationToken ct)
    {
        string? fileId = await FindItemIdAsync(ManifestFileName, profileFolderId, isFolder: false, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(fileId)) return (null, null);
        byte[] bytes = await DownloadBytesAsync(fileId, MaxManifestBytes, ManifestFileName, ct).ConfigureAwait(false);
        try { return (fileId, JsonSerializer.Deserialize<CloudProfileManifest>(bytes, JsonOptions)); }
        catch (JsonException) { return (fileId, new CloudProfileManifest()); }
    }

    private async Task<string> CreateMultipartAsync(string fileName, string parentId, byte[] data, string mediaType, CancellationToken ct)
    {
        string boundary = $"pokelog_{Guid.NewGuid():N}";
        using var ms = new MemoryStream();
        byte[] head = Encoding.UTF8.GetBytes($"--{boundary}\r\nContent-Type: application/json; charset=UTF-8\r\n\r\n{JsonSerializer.Serialize(new { name = fileName, parents = new[] { parentId } })}\r\n--{boundary}\r\nContent-Type: {mediaType}\r\n\r\n");
        byte[] tail = Encoding.ASCII.GetBytes($"\r\n--{boundary}--\r\n");
        ms.Write(head); ms.Write(data); ms.Write(tail);

        using var content = new ByteArrayContent(ms.ToArray());
        content.Headers.ContentType = MediaTypeHeaderValue.Parse($"multipart/related; boundary={boundary}");
        var created = await SendJsonAsync<DriveFileItem>(HttpMethod.Post, $"{DriveUploadBase}/files?uploadType=multipart&fields=id", content, ct).ConfigureAwait(false);
        return created?.Id ?? throw new InvalidOperationException($"Google Drive did not return a file ID for '{fileName}'.");
    }

    private async Task<string> PatchMediaAsync(string fileId, byte[] data, string mediaType, CancellationToken ct)
    {
        using var content = new ByteArrayContent(data);
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        var updated = await SendJsonAsync<DriveFileItem>(HttpMethod.Patch, $"{DriveUploadBase}/files/{Uri.EscapeDataString(fileId)}?uploadType=media&fields=id", content, ct).ConfigureAwait(false);
        return updated?.Id ?? fileId;
    }

    private async Task<byte[]> DownloadBytesAsync(string fileId, int maxBytes, string label, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{DriveApiBase}/files/{Uri.EscapeDataString(fileId)}?alt=media");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await EnsureAccessTokenAsync(ct).ConfigureAwait(false));
        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"Google Drive download failed for '{label}': {ExtractError(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false)) ?? resp.ReasonPhrase}", null, resp.StatusCode);
        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        return PokemonSaveService.ReadBoundedBytes(stream, maxBytes, label);
    }

    private async Task<T?> SendJsonAsync<T>(HttpMethod method, string url, HttpContent? content, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(method, url) { Content = content };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await EnsureAccessTokenAsync(ct).ConfigureAwait(false));
        using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        string body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"Google Drive API error ({(int)resp.StatusCode}): {ExtractError(body) ?? resp.ReasonPhrase}", null, resp.StatusCode);
        return string.IsNullOrWhiteSpace(body) ? default : JsonSerializer.Deserialize<T>(body, JsonOptions);
    }

    private void SaveConfig()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_configPath)!);
        string temp = $"{_configPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(_config, JsonOptions), Encoding.UTF8);
            if (!OperatingSystem.IsWindows()) { try { File.SetUnixFileMode(temp, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { } }
            File.Move(temp, _configPath, overwrite: true);
        }
        catch { try { File.Delete(temp); } catch { } throw; }
    }

    private static string SanitizeDriveFolderName(string? name)
    {
        string cleaned = (name ?? string.Empty).Trim().Replace('/', '_').Replace('\\', '_');
        return string.IsNullOrWhiteSpace(cleaned) ? ProfileService.DefaultProfileName : cleaned;
    }

    private static string EscapeQ(string v) => v.Replace("\\", "\\\\").Replace("'", "\\'");
    private static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static string FirstNonEmpty(params string?[] xs) => xs.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))?.Trim() ?? string.Empty;
    private static string? ReadMeta(string key) => typeof(GoogleDriveSyncService).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;

    private static string? ExtractError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error_description", out var d) && d.ValueKind == JsonValueKind.String) return d.GetString();
            if (doc.RootElement.TryGetProperty("error", out var e))
                return e.ValueKind == JsonValueKind.String ? e.GetString() : e.TryGetProperty("message", out var m) ? m.GetString() : null;
        }
        catch (JsonException) { }
        return null;
    }

    public void Dispose() { _tokenLock.Dispose(); if (_ownsHttp) _http.Dispose(); }

    private sealed class OAuthTokenResponse
    {
        [JsonPropertyName("access_token")] public string? AccessToken { get; set; }
        [JsonPropertyName("refresh_token")] public string? RefreshToken { get; set; }
        [JsonPropertyName("expires_in")] public int ExpiresIn { get; set; }
    }
    private sealed class DriveAboutResponse { [JsonPropertyName("user")] public DriveUser? User { get; set; } }
    private sealed class DriveUser { [JsonPropertyName("emailAddress")] public string? EmailAddress { get; set; } [JsonPropertyName("displayName")] public string? DisplayName { get; set; } }
    private sealed class DriveFileList { [JsonPropertyName("files")] public List<DriveFileItem>? Files { get; set; } }
    private sealed class DriveFileItem { [JsonPropertyName("id")] public string? Id { get; set; } }
}
