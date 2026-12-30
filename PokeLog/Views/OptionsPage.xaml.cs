using System.Windows.Controls;
using PokeLog.ViewModels;

namespace PokeLog.Views;

public partial class OptionsPage : Page
{
    public OptionsPage(OptionsViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
