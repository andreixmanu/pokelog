using System.Windows.Controls;
using PokeLog.ViewModels;

namespace PokeLog.Views;

public partial class MilestonesPage : Page
{
    public MilestonesViewModel ViewModel { get; }

    public MilestonesPage(MilestonesViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }
}
