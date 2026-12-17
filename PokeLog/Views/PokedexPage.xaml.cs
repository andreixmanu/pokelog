using System.Windows;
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

    private void DexGridList_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0)
            return;

        int cols = Math.Max(4, (int)((e.NewSize.Width - 24) / 132));
        ViewModel.SetColumns(cols);
    }
}
