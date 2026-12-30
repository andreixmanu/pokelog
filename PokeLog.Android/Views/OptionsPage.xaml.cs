using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class OptionsPage : ContentPage
{
    private readonly SecondScreenClaim _screenClaim;

    public OptionsPage(MainViewModel mainViewModel)
    {
        _screenClaim = mainViewModel.DualScreen.Routes.CreateClaim(SecondScreenOwner.Profile);
        BindingContext = mainViewModel.Options;
        InitializeComponent();
    }

    internal void ActivateTab() => _screenClaim.Activate();

    internal void DeactivateTab() => _screenClaim.Release();
}
