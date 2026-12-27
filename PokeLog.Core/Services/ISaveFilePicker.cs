namespace PokeLog.Services;

/// <summary>
/// A Pokémon save file selected by the user via a platform file picker
/// (WPF OpenFileDialog on Windows, Storage Access Framework on Android).
/// </summary>
public sealed record PickedSaveFile(string FileName, byte[] Bytes, string? FilePath = null);

/// <summary>
/// Platform-agnostic save file picker abstraction so ViewModels in PokeLog.Core
/// stay completely free of WPF / Win32 / Android dependencies.
/// </summary>
public interface ISaveFilePicker
{
    Task<PickedSaveFile?> PickSaveFileAsync(string title = "Open Pokémon Save File (Gen I–VI)");

    Task<string?> PickBackupSavePathAsync(string suggestedFileName, string title) =>
        Task.FromResult<string?>(null);

    Task<string?> PickBackupRestorePathAsync(string title = "Restore PokéLog Profile Backup") =>
        Task.FromResult<string?>(null);

    bool CanReadSourcePath(string? sourcePath) =>
        !string.IsNullOrWhiteSpace(sourcePath) && File.Exists(sourcePath);

    PickedSaveFile? TryReadSourcePath(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return null;

        return new PickedSaveFile(
            Path.GetFileName(sourcePath),
            PokemonSaveService.ReadAllBytesShared(sourcePath),
            sourcePath);
    }
}
