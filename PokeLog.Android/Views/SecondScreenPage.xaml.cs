using CommunityToolkit.Mvvm.ComponentModel;
using PokeLog.DualScreen;
using PokeLog.ViewModels;

namespace PokeLog.Android.Views;

public sealed partial class SecondScreenContext : ObservableObject
{
    public MainViewModel Main { get; }
    public DualScreenViewModel DualScreen { get; }

    public bool IsProfileOrIdle => DualScreen.CurrentOwner is SecondScreenOwner.Profile or SecondScreenOwner.Idle;

    public SecondScreenContext(MainViewModel main, DualScreenViewModel dualScreen)
    {
        Main = main;
        DualScreen = dualScreen;
        DualScreen.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DualScreenViewModel.CurrentOwner))
                OnPropertyChanged(nameof(IsProfileOrIdle));
        };
    }
}

public partial class SecondScreenPage : ContentPage
{
    public SecondScreenPage(MainViewModel mainViewModel, DualScreenViewModel dualScreenViewModel)
    {
        BindingContext = new SecondScreenContext(mainViewModel, dualScreenViewModel);
        InitializeComponent();
    }
}
