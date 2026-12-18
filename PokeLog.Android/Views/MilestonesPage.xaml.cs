using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class MilestonesPage : ContentPage
{
    private readonly MilestonesViewModel _viewModel;

    public MilestonesPage(MainViewModel mainViewModel)
    {
        _viewModel = mainViewModel.Milestones;
        BindingContext = _viewModel;
        InitializeComponent();
    }

    private void ToggleRemaining_Clicked(object? sender, EventArgs e)
    {
        _viewModel.ShowIncompleteOnly = !_viewModel.ShowIncompleteOnly;
    }

    private void CategoryHeader_Tapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: MilestoneCategoryGroupViewModel group })
            group.IsExpanded = !group.IsExpanded;
    }
}
