using System.ComponentModel;
using System.Runtime.CompilerServices;
using PokeLog.Models;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public sealed record PokemonStatRow(string Name, int Iv, int Ev);

public sealed class PokemonCopyRow : INotifyPropertyChanged
{
    private bool _isSelected;

    public required string SaveGameName { get; init; }
    public required string TrainerName { get; init; }
    public required string GameLogoUri { get; init; }
    public required OwnedPokemon Pokemon { get; init; }

    public string Title =>
        Pokemon.IsNicknamed && !string.IsNullOrWhiteSpace(Pokemon.Nickname)
            ? $"{Pokemon.Nickname} · {Pokemon.LevelDisplay}"
            : $"{Pokemon.LocationDisplay} · {Pokemon.LevelDisplay}";

    public string Subtitle => $"{SaveGameName} ({TrainerName}) · {Pokemon.LocationDisplay}";

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class PokemonDetailModalPage : ContentPage
{
    private bool _showShiny;
    private PokemonCopyRow? _selectedCopy;

    public int SpeciesId { get; }
    public string DexNumberDisplay => $"#{SpeciesId:D3}";
    public string SpeciesName { get; }
    public string TypeDisplay { get; }
    public string StatusLabel { get; }
    public string HeaderSpriteUri => _showShiny
        ? $"battle/shiny/{SpeciesId:D3}.png"
        : $"battle/regular/{SpeciesId:D3}.png";

    public IReadOnlyList<PokemonCopyRow> Copies { get; }
    public bool HasCopies => Copies.Count > 0;
    public bool HasNoCopies => Copies.Count == 0;
    public string CopiesCountLabel => Copies.Count == 1 ? "1 copy" : $"{Copies.Count} copies";

    public PokemonCopyRow? SelectedCopy => _selectedCopy;
    public bool HasSelectedCopy => _selectedCopy is not null;
    public bool HasNoMoves => _selectedCopy is null || _selectedCopy.Pokemon.Moves.Count == 0;

    public string SelectedCopyHeader => _selectedCopy is null
        ? string.Empty
        : _selectedCopy.Pokemon.IsNicknamed && !string.IsNullOrWhiteSpace(_selectedCopy.Pokemon.Nickname)
            ? $"{_selectedCopy.Pokemon.Nickname} · {_selectedCopy.Pokemon.LevelDisplay}"
            : $"{SpeciesName} · {_selectedCopy.Pokemon.LevelDisplay}";

    public string SelectedCopyMeta => _selectedCopy is null
        ? string.Empty
        : $"{_selectedCopy.SaveGameName} ({_selectedCopy.TrainerName}) · {_selectedCopy.Pokemon.LocationDisplay}";

    public string SelectedAbilityDisplay => _selectedCopy?.Pokemon.HasAbility == true ? _selectedCopy.Pokemon.Ability : "—";
    public string SelectedNatureDisplay => _selectedCopy?.Pokemon.HasNature == true ? _selectedCopy.Pokemon.Nature : "—";
    public string SelectedItemDisplay => _selectedCopy?.Pokemon.HasHeldItem == true ? _selectedCopy.Pokemon.HeldItem : "None";

    public IReadOnlyList<PokemonStatRow> StatRows => _selectedCopy is null
        ? []
        :
        [
            new("HP", _selectedCopy.Pokemon.IvHp, _selectedCopy.Pokemon.EvHp),
            new("Attack", _selectedCopy.Pokemon.IvAtk, _selectedCopy.Pokemon.EvAtk),
            new("Defense", _selectedCopy.Pokemon.IvDef, _selectedCopy.Pokemon.EvDef),
            new("Sp. Atk", _selectedCopy.Pokemon.IvSpA, _selectedCopy.Pokemon.EvSpA),
            new("Sp. Def", _selectedCopy.Pokemon.IvSpD, _selectedCopy.Pokemon.EvSpD),
            new("Speed", _selectedCopy.Pokemon.IvSpe, _selectedCopy.Pokemon.EvSpe),
        ];

    public CatchGuideInfo? CatchGuide { get; }
    public bool HasCatchFlags => CatchGuide is { IsVersionExclusive: true } or { IsTradeEvolution: true };
    public string CatchLocationsText => CatchGuide?.ProfileGamesDisplay ?? "No location data available.";

    private bool _isClosing;
    private static bool _isPresenting;
    private readonly bool _hasKnownEntry;

    private PokemonDetailModalPage(
        MainViewModel main,
        int speciesId,
        string? preferredSaveName,
        int? preferredBox,
        int? preferredSlot)
    {
        SpeciesId = speciesId;
        var entry = main.LivingDex.FindEntry(speciesId);
        var activeDex = main.HasSave ? main._currentAnalysis?.Snapshot.Pokedex.Entries.FirstOrDefault(e => e.SpeciesId == speciesId) : null;
        _hasKnownEntry = entry is not null || activeDex is not null;

        SpeciesName = entry?.Name ?? activeDex?.Name ?? $"#{speciesId:D3}";
        TypeDisplay = entry?.TypeDisplay ?? activeDex?.TypeDisplay ?? string.Empty;
        StatusLabel = activeDex?.StatusLabel ?? entry?.StatusLabel ?? "Unknown";

        var copies = new List<PokemonCopyRow>();
        if (entry is not null)
        {
            foreach (var src in entry.Sources)
            {
                foreach (var pk in src.Specimens)
                {
                    copies.Add(new PokemonCopyRow
                    {
                        SaveGameName = src.GameName,
                        TrainerName = src.TrainerName,
                        GameLogoUri = src.GameLogoUri,
                        Pokemon = pk,
                    });
                }
            }
        }

        // Include active save's stored copies if it's a pending-overwrite save not yet in LivingDex.
        if (main.HasSave && main._currentAnalysis?.Snapshot is { } activeSnap)
        {
            string activeGameName = activeSnap.Trainer.GameVersionName;
            string activeTrainerName = activeSnap.Trainer.Name;
            bool alreadyListed = copies.Any(c =>
                string.Equals(c.SaveGameName, activeGameName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(c.TrainerName, activeTrainerName, StringComparison.OrdinalIgnoreCase));
            if (!alreadyListed)
            {
                foreach (var pk in activeSnap.OwnedPokemon.Where(p => p.SpeciesId == speciesId))
                {
                    copies.Add(new PokemonCopyRow
                    {
                        SaveGameName = activeGameName,
                        TrainerName = activeTrainerName,
                        GameLogoUri = activeSnap.Trainer.GameLogoUri,
                        Pokemon = pk,
                    });
                }
            }
        }

        Copies = copies;

        CatchGuide = main.LivingDex.CatchGuideResolver?.Invoke(speciesId, false);

        PokemonCopyRow? initial = null;
        if (preferredBox.HasValue && preferredSlot.HasValue)
        {
            initial = copies.FirstOrDefault(c =>
                c.Pokemon.Box == preferredBox.Value &&
                c.Pokemon.Slot == preferredSlot.Value &&
                (string.IsNullOrEmpty(preferredSaveName) || string.Equals(c.SaveGameName, preferredSaveName, StringComparison.OrdinalIgnoreCase)));
        }
        initial ??= copies.FirstOrDefault();

        _selectedCopy = initial;
        if (initial is not null)
        {
            initial.IsSelected = true;
            _showShiny = initial.Pokemon.IsShiny;
        }

        BindingContext = this;
        InitializeComponent();
    }

    public static async Task ShowAsync(
        Page host,
        MainViewModel main,
        int speciesId,
        string? preferredSaveName = null,
        int? preferredBox = null,
        int? preferredSlot = null)
    {
        if (_isPresenting)
            return;

        Page? navHost = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page ?? host;
        if (navHost is null)
            return;

        if (navHost.Navigation.ModalStack.Count > 0 && navHost.Navigation.ModalStack[^1] is PokemonDetailModalPage)
            return;

        _isPresenting = true;
        try
        {
            var modal = new PokemonDetailModalPage(main, speciesId, preferredSaveName, preferredBox, preferredSlot);
            await navHost.Navigation.PushModalAsync(modal, animated: true);
        }
        catch
        {
            // Ignore navigation race if host is tearing down.
        }
        finally
        {
            _isPresenting = false;
        }
    }

    private void SelectCopy(PokemonCopyRow copy)
    {
        if (ReferenceEquals(_selectedCopy, copy))
            return;

        if (_selectedCopy is not null)
            _selectedCopy.IsSelected = false;

        _selectedCopy = copy;
        _selectedCopy.IsSelected = true;
        _showShiny = copy.Pokemon.IsShiny;

        Raise(nameof(SelectedCopy));
        Raise(nameof(HasSelectedCopy));
        Raise(nameof(HasNoMoves));
        Raise(nameof(SelectedCopyHeader));
        Raise(nameof(SelectedCopyMeta));
        Raise(nameof(SelectedAbilityDisplay));
        Raise(nameof(SelectedNatureDisplay));
        Raise(nameof(SelectedItemDisplay));
        Raise(nameof(StatRows));
        Raise(nameof(HeaderSpriteUri));
    }

    private void Copy_Tapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: PokemonCopyRow copy })
            SelectCopy(copy);
    }

    private void Sprite_Tapped(object? sender, TappedEventArgs e)
    {
        _showShiny = !_showShiny;
        Raise(nameof(HeaderSpriteUri));
    }

    private async void OpenBulbapedia_Clicked(object? sender, EventArgs e)
    {
        if (!_hasKnownEntry)
            return;

        try
        {
            await Launcher.Default.OpenAsync(LivingDexEntry.BuildBulbapediaUrl(SpeciesName));
        }
        catch
        {
            // Ignore if no browser is available to handle the URL
        }
    }

    private async void Close_Clicked(object? sender, EventArgs e)
    {
        if (_isClosing)
            return;

        _isClosing = true;
        try
        {
            if (Navigation.ModalStack.Contains(this))
                await Navigation.PopModalAsync(animated: true);
        }
        catch
        {
            // Ignore if already popped via hardware Back.
        }
        finally
        {
            _isClosing = false;
        }
    }

    private void Raise([CallerMemberName] string? name = null) =>
        OnPropertyChanged(name);
}
