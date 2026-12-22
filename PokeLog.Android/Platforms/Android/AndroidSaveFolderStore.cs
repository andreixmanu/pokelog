using Android.App;
using Android.Content;
using Android.Provider;
using PokeLog.Services;
using AndroidUri = Android.Net.Uri;

namespace PokeLog.Android.Services;

/// <summary>Android SAF (<c>ACTION_OPEN_DOCUMENT_TREE</c>) implementation of <see cref="ILocalSaveFolderStore"/>.</summary>
public sealed class AndroidSaveFolderStore : ILocalSaveFolderStore
{
    private static TaskCompletionSource<PickedLocalFolder?>? _pendingFolderPick;

    public Task<PickedLocalFolder?> PickFolderAsync(string title = "Select Save Folder for Profile")
    {
        var activity = Platform.CurrentActivity;
        if (activity is null) return Task.FromResult<PickedLocalFolder?>(null);

        _pendingFolderPick?.TrySetResult(null);
        var tcs = _pendingFolderPick = new TaskCompletionSource<PickedLocalFolder?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var intent = new Intent(Intent.ActionOpenDocumentTree)
            .AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission | ActivityFlags.GrantPersistableUriPermission | ActivityFlags.GrantPrefixUriPermission)
            .PutExtra(Intent.ExtraTitle, title);

