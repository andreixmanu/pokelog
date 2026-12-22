using PokeLog.Android.Controls;
using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class OverviewPage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly CompletionRingDrawable _ringDrawable = new();
    private readonly SecondScreenClaim _screenClaim;

    public OverviewPage(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        _screenClaim = mainViewModel.DualScreen.Routes.CreateClaim(SecondScreenOwner.Overview);
        BindingContext = mainViewModel;
        InitializeComponent();

        OverviewRingView.Drawable = _ringDrawable;
        UpdateRing();

        mainViewModel.Overview.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(OverviewViewModel.CompletionPercent))
                MainThread.BeginInvokeOnMainThread(UpdateRing);
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _screenClaim.Activate();
        TabBar.Show();
    }

    protected override void OnDisappearing()
    {
        _screenClaim.Release();
        base.OnDisappearing();
    }

    private void PageScrollView_Scrolled(object? sender, ScrolledEventArgs e) =>
        TabBar.ReportScroll(e.ScrollY);

    private async void PartyCard_Tapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: PokeLog.Models.PartyMember member } && !member.IsEgg && member.SpeciesId > 0)
        {
            await PokemonDetailModalPage.ShowAsync(
                this,
                _mainViewModel,
                member.SpeciesId,
                _mainViewModel.Overview.Trainer?.GameVersionName,
                preferredBox: 0,
                preferredSlot: member.Slot - 1);
        }
    }

    private void UpdateRing()
    {
        _ringDrawable.Percent = _mainViewModel.Overview.CompletionPercent;
        OverviewRingView.Invalidate();
    }
}
