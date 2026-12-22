using System.IO;
using Microsoft.Win32;
using PokeLog.Services;

namespace PokeLog.Desktop.Services;

/// <summary>
/// Windows WPF implementation of <see cref="ILocalSaveFolderStore"/> using the native Win32 OpenFolderDialog.
/// </summary>
public sealed class WpfSaveFolderStore : FileSystemSaveFolderStore
{
    public override Task<PickedLocalFolder?> PickFolderAsync(string title = "Select Save Folder for Profile")
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false,
        };

        if (dialog.ShowDialog() != true || string.IsNullOrWhiteSpace(dialog.FolderName))
            return Task.FromResult<PickedLocalFolder?>(null);

        string fullPath = Path.GetFullPath(dialog.FolderName);
        return Task.FromResult<PickedLocalFolder?>(new PickedLocalFolder(fullPath, fullPath));
    }
}
