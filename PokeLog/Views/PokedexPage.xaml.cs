using System.Windows.Controls;
using PokeLog.ViewModels;

namespace PokeLog.Views;

public partial class PokedexPage : Page
{
    public PokedexViewModel ViewModel { get; }

    public PokedexPage(PokedexViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }
}
