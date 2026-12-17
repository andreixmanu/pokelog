using System.Windows.Controls;
using PokeLog.ViewModels;

namespace PokeLog.Views;

public partial class OverviewPage : Page
{
    public OverviewViewModel ViewModel { get; }

    public OverviewPage(OverviewViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }
}