        try { activity.StartActivityForResult(intent, MainActivity.PickFolderRequestCode); }
        catch (Exception ex) { Interlocked.CompareExchange(ref _pendingFolderPick, null, tcs); return Task.FromException<PickedLocalFolder?>(new InvalidOperationException("No folder picker available.", ex)); }
        return tcs.Task;
    }

    internal static void HandleActivityResult(Activity activity, Result resultCode, Intent? data)
    {
        var tcs = Interlocked.Exchange(ref _pendingFolderPick, null);
        if (tcs is null) return;
        if (resultCode != Result.Ok || data?.Data is not AndroidUri treeUri) { tcs.TrySetResult(null); return; }

        try
        {
            activity.ContentResolver?.TakePersistableUriPermission(treeUri, ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);
            string? docId = DocumentsContract.GetTreeDocumentId(treeUri);
            int colon = docId?.IndexOf(':') ?? -1;
            string display = docId is not null && colon >= 0 && colon + 1 < docId.Length ? docId[(colon + 1)..] : docId ?? treeUri.LastPathSegment ?? "Selected Folder";
            tcs.TrySetResult(new PickedLocalFolder(treeUri.ToString()!, display));
        }
        catch (Exception ex) { tcs.TrySetException(ex); }
    }

    public Task<IReadOnlyList<LocalFolderSaveFile>> ListSaveFilesAsync(string folderRef, CancellationToken ct = default)
    {
        var resolver = global::Android.App.Application.Context.ContentResolver;
        var treeUri = string.IsNullOrWhiteSpace(folderRef) ? null : AndroidUri.Parse(folderRef);
        string? rootDocId = treeUri is null ? null : DocumentsContract.GetTreeDocumentId(treeUri);
        if (resolver is null || treeUri is null || string.IsNullOrWhiteSpace(rootDocId))
            return Task.FromResult<IReadOnlyList<LocalFolderSaveFile>>([]);

        var files = QueryChildren(resolver, treeUri, rootDocId)
            .Where(c => !c.IsDir && c.Size is > 0 and <= PokemonSaveService.MaxSaveFileBytes && IsSaveName(c.Name, c.Size))
            .Select(c => new LocalFolderSaveFile(c.Name, c.Uri.ToString()!, DateTimeOffset.FromUnixTimeMilliseconds(c.LastModMs), c.Size))
            .ToList();
        return Task.FromResult<IReadOnlyList<LocalFolderSaveFile>>(files);
    }

    public Task<byte[]?> ReadFileAsync(string fileRef, CancellationToken ct = default)
    {
        var resolver = global::Android.App.Application.Context.ContentResolver;
        var uri = string.IsNullOrWhiteSpace(fileRef) ? null : AndroidUri.Parse(fileRef);
        if (resolver is null || uri is null) return Task.FromResult<byte[]?>(null);
        using var stream = resolver.OpenInputStream(uri);
        return Task.FromResult(stream is null ? null : PokemonSaveService.ReadBoundedBytes(stream, PokemonSaveService.MaxSaveFileBytes, "save file"));
    }

    public Task<LocalSaveWriteResult> WriteWithBackupAsync(
        string? folderRef,
        string? targetFileRef,
        string preferredFileName,
        byte[] newBytes,
        int maxBackupsPerGame = ILocalSaveFolderStore.DefaultMaxBackupsPerGame,
        CancellationToken ct = default)
    {
        if (newBytes is null || newBytes.Length is 0 or > PokemonSaveService.MaxSaveFileBytes)
            throw new InvalidOperationException($"Save payload size ({newBytes?.Length ?? 0} bytes) is out of bounds.");

        var resolver = global::Android.App.Application.Context.ContentResolver ?? throw new InvalidOperationException("Android ContentResolver unavailable.");
        if (string.IsNullOrWhiteSpace(folderRef))
            throw new InvalidOperationException("Select a local save folder for this profile first.");

        var treeUri = AndroidUri.Parse(folderRef) ?? throw new InvalidOperationException("Invalid Android folder URI.");
        string rootDocId = DocumentsContract.GetTreeDocumentId(treeUri) ?? throw new InvalidOperationException("Could not resolve folder document ID.");
        var rootDocUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, rootDocId) ?? throw new InvalidOperationException("Could not build folder URI.");

        string safeName = FileSystemSaveFolderStore.SanitizeSingleFileName(preferredFileName);
        var children = QueryChildren(resolver, treeUri, rootDocId);
        var existing = (!string.IsNullOrWhiteSpace(targetFileRef) ? children.FirstOrDefault(c => !c.IsDir && string.Equals(c.Uri.ToString(), targetFileRef, StringComparison.OrdinalIgnoreCase)) : null)
            ?? children.FirstOrDefault(c => !c.IsDir && string.Equals(c.Name, safeName, StringComparison.OrdinalIgnoreCase));

        string targetName = existing?.Name ?? safeName;
        string? backupName = null;
        if (existing is not null)
        {
            byte[] oldBytes = ReadStrict(resolver, existing.Uri, targetName);
            if (oldBytes.Length > 0 && !string.Equals(ProfileService.ComputeHash(oldBytes), ProfileService.ComputeHash(newBytes), StringComparison.OrdinalIgnoreCase))
                backupName = BackupDoc(resolver, treeUri, rootDocUri, children, targetName, oldBytes, maxBackupsPerGame);
        }

        var targetUri = existing?.Uri
            ?? DocumentsContract.CreateDocument(resolver, rootDocUri, "application/octet-stream", safeName)
            ?? throw new IOException($"Could not create '{safeName}' in the selected folder.");
        WriteDoc(resolver, targetUri, newBytes);
        return Task.FromResult(new LocalSaveWriteResult(targetUri.ToString()!, targetName, backupName));
    }

    private static string BackupDoc(ContentResolver resolver, AndroidUri treeUri, AndroidUri rootDocUri, List<SafChild> children, string fileName, byte[] oldBytes, int maxBackups)
    {
        var backupDir = children.FirstOrDefault(c => c.IsDir && string.Equals(c.Name, ILocalSaveFolderStore.BackupSubfolderName, StringComparison.OrdinalIgnoreCase));
        var backupDirUri = backupDir?.Uri
            ?? DocumentsContract.CreateDocument(resolver, rootDocUri, DocumentsContract.Document.MimeTypeDir, ILocalSaveFolderStore.BackupSubfolderName)
            ?? throw new IOException($"Could not create '{ILocalSaveFolderStore.BackupSubfolderName}' folder.");
        string backupDirId = backupDir?.DocId ?? DocumentsContract.GetDocumentId(backupDirUri) ?? throw new IOException("Could not resolve backup folder ID.");

        string backupName = FileSystemSaveFolderStore.FormatBackupFileName(fileName, DateTimeOffset.UtcNow);
        var backupUri = DocumentsContract.CreateDocument(resolver, backupDirUri, "application/octet-stream", backupName)
            ?? throw new IOException($"Could not create backup '{backupName}'.");
        WriteDoc(resolver, backupUri, oldBytes);
        if (ReadStrict(resolver, backupUri, backupName).Length != oldBytes.Length)
            throw new IOException($"Backup verification failed for '{backupName}'. Original save was not modified.");

        if (maxBackups > 0)
        {
            try
            {
                foreach (var old in QueryChildren(resolver, treeUri, backupDirId)
                    .Where(c => !c.IsDir && FileSystemSaveFolderStore.IsBackupForFile(c.Name, fileName))
                    .OrderByDescending(c => c.Name, StringComparer.OrdinalIgnoreCase)
                    .Skip(maxBackups))
                {
                    try { DocumentsContract.DeleteDocument(resolver, old.Uri); } catch { }
                }
            }
            catch { }
        }

        return backupName;
    }

    private static byte[] ReadStrict(ContentResolver r, AndroidUri uri, string label)
    {
        using var s = r.OpenInputStream(uri) ?? throw new IOException($"Could not read '{label}'.");
        return PokemonSaveService.ReadBoundedBytes(s, PokemonSaveService.MaxSaveFileBytes, label);
    }

    private static void WriteDoc(ContentResolver r, AndroidUri uri, byte[] data)
    {
        using var s = r.OpenOutputStream(uri, "wt") ?? r.OpenOutputStream(uri, "w") ?? throw new IOException("Could not open document for writing.");
        s.Write(data, 0, data.Length);
        s.Flush();
    }

    private static List<SafChild> QueryChildren(ContentResolver r, AndroidUri treeUri, string parentId)
    {
        var list = new List<SafChild>();
        var uri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, parentId);
        if (uri is null) return list;

        using var c = r.Query(uri, [DocumentsContract.Document.ColumnDocumentId, DocumentsContract.Document.ColumnDisplayName, DocumentsContract.Document.ColumnMimeType, DocumentsContract.Document.ColumnLastModified, DocumentsContract.Document.ColumnSize], null, null, null);
        if (c is null) return list;

        while (c.MoveToNext())
        {
            string? docId = c.GetString(0), name = c.GetString(1);
            var docUri = string.IsNullOrWhiteSpace(docId) ? null : DocumentsContract.BuildDocumentUriUsingTree(treeUri, docId);
            if (string.IsNullOrWhiteSpace(name) || docUri is null) continue;
            list.Add(new(docId!, name, docUri, string.Equals(c.GetString(2), DocumentsContract.Document.MimeTypeDir, StringComparison.OrdinalIgnoreCase), c.IsNull(3) ? 0 : c.GetLong(3), c.IsNull(4) ? 0 : c.GetLong(4)));
        }
        return list;
    }

    private static bool IsSaveName(string name, long size)
    {
        string ext = Path.GetExtension(name);
        return ext.Equals(".sav", StringComparison.OrdinalIgnoreCase) || ext.Equals(".dsv", StringComparison.OrdinalIgnoreCase)
            || name.Equals("main", StringComparison.OrdinalIgnoreCase) || (string.IsNullOrEmpty(ext) && size is 415_232 or 483_328);
    }

    private sealed record SafChild(string DocId, string Name, AndroidUri Uri, bool IsDir, long LastModMs, long Size);
}
