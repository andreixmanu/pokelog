using PokeLog.Android.Services;
using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class MilestonesPage : ContentPage
{
    private readonly MilestonesViewModel _viewModel;
    private readonly DualScreenViewModel _dualScreen;
    private readonly TabBarVisibilityService _tabBarVisibility;
    private readonly SecondScreenClaim _screenClaim;
    private double _lastScrollY;

    public MilestonesPage(MainViewModel mainViewModel, TabBarVisibilityService tabBarVisibility)
    {
        _viewModel = mainViewModel.Milestones;
        _dualScreen = mainViewModel.DualScreen;
        _tabBarVisibility = tabBarVisibility;
        _screenClaim = _dualScreen.Routes.CreateClaim(SecondScreenOwner.Milestones);

        BindingContext = _viewModel;
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _screenClaim.Activate();
        _tabBarVisibility.Show();

        if (_dualScreen.SelectedMilestoneCategory is null && _viewModel.Categories.Count > 0)
            _dualScreen.SelectMilestoneCategoryCommand.Execute(_viewModel.Categories[0]);
    }

    protected override void OnDisappearing()
    {
        _screenClaim.Release();
        base.OnDisappearing();
    }

    private void PageScrollView_Scrolled(object? sender, ScrolledEventArgs e)
    {
        _tabBarVisibility.ReportScrollOffset(e.ScrollY, ref _lastScrollY);
    }

    private void ToggleRemaining_Clicked(object? sender, EventArgs e)
    {
        _viewModel.ShowIncompleteOnly = !_viewModel.ShowIncompleteOnly;
    }

    private void CategoryHeader_Tapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: MilestoneCategoryGroupViewModel group })
        {
            _dualScreen.SelectMilestoneCategoryCommand.Execute(group);
            if (!_dualScreen.IsDualScreenActive)
                group.IsExpanded = !group.IsExpanded;
        }
    }
}
