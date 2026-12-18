using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class LivingDexPage : ContentPage
{
    private readonly LivingDexViewModel _viewModel;

    public LivingDexPage(MainViewModel mainViewModel)
    {
        _viewModel = mainViewModel.LivingDex;
        BindingContext = _viewModel;
        InitializeComponent();
    }

    private void ToggleSpriteMode_Clicked(object? sender, EventArgs e)
    {
        _viewModel.UseBattleSprites = !_viewModel.UseBattleSprites;
    }
}
