using System.Globalization;
using System.IO;

namespace PokeLog.Services;

/// <summary>Filesystem <see cref="ILocalSaveFolderStore"/> for Windows desktop and tests.</summary>
public class FileSystemSaveFolderStore : ILocalSaveFolderStore
{
    public virtual Task<PickedLocalFolder?> PickFolderAsync(string title = "Select Save Folder for Profile") =>
        Task.FromResult<PickedLocalFolder?>(null);

    public Task<IReadOnlyList<LocalFolderSaveFile>> ListSaveFilesAsync(string folderRef, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(folderRef) || !Directory.Exists(folderRef))
            return Task.FromResult<IReadOnlyList<LocalFolderSaveFile>>([]);

        var files = Directory.EnumerateFiles(folderRef, "*", SearchOption.TopDirectoryOnly)
            .Where(IsSupportedSaveFile)
            .Select(p => new FileInfo(p))
            .Where(f => f.Length is > 0 and <= PokemonSaveService.MaxSaveFileBytes)
            .Select(f => new LocalFolderSaveFile(f.Name, f.FullName, new DateTimeOffset(f.LastWriteTimeUtc, TimeSpan.Zero), f.Length))
            .ToList();
        return Task.FromResult<IReadOnlyList<LocalFolderSaveFile>>(files);
    }

    public Task<byte[]?> ReadFileAsync(string fileRef, CancellationToken ct = default) =>
        Task.FromResult(string.IsNullOrWhiteSpace(fileRef) || !File.Exists(fileRef) ? null : PokemonSaveService.ReadAllBytesShared(fileRef));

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

        string targetPath = ResolveTargetPath(folderRef, targetFileRef, SanitizeSingleFileName(preferredFileName));
        string targetDir = Path.GetDirectoryName(targetPath) ?? throw new InvalidOperationException("Target save path has no parent directory.");
        Directory.CreateDirectory(targetDir);
        ct.ThrowIfCancellationRequested();

        string? backupName = null;
        if (File.Exists(targetPath))
        {
            byte[] existing = PokemonSaveService.ReadAllBytesShared(targetPath);
            if (existing.Length > 0 && !string.Equals(ProfileService.ComputeHash(existing), ProfileService.ComputeHash(newBytes), StringComparison.OrdinalIgnoreCase))
                backupName = BackupFile(targetDir, Path.GetFileName(targetPath), existing, maxBackupsPerGame);
        }

        WriteAtomically(targetPath, newBytes);
        return Task.FromResult(new LocalSaveWriteResult(targetPath, Path.GetFileName(targetPath), backupName));
    }

    internal static bool IsSupportedSaveFile(string path)
    {
        string name = Path.GetFileName(path);
        string ext = Path.GetExtension(name);
        return ext.Equals(".sav", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".dsv", StringComparison.OrdinalIgnoreCase)
            || name.Equals("main", StringComparison.OrdinalIgnoreCase)
            || (string.IsNullOrEmpty(ext) && File.Exists(path) && new FileInfo(path).Length is 415_232 or 483_328);
    }

    internal static string FormatBackupFileName(string originalFileName, DateTimeOffset utcNow) =>
        $"{Path.GetFileNameWithoutExtension(originalFileName)}.{utcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}.bak{Path.GetExtension(originalFileName)}";

    internal static bool IsBackupForFile(string candidateName, string originalFileName)
    {
        string prefix = $"{Path.GetFileNameWithoutExtension(originalFileName)}.";
        string suffix = $".bak{Path.GetExtension(originalFileName)}";
        return candidateName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && candidateName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            && candidateName.Length > prefix.Length + suffix.Length;
    }

    internal static string SanitizeSingleFileName(string? fileName)
    {
        string name = Path.GetFileName((fileName ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(name) || name is "." or "..") return "save.sav";
        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = new(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "save.sav" : cleaned;
    }

    private static string ResolveTargetPath(string? folderRef, string? targetFileRef, string safeName)
    {
        if (!string.IsNullOrWhiteSpace(folderRef))
        {
            string fullFolder = Path.GetFullPath(folderRef);
            string prefix = fullFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            // Confine writes inside the profile folder so one profile cannot overwrite another.
            if (!string.IsNullOrWhiteSpace(targetFileRef) && Path.GetFullPath(targetFileRef).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return Path.GetFullPath(targetFileRef);
            string resolved = Path.GetFullPath(Path.Combine(fullFolder, safeName));
            return resolved.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? resolved
                : throw new InvalidOperationException("Resolved save path escapes the profile save folder.");
        }

        return !string.IsNullOrWhiteSpace(targetFileRef)
            ? Path.GetFullPath(targetFileRef)
            : throw new InvalidOperationException("No local save folder or target save path is configured.");
    }

    private static string BackupFile(string targetDir, string fileName, byte[] existingBytes, int maxBackups)
    {
        string backupDir = Path.Combine(targetDir, ILocalSaveFolderStore.BackupSubfolderName);
        Directory.CreateDirectory(backupDir);

        string backupName = FormatBackupFileName(fileName, DateTimeOffset.UtcNow);
        string backupPath = Path.Combine(backupDir, backupName);
        if (File.Exists(backupPath))
        {
            backupName = $"{Path.GetFileNameWithoutExtension(fileName)}.{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid().ToString("N")[..4]}.bak{Path.GetExtension(fileName)}";
            backupPath = Path.Combine(backupDir, backupName);
        }

        WriteAtomically(backupPath, existingBytes);
        if (!File.Exists(backupPath) || new FileInfo(backupPath).Length != existingBytes.Length)
            throw new IOException($"Failed to verify backup '{backupName}' before overwriting '{fileName}'.");

        if (maxBackups > 0)
        {
            try
            {
                foreach (var old in Directory.EnumerateFiles(backupDir)
                    .Select(p => new FileInfo(p))
                    .Where(f => IsBackupForFile(f.Name, fileName))
                    .OrderByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase)
                    .Skip(maxBackups))
                {
                    try { old.Delete(); } catch { }
                }
            }
            catch { }
        }

        return backupName;
    }

    private static void WriteAtomically(string path, byte[] data)
    {
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try { File.WriteAllBytes(temp, data); File.Move(temp, path, overwrite: true); }
        catch { try { File.Delete(temp); } catch { } throw; }
    }
}
