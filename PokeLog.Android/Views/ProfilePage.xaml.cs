using PokeLog.Android.Controls;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class ProfilePage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly CompletionRingDrawable _ringDrawable = new();

    public ProfilePage(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        BindingContext = mainViewModel;
        InitializeComponent();

        GlobalRingView.Drawable = _ringDrawable;
        UpdateRing();

        mainViewModel.Profile.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProfileViewModel.GlobalCompletionPercent))
                MainThread.BeginInvokeOnMainThread(UpdateRing);
        };
    }

    private void UpdateRing()
    {
        _ringDrawable.Percent = _mainViewModel.Profile.GlobalCompletionPercent;
        GlobalRingView.Invalidate();
    }
}
