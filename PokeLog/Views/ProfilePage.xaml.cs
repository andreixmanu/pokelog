using System.Windows.Controls;
using System.Windows.Input;
using PokeLog.ViewModels;

namespace PokeLog.Views;

public partial class ProfilePage : Page
{
    public ProfileViewModel ViewModel { get; }

    public ProfilePage(ProfileViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    private void LivingDexStatTile_Click(object sender, MouseButtonEventArgs e)
    {
        ViewModel.OpenLivingDexCommand.Execute(null);
    }
}
