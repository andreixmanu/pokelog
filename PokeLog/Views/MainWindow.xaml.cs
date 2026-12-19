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

    private readonly ProfilePage _profilePage;
    private readonly LivingDexPage _livingDexPage;
    private readonly OverviewPage _overviewPage;
    private readonly PokedexPage _pokedexPage;
    private readonly MilestonesPage _milestonesPage;

    public MainWindow()
    {
        ViewModel = new MainViewModel();
        DataContext = ViewModel;

        _profilePage = new ProfilePage(ViewModel.Profile);
        _livingDexPage = new LivingDexPage(ViewModel.LivingDex);
        _overviewPage = new OverviewPage(ViewModel.Overview);
        _pokedexPage = new PokedexPage(ViewModel.Pokedex);
        _milestonesPage = new MilestonesPage(ViewModel.Milestones);

        InitializeComponent();

        RootNavigation.SetPageProviderService(new PokeLogPageProvider(
            _profilePage,
            _livingDexPage,
            _overviewPage,
            _pokedexPage,
            _milestonesPage));

        ViewModel.SaveLoaded += (_, _) => NavigateSafe(typeof(OverviewPage));
        ViewModel.NavigationRequested += (_, target) => NavigateSafe(target switch
        {
            MainNavTarget.Profile => typeof(ProfilePage),
            MainNavTarget.LivingDex => typeof(LivingDexPage),
            MainNavTarget.Overview => typeof(OverviewPage),
            MainNavTarget.Pokedex => typeof(PokedexPage),
            MainNavTarget.Milestones => typeof(MilestonesPage),
            _ => typeof(ProfilePage),
        });

        Loaded += (_, _) =>
        {
            NavigateSafe(ViewModel.HasSave ? typeof(OverviewPage) : typeof(ProfilePage));
        };
    }

    private void NavigateSafe(Type pageType)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            try
            {
                RootNavigation.ApplyTemplate();
                RootNavigation.Navigate(pageType);
            }
            catch (Exception ex)
            {
                ViewModel.ErrorMessage = $"Failed to open view: {ex.Message}";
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
        Point pos = e.GetPosition(this);
        if (pos.X <= 0 || pos.Y <= 0 || pos.X >= ActualWidth || pos.Y >= ActualHeight)
            ViewModel.IsDragOver = false;
    }

    private void Window_PreviewDrop(object sender, DragEventArgs e)
    {
        ViewModel.IsDragOver = false;

        if (ExtractFirstFileWithExtensions(e.Data, ".pkl") is string backupPath)
        {
            e.Handled = true;
            ViewModel.ImportProfileBackupFile(backupPath);
        }
        else if (ExtractFirstFileWithExtensions(e.Data, ".sav", ".dsv") is string savePath)
        {
            e.Handled = true;
            ViewModel.LoadSaveFile(savePath);
        }
        else if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Handled = true;
            ViewModel.ErrorMessage = "Unsupported file extension. Please drop a Pokémon .sav/.dsv save or a .pkl profile backup.";
        }
    }

    private void UpdateDragState(DragEventArgs e)
    {
        if (ExtractFirstFileWithExtensions(e.Data, ".sav", ".dsv", ".pkl") is not null
            || e.Data.GetDataPresent(DataFormats.FileDrop))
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

    private static string? ExtractFirstFileWithExtensions(IDataObject data, params string[] extensions)
    {
        if (!data.GetDataPresent(DataFormats.FileDrop))
            return null;

        if (data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
            return null;

        foreach (string path in files)
        {
            string ext = Path.GetExtension(path);
            foreach (string candidate in extensions)
            {
                if (ext.Equals(candidate, StringComparison.OrdinalIgnoreCase))
                    return path;
            }
        }

        return null;
    }

    private sealed class PokeLogPageProvider(
        ProfilePage profile,
        LivingDexPage livingDex,
        OverviewPage overview,
        PokedexPage pokedex,
        MilestonesPage milestones) : INavigationViewPageProvider
    {
        public object? GetPage(Type pageType)
        {
            if (pageType == typeof(ProfilePage)) return profile;
            if (pageType == typeof(LivingDexPage)) return livingDex;
            if (pageType == typeof(OverviewPage)) return overview;
            if (pageType == typeof(PokedexPage)) return pokedex;
            if (pageType == typeof(MilestonesPage)) return milestones;
            return null;
        }
    }
}
