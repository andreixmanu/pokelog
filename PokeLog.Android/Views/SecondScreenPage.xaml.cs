using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public sealed record SecondScreenContext(MainViewModel Main, DualScreenViewModel DualScreen);

public partial class SecondScreenPage : ContentPage
{
    public SecondScreenPage(MainViewModel mainViewModel, DualScreenViewModel dualScreenViewModel)
    {
        BindingContext = new SecondScreenContext(mainViewModel, dualScreenViewModel);
        InitializeComponent();
    }
}
