using PokeLog.Android.Controls;
using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class ProfilePage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly CompletionRingDrawable _ringDrawable = new();
    private readonly SecondScreenClaim _screenClaim;

    public ProfilePage(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        _screenClaim = mainViewModel.DualScreen.Routes.CreateClaim(SecondScreenOwner.Profile);
        BindingContext = mainViewModel;
        InitializeComponent();
        ProfilePicker.ItemDisplayBinding = new Binding("Name");

        GlobalRingView.Drawable = _ringDrawable;
        UpdateRing();

        mainViewModel.Profile.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProfileViewModel.GlobalCompletionPercent))
                MainThread.BeginInvokeOnMainThread(UpdateRing);
        };
    }

    internal void ActivateTab()
    {
        _screenClaim.Activate();
        UpdateRing();
    }

    internal void DeactivateTab() => _screenClaim.Release();

    private void UpdateRing()
    {
        _ringDrawable.Percent = _mainViewModel.Profile.GlobalCompletionPercent;
        GlobalRingView.Invalidate();
    }
}
