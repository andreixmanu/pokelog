using PokeLog.Android.Controls;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class OverviewPage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly CompletionRingDrawable _ringDrawable = new();

    public OverviewPage(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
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

    private void UpdateRing()
    {
        _ringDrawable.Percent = _mainViewModel.Overview.CompletionPercent;
        OverviewRingView.Invalidate();
    }
}
