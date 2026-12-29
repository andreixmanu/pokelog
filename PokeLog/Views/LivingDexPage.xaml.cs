using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PokeLog.Models;
using PokeLog.ViewModels;

namespace PokeLog.Views;

public partial class LivingDexPage : Page
{
    public LivingDexViewModel ViewModel { get; }

    public LivingDexPage(LivingDexViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    private void LivingDexGridList_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0)
            return;

        int cols = Math.Max(4, (int)((e.NewSize.Width - 24) / 132));
        ViewModel.SetColumns(cols);

        if (ViewModel.SelectedEntry is { } selected)
        {
            var row = ViewModel.Rows.FirstOrDefault(r => r.Items.Any(i => i.Entry.SpeciesId == selected.SpeciesId));
            if (row is not null)
                LivingDexGridList.ScrollIntoView(row);
        }
    }

    private void DexTile_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: LivingDexEntry entry })
            ViewModel.SelectEntryCommand.Execute(entry);
    }
}
