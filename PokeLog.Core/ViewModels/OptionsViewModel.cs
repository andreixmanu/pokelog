using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PokeLog.Models;

namespace PokeLog.ViewModels;

/// <summary>
/// App-wide options ViewModel (currently manages the Dynamic / fixed-game accent theme selector).
/// </summary>
public sealed partial class OptionsViewModel : ObservableObject
{
    public IReadOnlyList<AccentThemeOption> ThemeOptions => ThemeCatalog.Options;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedThemeLabel))]
    [NotifyPropertyChangedFor(nameof(SelectedThemeDescription))]
    [NotifyPropertyChangedFor(nameof(IsDynamicTheme))]
    private AccentThemeOption _selectedTheme = ThemeCatalog.Options[0];

    public string SelectedThemeLabel => SelectedTheme.Label;

    public bool IsDynamicTheme => SelectedTheme.IsDynamic;

    public string SelectedThemeDescription => SelectedTheme.IsDynamic
        ? "Automatically matches the accent color of the currently loaded save file (defaults to HeartGold gold when no save is open)."
        : $"Locks the app accent color to {SelectedTheme.Label} ({SelectedTheme.HexColor}) across all screens.";

    public Action<string>? ThemeChangedAction { get; set; }

    private bool _suppressCallback;

    public void SetSelectedThemeSilent(string? themeId)
    {
        _suppressCallback = true;
        try
        {
            SelectedTheme = ThemeCatalog.FindOption(themeId);
        }
        finally
        {
            _suppressCallback = false;
        }
    }

    partial void OnSelectedThemeChanged(AccentThemeOption value)
    {
        if (_suppressCallback || value is null)
            return;

        ThemeChangedAction?.Invoke(value.Id);
    }

    [RelayCommand]
    private void SelectTheme(AccentThemeOption? option)
    {
        if (option is not null)
            SelectedTheme = option;
    }
}
