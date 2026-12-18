using System.IO;
using Microsoft.Win32;
using PokeLog.Services;

namespace PokeLog.Desktop.Services;

/// <summary>
/// Windows WPF implementation of <see cref="ISaveFilePicker"/> using the native Win32 OpenFileDialog.
/// </summary>
public sealed class WpfSaveFilePicker : ISaveFilePicker
{
    public Task<PickedSaveFile?> PickSaveFileAsync(string title = "Open Pokémon Save File (Gen I–V)")
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = "Pokémon Save Files (*.sav;*.dsv)|*.sav;*.dsv|Raw Save (*.sav)|*.sav|DeSmuME Save (*.dsv)|*.dsv|All Files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };

        if (dialog.ShowDialog() != true || string.IsNullOrWhiteSpace(dialog.FileName))
            return Task.FromResult<PickedSaveFile?>(null);

        byte[] bytes = PokemonSaveService.ReadAllBytesShared(dialog.FileName);
        return Task.FromResult<PickedSaveFile?>(new PickedSaveFile(
            Path.GetFileName(dialog.FileName),
            bytes,
            dialog.FileName));
    }
}
