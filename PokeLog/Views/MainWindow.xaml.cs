using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using PokeLog.Desktop.Services;
using PokeLog.ViewModels;
using Wpf.Ui.Abstractions;
using Wpf.Ui.Controls;

namespace PokeLog.Views;

public partial class MainWindow : FluentWindow
{
    public MainViewModel ViewModel { get; }

    private readonly ProfilePage _profilePage;
    private readonly LivingDexPage _livingDexPage;
    private readonly OriginDexPage _originDexPage;
    private readonly ShinyShowcasePage _shinyShowcasePage;
    private readonly BoxViewerPage _boxViewerPage;
    private readonly OverviewPage _overviewPage;
    private readonly PokedexPage _pokedexPage;
    private readonly MilestonesPage _milestonesPage;

    private readonly DispatcherTimer _toastTimer;
    private int _toastGeneration;

    public MainWindow()
    {
        ViewModel = new MainViewModel(new WpfSaveFilePicker());
        DataContext = ViewModel;

        _profilePage = new ProfilePage(ViewModel.Profile);
        _livingDexPage = new LivingDexPage(ViewModel.LivingDex);
        _originDexPage = new OriginDexPage(ViewModel.OriginDex);
        _shinyShowcasePage = new ShinyShowcasePage(ViewModel.ShinyShowcase);
        _boxViewerPage = new BoxViewerPage(ViewModel.BoxViewer);
        _overviewPage = new OverviewPage(ViewModel.Overview);
        _pokedexPage = new PokedexPage(ViewModel.Pokedex);
        _milestonesPage = new MilestonesPage(ViewModel.Milestones);

        _toastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(3500),
        };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            HideToast(clearStatusMessage: true);
        };

        InitializeComponent();

        RootNavigation.SetPageProviderService(new PokeLogPageProvider(
            _profilePage,
            _livingDexPage,
            _originDexPage,
            _shinyShowcasePage,
            _boxViewerPage,
            _overviewPage,
            _pokedexPage,
            _milestonesPage));

        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        ViewModel.SaveLoaded += (_, _) => NavigateSafe(typeof(OverviewPage));
        ViewModel.NavigationRequested += (_, target) => NavigateSafe(target switch
        {
            MainNavTarget.Profile => typeof(ProfilePage),
            MainNavTarget.LivingDex => typeof(LivingDexPage),
            MainNavTarget.OriginDex => typeof(OriginDexPage),
            MainNavTarget.ShinyShowcase => typeof(ShinyShowcasePage),
            MainNavTarget.BoxViewer => typeof(BoxViewerPage),
            MainNavTarget.Overview => typeof(OverviewPage),
            MainNavTarget.Pokedex => typeof(PokedexPage),
            MainNavTarget.Milestones => typeof(MilestonesPage),
            _ => typeof(ProfilePage),
        });

        Loaded += (_, _) =>
        {
            NavigateSafe(ViewModel.HasSave ? typeof(OverviewPage) : typeof(ProfilePage));
            if (ViewModel.HasStatusMessage)
                ShowToast();
        };
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.StatusMessage))
            return;

        Dispatcher.BeginInvoke(() =>
        {
            if (ViewModel.HasStatusMessage)
                ShowToast();
            else if (ToastHost.Visibility == Visibility.Visible)
                HideToast(clearStatusMessage: false);
        });
    }

    private void ToastDismiss_Click(object sender, RoutedEventArgs e)
    {
        _toastTimer.Stop();
        HideToast(clearStatusMessage: true);
    }

    private void ShowToast()
    {
        _toastTimer.Stop();
        _toastGeneration++;

        ToastHost.Visibility = Visibility.Visible;

        var fadeIn = new DoubleAnimation
        {
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        var slideIn = new DoubleAnimation
        {
            To = 0.0,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };

        ToastHost.BeginAnimation(OpacityProperty, fadeIn);
        ToastTranslate.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, slideIn);

        _toastTimer.Start();
    }

    private void HideToast(bool clearStatusMessage)
    {
        int generation = ++_toastGeneration;

        var fadeOut = new DoubleAnimation
        {
            To = 0.0,
            Duration = TimeSpan.FromMilliseconds(220),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
        };
        var slideOut = new DoubleAnimation
        {
            To = 6.0,
            Duration = TimeSpan.FromMilliseconds(220),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
        };

        fadeOut.Completed += (_, _) =>
        {
            if (_toastGeneration != generation)
                return;

            ToastHost.Visibility = Visibility.Collapsed;
            if (clearStatusMessage && ViewModel.HasStatusMessage)
                ViewModel.StatusMessage = null;
        };

        ToastHost.BeginAnimation(OpacityProperty, fadeOut);
        ToastTranslate.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, slideOut);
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
        else if (ExtractFirstSupportedSaveFile(e.Data) is string savePath)
        {
            e.Handled = true;
            ViewModel.LoadSaveFile(savePath);
        }
        else if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Handled = true;
            ViewModel.ErrorMessage = "Unsupported file extension. Please drop a Pokémon .sav, .dsv, or 3DS main save, or a .pkl profile backup.";
        }
    }

    private void UpdateDragState(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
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
            if (ext.Equals(".sav", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".dsv", StringComparison.OrdinalIgnoreCase)
                || Path.GetFileName(path).Equals("main", StringComparison.OrdinalIgnoreCase)
                || (string.IsNullOrEmpty(ext) && File.Exists(path) && new FileInfo(path).Length is 415_232 or 483_328))
            {
                return path;
            }
        }

        return null;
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
        OriginDexPage originDex,
        ShinyShowcasePage shinyShowcase,
        BoxViewerPage boxViewer,
        OverviewPage overview,
        PokedexPage pokedex,
        MilestonesPage milestones) : INavigationViewPageProvider
    {
        public object? GetPage(Type pageType)
        {
            if (pageType == typeof(ProfilePage)) return profile;
            if (pageType == typeof(LivingDexPage)) return livingDex;
            if (pageType == typeof(OriginDexPage)) return originDex;
            if (pageType == typeof(ShinyShowcasePage)) return shinyShowcase;
            if (pageType == typeof(BoxViewerPage)) return boxViewer;
            if (pageType == typeof(OverviewPage)) return overview;
            if (pageType == typeof(PokedexPage)) return pokedex;
            if (pageType == typeof(MilestonesPage)) return milestones;
            return null;
        }
    }
}
