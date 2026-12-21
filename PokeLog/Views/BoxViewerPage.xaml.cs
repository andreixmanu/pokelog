using System.Windows.Controls;
using PokeLog.ViewModels;

namespace PokeLog.Views;

public partial class BoxViewerPage : Page
{
    public BoxViewerViewModel ViewModel { get; }

    public BoxViewerPage(BoxViewerViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }
}
