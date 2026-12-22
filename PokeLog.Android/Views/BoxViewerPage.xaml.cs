using PokeLog.DualScreen;
using PokeLog.Models;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class BoxViewerPage : ContentPage
{
    private readonly MainViewModel _mainViewModel;
    private readonly BoxViewerViewModel _viewModel;
    private readonly DualScreenViewModel _dualScreen;
    private readonly SecondScreenClaim _screenClaim;

    public BoxViewerPage(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        _viewModel = mainViewModel.BoxViewer;
        _dualScreen = mainViewModel.DualScreen;
        _screenClaim = _dualScreen.Routes.CreateClaim(SecondScreenOwner.BoxViewer);

        BindingContext = _viewModel;
        InitializeComponent();
        InlineDetailsContainer.BindingContext = _dualScreen;

        SyncLayout();
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(BoxViewerViewModel.BoxColumns))
                MainThread.BeginInvokeOnMainThread(() => UpdateGridSpans(Width, Height));
        };
        _dualScreen.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(DualScreenViewModel.IsDualScreenActive)
                or nameof(DualScreenViewModel.Metrics))
            {
                MainThread.BeginInvokeOnMainThread(SyncLayout);
            }
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _screenClaim.Activate();
        TabBar.Show();
        SyncLayout();
    }

    protected override void OnDisappearing()
    {
        _screenClaim.Release();
        base.OnDisappearing();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        UpdateGridSpans(width, height);
    }

    private void BoxCollection_Scrolled(object? sender, ItemsViewScrolledEventArgs e) =>
        TabBar.ReportScroll(e.VerticalOffset);

    private void DetailsScrollView_Scrolled(object? sender, ScrolledEventArgs e) =>
        TabBar.ReportScroll(e.ScrollY);

    private void SyncLayout()
    {
        InlineDetailsContainer.IsVisible = false;
        UpdateGridSpans(Width, Height);
    }

    private void UpdateGridSpans(double width, double height)
    {
        if (width <= 0 || height <= 0)
            return;

        int boxSpan = Math.Max(1, _dualScreen.IsDualScreenActive || width > height
            ? _viewModel.BoxColumns
            : (width >= 360 ? Math.Min(_viewModel.BoxColumns, 5) : 3));
        if (BoxGridLayout.Span != boxSpan)
            BoxGridLayout.Span = boxSpan;

        int resultsSpan = width > height && width > 500 ? 2 : 1;
        if (ResultsGridLayout.Span != resultsSpan)
            ResultsGridLayout.Span = resultsSpan;
    }

    private async void BoxSlot_Tapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: BoxSlotView { Pokemon: { } pk } })
        {
            if (_dualScreen.IsDualScreenActive)
                _dualScreen.SelectBoxItemCommand.Execute(pk);
            await PokemonDetailModalPage.ShowAsync(this, _mainViewModel, pk.SpeciesId, pk.SaveGameName, pk.Box, pk.Slot);
        }
    }

    private async void SearchResult_Tapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: BoxSearchItem item })
        {
            if (_dualScreen.IsDualScreenActive)
                _dualScreen.SelectBoxItemCommand.Execute(item);
            await PokemonDetailModalPage.ShowAsync(this, _mainViewModel, item.SpeciesId, item.SaveGameName, item.Box, item.Slot);
        }
    }
}
