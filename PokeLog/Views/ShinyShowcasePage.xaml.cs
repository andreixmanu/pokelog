using System.Windows.Controls;
using PokeLog.ViewModels;

namespace PokeLog.Views;

public partial class ShinyShowcasePage : Page
{
    public ShinyShowcaseViewModel ViewModel { get; }

    public ShinyShowcasePage(ShinyShowcaseViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }
}
