using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public sealed record SecondScreenContext(MainViewModel Main, DualScreenViewModel DualScreen);

public partial class SecondScreenPage : ContentPage
{
    public SecondScreenContext Context { get; }

    public SecondScreenPage(MainViewModel mainViewModel, DualScreenViewModel dualScreenViewModel)
    {
        Context = new SecondScreenContext(mainViewModel, dualScreenViewModel);
        BindingContext = Context;
        InitializeComponent();
    }
}
