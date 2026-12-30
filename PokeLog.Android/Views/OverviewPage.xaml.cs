using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class OverviewPage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly SecondScreenClaim _screenClaim;

    public OverviewPage(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        _screenClaim = mainViewModel.DualScreen.Routes.CreateClaim(SecondScreenOwner.Overview);
        BindingContext = mainViewModel;
        InitializeComponent();
    }

    internal void ActivateTab() => _screenClaim.Activate();

    internal void DeactivateTab() => _screenClaim.Release();

    private async void PartyCard_Tapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: PokeLog.Models.PartyMember member } && !member.IsEgg && member.SpeciesId > 0)
        {
            await PokemonDetailModalPage.ShowAsync(
                this,
                _mainViewModel,
                member.SpeciesId,
                _mainViewModel.Trainer?.GameVersionName,
                preferredBox: 0,
                preferredSlot: member.Slot - 1);
        }
    }
}
