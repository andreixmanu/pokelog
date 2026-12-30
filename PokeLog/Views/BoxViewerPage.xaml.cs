using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PokeLog.Models;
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

    private void BoxSlot_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: BoxSearchItem item })
            ViewModel.SelectPokemonCommand.Execute(item);
    }
}
