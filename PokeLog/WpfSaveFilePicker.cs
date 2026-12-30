using System.IO;
using Microsoft.Win32;
using PokeLog.Services;

namespace PokeLog.Desktop.Services;

/// <summary>
/// Windows WPF implementation of <see cref="ISaveFilePicker"/> using the native Win32 OpenFileDialog.
/// </summary>
public sealed class WpfSaveFilePicker : ISaveFilePicker
{
    public Task<PickedSaveFile?> PickSaveFileAsync(string title = "Open Pokémon Save File (Gen I–IX)")
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = "Pokémon Save Files (*.sav;*.dsv;main;*.bin)|*.sav;*.dsv;main;*.bin|Raw Save (*.sav)|*.sav|DeSmuME Save (*.dsv)|*.dsv|3DS / Switch Save (main;*.bin)|main;*.bin|All Files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };

        if (dialog.ShowDialog(System.Windows.Application.Current?.MainWindow) != true || string.IsNullOrWhiteSpace(dialog.FileName))
            return Task.FromResult<PickedSaveFile?>(null);

        return Task.FromResult<PickedSaveFile?>(new PickedSaveFile(
            Path.GetFileName(dialog.FileName),
            [],
            dialog.FileName));
    }

    public Task<string?> PickBackupSavePathAsync(string suggestedFileName, string title)
    {
        var dialog = new SaveFileDialog
        {
            Title = title,
            Filter = "PokéLog Profile Backup (*.pkl)|*.pkl|All Files (*.*)|*.*",
            DefaultExt = ProfileService.BackupFileExtension,
            AddExtension = true,
            FileName = suggestedFileName,
        };

        return Task.FromResult(dialog.ShowDialog(System.Windows.Application.Current?.MainWindow) == true ? dialog.FileName : null);
    }

    public Task<string?> PickBackupRestorePathAsync(string title = "Restore PokéLog Profile Backup")
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = "PokéLog Profile Backup (*.pkl;*.zip)|*.pkl;*.zip|All Files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };

        return Task.FromResult(dialog.ShowDialog(System.Windows.Application.Current?.MainWindow) == true ? dialog.FileName : null);
    }
}
