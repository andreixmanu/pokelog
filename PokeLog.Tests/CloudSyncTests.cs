using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using PKHeX.Core;
using PokeLog.Models;
using PokeLog.Services;
using PokeLog.ViewModels;
using Xunit;

namespace PokeLog.Tests;

public sealed class CloudSyncTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly PokemonSaveService _saveService = new();

    public CloudSyncTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"pokelog-cloud-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            try { Directory.Delete(_tempRoot, recursive: true); }
            catch { }
        }
    }

    [Fact]
    public async Task FileSystemSaveFolderStore_BacksUpBeforeOverwrite_PrunesToMax10_AndIsolatesProfileFolder()
    {
        var store = new FileSystemSaveFolderStore();
        string profileAFolder = Path.Combine(_tempRoot, "profileA");
        string profileBFolder = Path.Combine(_tempRoot, "profileB");
        Directory.CreateDirectory(profileAFolder);
        Directory.CreateDirectory(profileBFolder);

        string saveA = Path.Combine(profileAFolder, "heartgold.sav");
        string saveB = Path.Combine(profileBFolder, "heartgold.sav");
        byte[] initialA = CreateHeartGoldBytes("Ethan", badges: 0x01);
        byte[] initialB = CreateHeartGoldBytes("Lyra", badges: 0x03);
        File.WriteAllBytes(saveA, initialA);
        File.WriteAllBytes(saveB, initialB);

        // Passing a targetFileRef from Profile B while folderRef is Profile A MUST stay inside Profile A.
        byte[] updatedA = CreateHeartGoldBytes("Ethan", badges: 0x0F);
        var result = await store.WriteWithBackupAsync(profileAFolder, saveB, "heartgold.sav", updatedA);

        Assert.Equal(Path.GetFullPath(saveA), result.WrittenFileRef);
        Assert.NotNull(result.BackupFileName);
        Assert.Equal(updatedA, File.ReadAllBytes(saveA));
        Assert.Equal(initialB, File.ReadAllBytes(saveB)); // Profile B untouched!

        string backupDir = Path.Combine(profileAFolder, ILocalSaveFolderStore.BackupSubfolderName);
        string backupPath = Path.Combine(backupDir, result.BackupFileName!);
        Assert.True(File.Exists(backupPath));
        Assert.Equal(initialA, File.ReadAllBytes(backupPath));

        // Identical content must not create a redundant backup.
        var noOpResult = await store.WriteWithBackupAsync(profileAFolder, saveA, "heartgold.sav", updatedA);
        Assert.Null(noOpResult.BackupFileName);
        Assert.Single(Directory.GetFiles(backupDir));

        // 12 more distinct overwrites should prune backups to the configured maximum of 10.
        for (int i = 0; i < 12; i++)
        {
            byte[] next = CreateHeartGoldBytes("Ethan", badges: (byte)(0x10 + i), money: (uint)(1000 + i * 500));
            await store.WriteWithBackupAsync(profileAFolder, saveA, "heartgold.sav", next, maxBackupsPerGame: 10);
        }

        Assert.Equal(10, Directory.GetFiles(backupDir).Length);
    }

    [Fact]
    public async Task LoopbackOAuthServer_IgnoresFaviconAndCapturesCodeAndState()
    {
        using var server = new LoopbackOAuthServer();
        var waitTask = server.WaitForCallbackAsync("pokelog://oauth-done");

        using var client = new HttpClient();
        var faviconResp = await client.GetAsync($"{server.RedirectUri}favicon.ico");
        Assert.Equal(HttpStatusCode.NotFound, faviconResp.StatusCode);

        var cbResp = await client.GetAsync($"{server.RedirectUri}?code=test-auth-code&state=state-xyz");
        Assert.Equal(HttpStatusCode.OK, cbResp.StatusCode);
        string html = await cbResp.Content.ReadAsStringAsync();
        Assert.Contains("pokelog://oauth-done", html);

        var result = await waitTask;
        Assert.Equal("test-auth-code", result.Code);
        Assert.Equal("state-xyz", result.State);
        Assert.Equal(server.RedirectUri, result.RedirectUri);
    }

    [Fact]
    public async Task GoogleDriveSyncService_SignInUploadDownloadAndShaMismatchGuard()
    {
        var fakeDrive = new FakeGoogleDriveHandler();
        using var http = new HttpClient(fakeDrive);
        string configDir = Path.Combine(_tempRoot, "sync-cfg");

        using var sync = new GoogleDriveSyncService(configDir, http);
        sync.UpdateCredentials("test-client-id.apps.googleusercontent.com", "test-secret");

        var broker = new FakeAuthBroker();
        string email = await sync.SignInAsync(broker);
        Assert.Equal("trainer@example.com", email);
        Assert.True(sync.IsSignedIn);
        Assert.Contains("code_challenge_method=S256", broker.LastAuthUri!.Query);
        Assert.Contains("drive.file", broker.LastAuthUri.Query);

        // Reload config from disk to verify persistence across restarts.
        using var reloadedSync = new GoogleDriveSyncService(configDir, http);
        Assert.True(reloadedSync.IsSignedIn);
        Assert.Equal("trainer@example.com", reloadedSync.AccountEmail);

        // Upload HeartGold save into PokeLog/Profile 1/.
        var profile = new SaveProfile { Id = "p1", Name = "Profile 1" };
        byte[] hgBytes = CreateHeartGoldBytes("Ethan", badges: 0xFF);
        var entry = new ProfileSaveEntry
        {
            GameId = "heartgold",
            GameVersionName = "Pokémon HeartGold",
            StoredFileName = "heartgold.sav",
            LocalFileName = "Pokemon HeartGold.sav",
            TrainerName = "Ethan",
            TrainerId = 12345,
            PlaytimeDisplay = "45h 12m",
            Sha256 = ProfileService.ComputeHash(hgBytes),
        };
        profile.Saves.Add(entry);

        var uploaded = await reloadedSync.UploadSaveAsync(profile, entry, hgBytes);
        Assert.Equal("heartgold", uploaded.GameId);
        Assert.Equal(entry.Sha256, uploaded.Sha256);

        // Check returns InSync when hashes match.
        var check = await reloadedSync.CheckProfileUpdatesAsync(profile);
        Assert.Equal(CloudSaveStatus.InSync, check.StatusByGameId["heartgold"]);

        // Download succeeds and matches byte-for-byte.
        byte[] downloaded = await reloadedSync.DownloadSaveAsync(uploaded);
        Assert.Equal(hgBytes, downloaded);

        // Tampered remote bytes fail SHA-256 verification before touching any local file.
        fakeDrive.CorruptNextDownload = true;
        await Assert.ThrowsAsync<InvalidDataException>(() => reloadedSync.DownloadSaveAsync(uploaded));
    }

    [Fact]
    public void ClassifySaveStatus_DetectsInSyncCloudUpdateLocalAheadAndConflict()
    {
        var t0 = DateTimeOffset.UtcNow.AddHours(-2);
        var t1 = DateTimeOffset.UtcNow.AddHours(-1);

        var localSynced = new ProfileSaveEntry { GameId = "heartgold", StoredFileName = "heartgold.sav", Sha256 = "AAA", LastSyncedSha256 = "AAA", UpdatedAt = t0 };
        var remoteSame = new CloudSaveMetadata { GameId = "heartgold", FileName = "heartgold.sav", Sha256 = "AAA", UploadedAt = t0 };
        var remoteNew = new CloudSaveMetadata { GameId = "heartgold", FileName = "heartgold.sav", Sha256 = "BBB", UploadedAt = t1 };
        var localEdited = new ProfileSaveEntry { GameId = "heartgold", StoredFileName = "heartgold.sav", Sha256 = "CCC", LastSyncedSha256 = "AAA", UpdatedAt = t1 };

        Assert.Equal(CloudSaveStatus.InSync, GoogleDriveSyncService.ClassifySaveStatus(localSynced, remoteSame));
        Assert.Equal(CloudSaveStatus.CloudUpdateAvailable, GoogleDriveSyncService.ClassifySaveStatus(localSynced, remoteNew));
        Assert.Equal(CloudSaveStatus.LocalAhead, GoogleDriveSyncService.ClassifySaveStatus(localEdited, remoteSame));
        Assert.Equal(CloudSaveStatus.Conflict, GoogleDriveSyncService.ClassifySaveStatus(localEdited, remoteNew));
        Assert.Equal(CloudSaveStatus.CloudUpdateAvailable, GoogleDriveSyncService.ClassifySaveStatus(null, remoteNew));
        Assert.Equal(CloudSaveStatus.LocalAhead, GoogleDriveSyncService.ClassifySaveStatus(localSynced, null));
    }

    [Fact]
    public async Task EndToEnd_DesktopUpdatePromptsDriveUpload_AndAndroidDownloadsWithBackup()
    {
        var fakeDrive = new FakeGoogleDriveHandler();
        using var http = new HttpClient(fakeDrive);

        // --- DESKTOP SETUP ---
        string desktopRoot = Path.Combine(_tempRoot, "desktop");
        string desktopSaves = Path.Combine(desktopRoot, "emulator-saves");
        Directory.CreateDirectory(desktopSaves);
        var desktopProfiles = new ProfileService(Path.Combine(desktopRoot, "profiles"));
        using var desktopSync = new GoogleDriveSyncService(desktopRoot, http);
        desktopSync.UpdateCredentials("client-id", "secret");
        await desktopSync.SignInAsync(new FakeAuthBroker());

        using var desktopVm = new MainViewModel(
            _saveService,
            desktopProfiles,
            new LivingDexService(),
            filePicker: null,
            dualScreen: null,
            cloudSyncService: desktopSync,
            localFolderStore: new FileSystemSaveFolderStore(),
            googleAuthBroker: new FakeAuthBroker());

        // Desktop imports initial HeartGold v1 save from its emulator folder.
        string desktopHgPath = Path.Combine(desktopSaves, "Pokemon HeartGold.sav");
        byte[] hgV1 = CreateHeartGoldBytes("Ethan", badges: 0x01, money: 5000);
        File.WriteAllBytes(desktopHgPath, hgV1);
        desktopVm.LoadSaveFile(desktopHgPath);

        // Because Drive is connected, importing triggers the upload prompt; upload v1 first.
        Assert.True(desktopVm.HasPendingCloudUpload);
        await desktopVm.ConfirmPendingCloudUploadCommand.ExecuteAsync(null);
        Assert.False(desktopVm.HasPendingCloudUpload);

        // --- ANDROID SETUP (separate store + separate local save folder holding older v1) ---
        string androidRoot = Path.Combine(_tempRoot, "android");
        string androidSaves = Path.Combine(androidRoot, "retroarch-saves");
        Directory.CreateDirectory(androidSaves);
        string androidHgPath = Path.Combine(androidSaves, "Pokemon HeartGold.sav");
        File.WriteAllBytes(androidHgPath, hgV1);

        var androidProfiles = new ProfileService(Path.Combine(androidRoot, "profiles"));
        using var androidSync = new GoogleDriveSyncService(androidRoot, http);
        androidSync.UpdateCredentials("client-id", "secret");
        await androidSync.SignInAsync(new FakeAuthBroker());

        using var androidVm = new MainViewModel(
            _saveService,
            androidProfiles,
            new LivingDexService(),
            filePicker: null,
            dualScreen: null,
            cloudSyncService: androidSync,
            localFolderStore: new FileSystemSaveFolderStore(),
            googleAuthBroker: new FakeAuthBroker());

        // Link Android's Profile 1 to its local save folder and download v1 (cloud-only initially).
        androidProfiles.SetProfileLocalFolder(androidProfiles.ActiveProfile.Id, androidSaves, "retroarch-saves");
        await androidVm.CheckCloudUpdatesAsync();
        Assert.Single(androidVm.Profile.CloudOnlySaves);
        Assert.Equal(1, androidVm.Profile.CloudUpdatesCount);

        await androidVm.DownloadGameFromCloudAsync("heartgold");
        Assert.Empty(androidVm.Profile.CloudOnlySaves);
        Assert.Single(androidVm.Profile.GameCards);
        Assert.Equal(CloudSaveStatus.InSync, androidVm.Profile.GameCards[0].CloudStatus);

        // --- USER PLAYS ON DESKTOP AND SAVES PROGRESS (v2) ---
        byte[] hgV2 = CreateHeartGoldBytes("Ethan", badges: 0xFF, money: 99999);
        File.WriteAllBytes(desktopHgPath, hgV2);

        await desktopVm.ScanForUpdatesAsync();
        Assert.True(desktopVm.Profile.GameCards[0].HasDiskUpdateAvailable);

        // User refreshes in Desktop profile -> prompted "Also upload to Google Drive?".
        await desktopVm.RefreshGameFromDiskAsync("heartgold");
        Assert.True(desktopVm.HasPendingCloudUpload);
        Assert.Contains("Google Drive", desktopVm.PendingCloudUploadMessage);

        await desktopVm.ConfirmPendingCloudUploadCommand.ExecuteAsync(null);
        Assert.False(desktopVm.HasPendingCloudUpload);
        Assert.Equal(CloudSaveStatus.InSync, desktopVm.Profile.GameCards[0].CloudStatus);

        // --- USER OPENS ANDROID APP -> SEES DRIVE UPDATE -> DOWNLOADS WITH BACKUP ---
        await androidVm.CheckCloudUpdatesAsync();
        Assert.True(androidVm.Profile.HasCloudUpdates);
        Assert.Equal(CloudSaveStatus.CloudUpdateAvailable, androidVm.Profile.GameCards[0].CloudStatus);

        await androidVm.DownloadGameFromCloudAsync("heartgold");

        // Android's emulator save file is overwritten with v2 AND v1 was backed up into pokelog-backups/!
        Assert.Equal(hgV2, File.ReadAllBytes(androidHgPath));
        string androidBackupDir = Path.Combine(androidSaves, ILocalSaveFolderStore.BackupSubfolderName);
        Assert.True(Directory.Exists(androidBackupDir));
        string[] backups = Directory.GetFiles(androidBackupDir);
        Assert.Single(backups);
        Assert.Equal(hgV1, File.ReadAllBytes(backups[0]));
        Assert.Equal(CloudSaveStatus.InSync, androidVm.Profile.GameCards[0].CloudStatus);
        Assert.Equal(0, androidVm.Profile.CloudUpdatesCount);
    }

    private static byte[] CreateHeartGoldBytes(string trainerName, byte badges, uint money = 12345)
    {
        byte[] raw = new byte[SaveUtil.SIZE_G4RAW];
        WriteHgssFooter(raw, 0x00000, 0xF628, 0, 2);
        WriteHgssFooter(raw, 0x0F700, 0x12310, 1, 2);
        WriteHgssFooter(raw, 0x40000, 0xF628, 0, 1);
        WriteHgssFooter(raw, 0x4F700, 0x12310, 1, 1);

        var sav = new SAV4HGSS(raw)
        {
            OT = trainerName,
            TID16 = 12345,
            SID16 = 54321,
            Version = GameVersion.HG,
            Badges = badges,
            Money = money,
            PlayedHours = 12,
            PlayedMinutes = 34,
        };
        return sav.Write().ToArray();
    }

    private static void WriteHgssFooter(byte[] buf, int blockStart, int blockSize, ushort blockId, uint counter)
    {
        int footer = blockStart + blockSize - 0x10;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(footer + 0x00), counter);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(footer + 0x04), (uint)blockSize);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(footer + 0x08), SAV4.MAGIC_JAPAN_INTL);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(footer + 0x0C), blockId);
        ushort crc = Checksums.CRC16_CCITT(buf.AsSpan(blockStart, blockSize - 0x10));
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(footer + 0x0E), crc);
    }

    private sealed class FakeAuthBroker : IGoogleAuthBroker
    {
        public Uri? LastAuthUri { get; private set; }

        public Task<GoogleAuthCodeResult> AuthorizeAsync(Func<string, Uri> buildAuthorizationUri, CancellationToken ct = default)
        {
            string redirect = "http://127.0.0.1:54321/";
            LastAuthUri = buildAuthorizationUri(redirect);

            string state = LastAuthUri.Query.TrimStart('?')
                .Split('&')
                .Select(p => p.Split('='))
                .First(kv => kv[0] == "state")[1];

            return Task.FromResult(new GoogleAuthCodeResult("fake-code", Uri.UnescapeDataString(state), redirect));
        }
    }

    /// <summary>
    /// In-memory Google OAuth2 + Drive API v3 HTTP handler for deterministic offline tests.
    /// </summary>
    private sealed class FakeGoogleDriveHandler : HttpMessageHandler
    {
        private sealed class StoredDriveItem
        {
            public required string Id { get; init; }
            public required string Name { get; set; }
            public required string MimeType { get; set; }
            public required string ParentId { get; set; }
            public byte[] Content { get; set; } = [];
        }

        private readonly Dictionary<string, StoredDriveItem> _items = new(StringComparer.Ordinal);
        private int _nextId = 1;

        public bool CorruptNextDownload { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.AbsoluteUri;

            if (url.StartsWith("https://oauth2.googleapis.com/token", StringComparison.OrdinalIgnoreCase))
            {
                return JsonResponse(new
                {
                    access_token = "fake-access-token",
                    refresh_token = "fake-refresh-token",
                    expires_in = 3600,
                });
            }

            if (url.StartsWith("https://www.googleapis.com/drive/v3/about", StringComparison.OrdinalIgnoreCase))
            {
                return JsonResponse(new { user = new { emailAddress = "trainer@example.com", displayName = "Trainer" } });
            }

            if (request.Method == HttpMethod.Get && url.StartsWith("https://www.googleapis.com/drive/v3/files?", StringComparison.OrdinalIgnoreCase))
            {
                string q = ExtractQueryParam(request.RequestUri.Query, "q") ?? string.Empty;
                var matches = _items.Values.Where(item => MatchesQuery(item, q)).Select(i => new { id = i.Id, name = i.Name }).ToList();
                return JsonResponse(new { files = matches });
            }

            if (request.Method == HttpMethod.Get && url.Contains("/drive/v3/files/", StringComparison.OrdinalIgnoreCase) && url.Contains("alt=media", StringComparison.OrdinalIgnoreCase))
            {
                string fileId = ExtractFileId(request.RequestUri.AbsolutePath);
                if (!_items.TryGetValue(fileId, out var item))
                    return new HttpResponseMessage(HttpStatusCode.NotFound);

                byte[] payload = item.Content.ToArray();
                if (CorruptNextDownload && payload.Length > 0)
                {
                    CorruptNextDownload = false;
                    payload[0] ^= 0xFF;
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(payload),
                };
            }

            if (request.Method == HttpMethod.Post && url.StartsWith("https://www.googleapis.com/drive/v3/files", StringComparison.OrdinalIgnoreCase))
            {
                string json = await request.Content!.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(json);
                string name = doc.RootElement.GetProperty("name").GetString()!;
                string mime = doc.RootElement.GetProperty("mimeType").GetString()!;
                string parent = doc.RootElement.TryGetProperty("parents", out var p) && p.GetArrayLength() > 0
                    ? p[0].GetString()!
                    : "root";

                string id = $"id_{_nextId++}";
                _items[id] = new StoredDriveItem { Id = id, Name = name, MimeType = mime, ParentId = parent };
                return JsonResponse(new { id, name });
            }

            if (request.Method == HttpMethod.Post && url.StartsWith("https://www.googleapis.com/upload/drive/v3/files", StringComparison.OrdinalIgnoreCase))
            {
                byte[] raw = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
                string ct = request.Content.Headers.ContentType!.ToString();
                string boundary = ct.Split("boundary=")[1].Trim();
                var (metaJson, payload) = ParseMultipart(raw, boundary);

                using var doc = JsonDocument.Parse(metaJson);
                string name = doc.RootElement.GetProperty("name").GetString()!;
                string parent = doc.RootElement.GetProperty("parents")[0].GetString()!;
                string id = $"id_{_nextId++}";
                _items[id] = new StoredDriveItem
                {
                    Id = id,
                    Name = name,
                    MimeType = "application/octet-stream",
                    ParentId = parent,
                    Content = payload,
                };
                return JsonResponse(new { id, name });
            }

            if (request.Method == HttpMethod.Patch && url.Contains("/upload/drive/v3/files/", StringComparison.OrdinalIgnoreCase))
            {
                string fileId = ExtractFileId(request.RequestUri.AbsolutePath);
                if (!_items.TryGetValue(fileId, out var item))
                    return new HttpResponseMessage(HttpStatusCode.NotFound);

                item.Content = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
                return JsonResponse(new { id = item.Id, name = item.Name });
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static bool MatchesQuery(StoredDriveItem item, string q)
        {
            if (q.Contains("mimeType = 'application/vnd.google-apps.folder'", StringComparison.Ordinal)
                && item.MimeType != "application/vnd.google-apps.folder")
            {
                return false;
            }

            string? expectedName = ExtractBetween(q, "name = '", "'");
            if (expectedName is not null && !string.Equals(item.Name, expectedName.Replace("\\'", "'"), StringComparison.Ordinal))
                return false;

            string? expectedParent = ExtractParent(q);
            if (expectedParent is not null && !string.Equals(item.ParentId, expectedParent, StringComparison.Ordinal))
                return false;

            return true;
        }

        private static string? ExtractParent(string q)
        {
            int idx = q.IndexOf("' in parents", StringComparison.Ordinal);
            if (idx < 0) return null;
            int start = q.LastIndexOf('\'', idx - 1);
            return start >= 0 ? q[(start + 1)..idx] : null;
        }

        private static string? ExtractBetween(string s, string prefix, string suffix)
        {
            int start = s.IndexOf(prefix, StringComparison.Ordinal);
            if (start < 0) return null;
            start += prefix.Length;
            int end = s.IndexOf(suffix, start, StringComparison.Ordinal);
            return end >= 0 ? s[start..end] : null;
        }

        private static string ExtractFileId(string absolutePath) =>
            absolutePath.TrimEnd('/').Split('/').Last();

        private static string? ExtractQueryParam(string query, string key)
        {
            foreach (string part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = part.IndexOf('=');
                if (eq > 0 && string.Equals(part[..eq], key, StringComparison.Ordinal))
                    return Uri.UnescapeDataString(part[(eq + 1)..]);
            }
            return null;
        }

        private static (string MetaJson, byte[] Payload) ParseMultipart(byte[] body, string boundary)
        {
            byte[] delim = Encoding.ASCII.GetBytes($"--{boundary}");
            byte[] crlf2 = Encoding.ASCII.GetBytes("\r\n\r\n");

            int p1 = IndexOf(body, delim, 0) + delim.Length;
            int p1Body = IndexOf(body, crlf2, p1) + 4;
            int p2 = IndexOf(body, delim, p1Body);
            string metaJson = Encoding.UTF8.GetString(body, p1Body, p2 - p1Body - 2);

            int p2Body = IndexOf(body, crlf2, p2 + delim.Length) + 4;
            int p3 = IndexOf(body, delim, p2Body);
            int payloadLen = p3 - p2Body - 2;
            byte[] payload = new byte[payloadLen];
            Buffer.BlockCopy(body, p2Body, payload, 0, payloadLen);
            return (metaJson, payload);
        }

        private static int IndexOf(byte[] haystack, byte[] needle, int start)
        {
            for (int i = start; i <= haystack.Length - needle.Length; i++)
            {
                bool match = true;
                for (int j = 0; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j]) { match = false; break; }
                }
                if (match) return i;
            }
            return -1;
        }

        private static HttpResponseMessage JsonResponse(object payload) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            };
    }
}
