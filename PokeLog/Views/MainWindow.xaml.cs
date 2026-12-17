using System.IO;
using System.Windows;
using System.Windows.Threading;
using PokeLog.ViewModels;
using Wpf.Ui.Abstractions;
using Wpf.Ui.Controls;

namespace PokeLog.Views;

public partial class MainWindow : FluentWindow
{
    public MainViewModel ViewModel { get; }

    private readonly OverviewPage _overviewPage;
    private readonly PokedexPage _pokedexPage;
    private readonly MilestonesPage _milestonesPage;

    public MainWindow()
    {
        ViewModel = new MainViewModel();
        DataContext = ViewModel;

        _overviewPage = new OverviewPage(ViewModel.Overview);
        _pokedexPage = new PokedexPage(ViewModel.Pokedex);
        _milestonesPage = new MilestonesPage(ViewModel.Milestones);

        InitializeComponent();

        RootNavigation.SetPageProviderService(new PokeLogPageProvider(
            _overviewPage,
            _pokedexPage,
            _milestonesPage));

        ViewModel.SaveLoaded += (_, _) => NavigateToOverviewSafe();

        Loaded += (_, _) =>
        {
            if (ViewModel.HasSave)
                NavigateToOverviewSafe();
        };
    }

    /// <summary>
    /// Navigates to OverviewPage only after the collapsed ActiveSaveShell has become visible
    /// and RootNavigation has applied its ControlTemplate (initializing NavigationViewContentPresenter).
    /// </summary>
    private void NavigateToOverviewSafe()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            try
            {
                if (!ViewModel.HasSave)
                    return;

                ActiveSaveShell.UpdateLayout();
                RootNavigation.ApplyTemplate();
                RootNavigation.Navigate(typeof(OverviewPage));
            }
            catch (Exception ex)
            {
                ViewModel.ErrorMessage = $"Failed to open Overview view: {ex.Message}";
            }
        });
    }

    private void Window_PreviewDragEnter(object sender, DragEventArgs e)
    {
        UpdateDragState(e);
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        UpdateDragState(e);
    }

    private void Window_PreviewDragLeave(object sender, DragEventArgs e)
    {
        ViewModel.IsDragOver = false;
    }

    private void Window_PreviewDrop(object sender, DragEventArgs e)
    {
        ViewModel.IsDragOver = false;

        if (ExtractFirstSupportedSaveFile(e.Data) is string savePath)
        {
            e.Handled = true;
            ViewModel.LoadSaveFile(savePath);
        }
        else if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Handled = true;
            ViewModel.ErrorMessage = "Unsupported file extension. Please drop a Pokémon HeartGold .sav or .dsv file.";
        }
    }

    private void UpdateDragState(DragEventArgs e)
    {
        if (ExtractFirstSupportedSaveFile(e.Data) is not null || e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            ViewModel.IsDragOver = true;
        }
        else
        {
            e.Effects = DragDropEffects.None;
            ViewModel.IsDragOver = false;
        }

        e.Handled = true;
    }

    private static string? ExtractFirstSupportedSaveFile(IDataObject data)
    {
        if (!data.GetDataPresent(DataFormats.FileDrop))
            return null;

        if (data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
            return null;

        foreach (string path in files)
        {
            string ext = Path.GetExtension(path);
            if (ext.Equals(".sav", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".dsv", StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }
        }

        return null;
    }

    private sealed class PokeLogPageProvider(
        OverviewPage overview,
        PokedexPage pokedex,
        MilestonesPage milestones) : INavigationViewPageProvider
    {
        public object? GetPage(Type pageType)
        {
            if (pageType == typeof(OverviewPage)) return overview;
            if (pageType == typeof(PokedexPage)) return pokedex;
            if (pageType == typeof(MilestonesPage)) return milestones;
            return null;
        }
    }
}
