using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public partial class OptionsPage : ContentPage
{
    private readonly MainViewModel _mainViewModel;

    public OptionsPage(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        BindingContext = mainViewModel.Options;
        InitializeComponent();
    }

    public void ActivateTab()
    {
        _mainViewModel.DualScreen.Routes.SetPrimary(PokeLog.DualScreen.SecondScreenOwner.Profile);
    }

    public void DeactivateTab() { }
}
