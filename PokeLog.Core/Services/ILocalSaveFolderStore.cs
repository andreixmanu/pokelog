namespace PokeLog.Services;

public sealed record PickedLocalFolder(string FolderRef, string DisplayName);
public sealed record LocalFolderSaveFile(string FileName, string FileRef, DateTimeOffset LastModifiedUtc, long SizeBytes);
public sealed record LocalSaveWriteResult(string WrittenFileRef, string WrittenFileName, string? BackupFileName);

/// <summary>Per-profile local save folder store with verified backup-before-overwrite into <c>pokelog-backups/</c>.</summary>
public interface ILocalSaveFolderStore
{
    const string BackupSubfolderName = "pokelog-backups";
    const int DefaultMaxBackupsPerGame = 10;

    Task<PickedLocalFolder?> PickFolderAsync(string title = "Select Save Folder for Profile");
    Task<IReadOnlyList<LocalFolderSaveFile>> ListSaveFilesAsync(string folderRef, CancellationToken ct = default);
    Task<byte[]?> ReadFileAsync(string fileRef, CancellationToken ct = default);
    Task<LocalSaveWriteResult> WriteWithBackupAsync(
        string? folderRef,
        string? targetFileRef,
        string preferredFileName,
        byte[] newBytes,
        int maxBackupsPerGame = DefaultMaxBackupsPerGame,
        CancellationToken ct = default);
}
