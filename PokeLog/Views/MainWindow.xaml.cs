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
    private readonly OptionsPage _optionsPage;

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
        _optionsPage = new OptionsPage(ViewModel.Options);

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
        ApplyAccentTheme(ViewModel.ActiveAccentHex);

        RootNavigation.SetPageProviderService(new PokeLogPageProvider(
            _profilePage,
            _livingDexPage,
            _originDexPage,
            _shinyShowcasePage,
            _boxViewerPage,
            _overviewPage,
            _pokedexPage,
            _milestonesPage,
            _optionsPage));

        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        ViewModel.SaveLoaded += ViewModel_SaveLoaded;
        ViewModel.NavigationRequested += ViewModel_NavigationRequested;

        Deactivated += (_, _) => ViewModel.IsDragOver = false;
        Loaded += (_, _) =>
        {
            NavigateSafe(ViewModel.HasSave ? typeof(OverviewPage) : typeof(ProfilePage));
            if (ViewModel.HasStatusMessage)
                ShowToast();
        };
    }

    protected override void OnClosed(EventArgs e)
    {
        _toastTimer.Stop();
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        ViewModel.SaveLoaded -= ViewModel_SaveLoaded;
        ViewModel.NavigationRequested -= ViewModel_NavigationRequested;
        ViewModel.Dispose();
        base.OnClosed(e);
    }

    private void ViewModel_SaveLoaded(object? sender, EventArgs e) => NavigateSafe(typeof(OverviewPage));

    private void ViewModel_NavigationRequested(object? sender, MainNavTarget target) => NavigateSafe(target switch
    {
        MainNavTarget.Profile => typeof(ProfilePage),
        MainNavTarget.LivingDex => typeof(LivingDexPage),
        MainNavTarget.OriginDex => typeof(OriginDexPage),
        MainNavTarget.ShinyShowcase => typeof(ShinyShowcasePage),
        MainNavTarget.BoxViewer => typeof(BoxViewerPage),
        MainNavTarget.Overview => typeof(OverviewPage),
        MainNavTarget.Pokedex => typeof(PokedexPage),
        MainNavTarget.Milestones => typeof(MilestonesPage),
        MainNavTarget.Options => typeof(OptionsPage),
        _ => typeof(ProfilePage),
    });

    private bool _suppressStatusClearedHide;

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.ActiveAccentHex))
        {
            if (Dispatcher.CheckAccess())
                ApplyAccentTheme(ViewModel.ActiveAccentHex);
            else
                Dispatcher.Invoke(() => ApplyAccentTheme(ViewModel.ActiveAccentHex));
            return;
        }

        if (e.PropertyName != nameof(MainViewModel.StatusMessage))
            return;

        if (Dispatcher.CheckAccess())
            HandleStatusMessageChanged();
        else
            Dispatcher.BeginInvoke(HandleStatusMessageChanged);
    }

    private void HandleStatusMessageChanged()
    {
        if (ViewModel.HasStatusMessage)
            ShowToast();
        else if (!_suppressStatusClearedHide && ToastHost.Visibility == Visibility.Visible)
            HideToast(clearStatusMessage: false);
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

        ToastMessageText.Text = ViewModel.StatusMessage ?? string.Empty;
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

        if (clearStatusMessage && ViewModel.HasStatusMessage)
        {
            _suppressStatusClearedHide = true;
            try { ViewModel.StatusMessage = null; }
            finally { _suppressStatusClearedHide = false; }
        }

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
            e.Handled = true;
        }
        else
        {
            ViewModel.IsDragOver = false;
        }
    }

    private static string? ExtractFirstSupportedSaveFile(IDataObject data)
    {
        if (!data.GetDataPresent(DataFormats.FileDrop))
            return null;

        if (data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
            return null;

        foreach (string path in files)
        {
            if (!File.Exists(path))
                continue;

            string ext = Path.GetExtension(path);
            if (ext.Equals(".sav", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".dsv", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".bin", StringComparison.OrdinalIgnoreCase)
                || Path.GetFileName(path).Equals("main", StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }

            if (string.IsNullOrEmpty(ext))
            {
                try
                {
                    long len = new FileInfo(path).Length;
                    if (len > 0 && len <= PokeLog.Services.PokemonSaveService.MaxSaveFileBytes)
                        return path;
                }
                catch
                {
                    // Ignore inaccessible file metadata.
                }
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
            if (!File.Exists(path))
                continue;

            string ext = Path.GetExtension(path);
            foreach (string candidate in extensions)
            {
                if (ext.Equals(candidate, StringComparison.OrdinalIgnoreCase))
                    return path;
            }
        }

        return null;
    }

    private static void ApplyAccentTheme(string hex)
    {
        if (Application.Current is null)
            return;

        System.Windows.Media.Color color;
        try
        {
            color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            color = System.Windows.Media.Color.FromRgb(0xE5, 0xB5, 0x52);
        }

        var muted = System.Windows.Media.Color.FromArgb(0x24, color.R, color.G, color.B);
        var selected = System.Windows.Media.Color.FromArgb(0x55, color.R, color.G, color.B);
        var resources = Application.Current.Resources;
        resources["HeartGoldAccentColor"] = color;
        resources["HeartGoldMutedColor"] = muted;
        resources["HeartGoldSelectedColor"] = selected;

        if (resources["HeartGoldAccentBrush"] is System.Windows.Media.SolidColorBrush accentBrush && !accentBrush.IsFrozen)
            accentBrush.Color = color;
        else
            resources["HeartGoldAccentBrush"] = new System.Windows.Media.SolidColorBrush(color);

        if (resources["HeartGoldMutedBrush"] is System.Windows.Media.SolidColorBrush mutedBrush && !mutedBrush.IsFrozen)
            mutedBrush.Color = muted;
        else
            resources["HeartGoldMutedBrush"] = new System.Windows.Media.SolidColorBrush(muted);

        if (resources["HeartGoldSelectedBrush"] is System.Windows.Media.SolidColorBrush selectedBrush && !selectedBrush.IsFrozen)
            selectedBrush.Color = selected;
        else
            resources["HeartGoldSelectedBrush"] = new System.Windows.Media.SolidColorBrush(selected);
    }

    private sealed class PokeLogPageProvider(
        ProfilePage profile,
        LivingDexPage livingDex,
        OriginDexPage originDex,
        ShinyShowcasePage shinyShowcase,
        BoxViewerPage boxViewer,
        OverviewPage overview,
        PokedexPage pokedex,
        MilestonesPage milestones,
        OptionsPage options) : INavigationViewPageProvider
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
            if (pageType == typeof(OptionsPage)) return options;
            return null;
        }
    }
}
