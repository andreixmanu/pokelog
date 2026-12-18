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
}
