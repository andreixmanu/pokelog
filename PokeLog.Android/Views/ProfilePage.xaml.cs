using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class ProfilePage : ContentPage
{
    private readonly SecondScreenClaim _screenClaim;

    public ProfilePage(MainViewModel mainViewModel)
    {
        _screenClaim = mainViewModel.DualScreen.Routes.CreateClaim(SecondScreenOwner.Profile);
        BindingContext = mainViewModel;
        InitializeComponent();
        ProfilePicker.ItemDisplayBinding = new Binding("Name");
    }

    internal void ActivateTab() => _screenClaim.Activate();

    internal void DeactivateTab() => _screenClaim.Release();
}
