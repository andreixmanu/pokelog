using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Hardware.Display;
using Android.OS;
using Android.Util;
using Android.Views;
using Microsoft.Maui.Platform;
using PokeLog.Android.Services;
using PokeLog.Android.Views;
using PokeLog.DualScreen;
using AndroidDisplay = Android.Views.Display;

namespace PokeLog.Android.Platforms.Android;

/// <summary>
/// Hosts PokéLog's companion <see cref="SecondScreenPage"/> inside an <see cref="Presentation"/>
/// bound to a dual-screen handheld's secondary physical display (AYN Thor, Anbernic RG DDS,
/// Anbernic RG DS, AYANEO Flip/Pocket DS, Retroid dual-screen, or Debug emulator overlay).
/// </summary>
public sealed class AndroidSecondaryDisplayHost : ISecondaryDisplay, IDisposable
{
    private static readonly string[] VirtualDisplayKeywords =
    [
        "virtual", "overlay", "cast", "wifi", "wireless", "ready for", "dex", "mirror", "record",
    ];

    private static readonly string[] DualScreenManufacturers =
    [
        "AYN", "AYANEO", "Retroid", "Anbernic",
    ];

    private readonly IServiceProvider _services;
    private readonly SecondScreenMode _mode;
    private readonly object _showGate = new();

    private PagePresentation? _presentation;
    private DisplayWaiter? _displayWaiter;
    private bool _resumeAfterActivityPause;

    public bool IsHardwareAvailable { get; private set; }
    public bool IsActive { get; private set; }
    public ScreenArrangement Arrangement { get; private set; } = ScreenArrangement.Unknown;
    public DisplayLayoutMetrics Metrics { get; private set; } = DualScreenLayout.ResolveMetrics(
        new ScreenPanel(0, 1080, 2400, 2.75),
        second: null,
        dualScreenActive: false);

    public event EventHandler? StateChanged;

    public AndroidSecondaryDisplayHost(IServiceProvider services, SecondScreenMode mode)
    {
        _services = services;
        _mode = mode;
    }

    public static bool IsDualScreenHandheld()
    {
        string manufacturer = Build.Manufacturer ?? string.Empty;
        string brand = Build.Brand ?? string.Empty;
        string model = Build.Model ?? string.Empty;

        foreach (string hint in DualScreenManufacturers)
        {
            if (manufacturer.Contains(hint, StringComparison.OrdinalIgnoreCase)
                || brand.Contains(hint, StringComparison.OrdinalIgnoreCase)
                || model.Contains(hint, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

#if DEBUG
        string hw = Build.Hardware ?? string.Empty;
        if (hw.Contains("ranchu", StringComparison.OrdinalIgnoreCase)
            || hw.Contains("goldfish", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
#endif

        return false;
    }

    public static bool LaunchedOnLowerScreen(Activity activity)
    {
        if (!IsDualScreenHandheld())
            return false;

        int ownId = GetActivityDisplayId(activity);
        return ownId != AndroidDisplay.DefaultDisplay;
    }

    public ValueTask ApplyPreferenceAsync(DisplayModePreference preference, CancellationToken ct = default)
    {
        _mode.Preference = preference;
        if (preference != DisplayModePreference.SingleScreen)
            _mode.DisabledThisSession = false;

        if (preference == DisplayModePreference.SingleScreen)
            return DismissAsync(ct);

        return ShowAsync(ct);
    }

    public async ValueTask ShowAsync(CancellationToken ct = default)
    {
        await MainThread.InvokeOnMainThreadAsync(() => ShowOnMainThread());
    }

    public async ValueTask DismissAsync(CancellationToken ct = default)
    {
        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            _resumeAfterActivityPause = false;
            UnregisterDisplayWaiter();
            lock (_showGate)
                DismissPresentationLocked();
            RefreshMetricsAndOrientation(active: false, secondDisplay: ResolveDisplay(Platform.CurrentActivity));
        });
    }

    public void SuspendForActivityPause()
    {
        RunOnMainThread(() =>
        {
            lock (_showGate)
            {
                // Do not rely on IsShowing — sleep can dismiss the Presentation before OnPause runs.
                _resumeAfterActivityPause |= _presentation is not null || _mode.WantsDualScreen(IsHardwareAvailable);
                UnregisterDisplayWaiter();
                DismissPresentationLocked();
                IsActive = false;
            }

            StateChanged?.Invoke(this, EventArgs.Empty);
        });
    }

    public void ResumeAfterActivityPause()
    {
        RunOnMainThread(() =>
        {
            var activity = Platform.CurrentActivity;
            var second = ResolveDisplay(activity);

            if (_mode.Preference == DisplayModePreference.SingleScreen || _mode.DisabledThisSession)
            {
                _resumeAfterActivityPause = false;
                UnregisterDisplayWaiter();
                RefreshMetricsAndOrientation(active: false, secondDisplay: second);
                return;
            }

            if (second is not null)
            {
                ShowOnMainThread();
                return;
            }

            // Secondary panel on dual-screen handhelds often powers back on slightly after OnResume.
            if (_resumeAfterActivityPause || _mode.Preference == DisplayModePreference.DualScreen)
                RegisterDisplayWaiter();

            RefreshMetricsAndOrientation(active: false, secondDisplay: null);
        });
    }

    private static void RunOnMainThread(Action action)
    {
        if (MainThread.IsMainThread)
            action();
        else
            MainThread.BeginInvokeOnMainThread(action);
    }

    public void Dispose()
    {
        RunOnMainThread(() =>
        {
            UnregisterDisplayWaiter();
            lock (_showGate)
                DismissPresentationLocked();
        });
    }

    private void ShowOnMainThread()
    {
        var activity = Platform.CurrentActivity;
        if (activity is null || activity.IsFinishing || activity.IsDestroyed)
            return;

        var secondDisplay = ResolveDisplay(activity);
        IsHardwareAvailable = secondDisplay is not null;

        if (!_mode.WantsDualScreen(IsHardwareAvailable) || secondDisplay is null)
        {
            lock (_showGate)
                DismissPresentationLocked();
            if (_mode.Preference == DisplayModePreference.DualScreen && !_mode.DisabledThisSession && secondDisplay is null)
                RegisterDisplayWaiter();
            RefreshMetricsAndOrientation(active: false, secondDisplay: secondDisplay);
            return;
        }

        UnregisterDisplayWaiter();

        lock (_showGate)
        {
            // Always recreate Presentation + page cleanly after any dismiss or display change.
            DismissPresentationLocked();

            try
            {
                RefreshMetricsAndOrientation(active: true, secondDisplay: secondDisplay, notify: false);

                var page = _services.GetRequiredService<SecondScreenPage>();
                var presentation = new PagePresentation(activity, secondDisplay, page, _services, OnPresentationDisplayRemoved);
                _presentation = presentation;
                presentation.Show();

                _resumeAfterActivityPause = true;
                IsActive = true;
            }
            catch (Exception)
            {
                _mode.DisabledThisSession = true;
                DismissPresentationLocked();
                RefreshMetricsAndOrientation(active: false, secondDisplay: secondDisplay, notify: false);
            }
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnPresentationDisplayRemoved()
    {
        RunOnMainThread(() =>
        {
            lock (_showGate)
                DismissPresentationLocked();

            var secondDisplay = ResolveDisplay(Platform.CurrentActivity);
            if (secondDisplay is null && _mode.Preference != DisplayModePreference.SingleScreen && !_mode.DisabledThisSession)
                RegisterDisplayWaiter();
            RefreshMetricsAndOrientation(active: false, secondDisplay: secondDisplay);
        });
    }

    private void DismissPresentationLocked()
    {
        if (_presentation is not null)
        {
            try
            {
                _presentation.DetachPage();
                if (_presentation.IsShowing)
                    _presentation.Dismiss();
            }
            catch
            {
                // Ignore WindowManager race if display already detached.
            }
            finally
            {
                _presentation.Dispose();
                _presentation = null;
            }
        }

        IsActive = false;
    }

    private void RefreshMetricsAndOrientation(bool active, AndroidDisplay? secondDisplay, bool notify = true)
    {
        var activity = Platform.CurrentActivity;
        IsHardwareAvailable = secondDisplay is not null;
        IsActive = active && secondDisplay is not null;

        var mainPanel = ReadPanel(GetActivityDisplay(activity), fallbackId: AndroidDisplay.DefaultDisplay);
        ScreenPanel? secondPanel = secondDisplay is not null ? ReadPanel(secondDisplay, secondDisplay.DisplayId) : null;

        Arrangement = secondPanel is not null
            ? DualScreenLayout.Arrange(mainPanel, secondPanel.Value)
            : ScreenArrangement.Unknown;

        Metrics = DualScreenLayout.ResolveMetrics(
            mainPanel,
            secondPanel,
            dualScreenActive: IsActive,
            manufacturer: Build.Manufacturer,
            model: Build.Model);

        UpdateActivityOrientation(activity);

        if (notify)
            StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateActivityOrientation(Activity? activity)
    {
        if (activity is null || activity.IsFinishing || activity.IsDestroyed)
            return;

        // Horizontal dual-screen handhelds (AYN Thor, Anbernic RG DDS, RG DS) use SensorLandscape;
        // single-screen phone mode unlocks vertical portrait / automatic rotation.
        var desired = IsActive || (_mode.Preference == DisplayModePreference.DualScreen && IsHardwareAvailable)
            ? ScreenOrientation.SensorLandscape
            : ScreenOrientation.Unspecified;

        if (activity.RequestedOrientation != desired)
        {
            try { activity.RequestedOrientation = desired; }
            catch { }
        }
    }

    private AndroidDisplay? ResolveDisplay(Activity? activity)
    {
        if (Platform.AppContext.GetSystemService(Context.DisplayService) is not DisplayManager manager)
            return null;

        int ownId = activity is not null ? GetActivityDisplayId(activity) : AndroidDisplay.DefaultDisplay;

        // Never treat the primary panel as a secondary screen if launched upside-down on lower panel.
        if (ownId != AndroidDisplay.DefaultDisplay && IsDualScreenHandheld())
            return null;

        var presentationDisplays = manager.GetDisplays(DisplayManager.DisplayCategoryPresentation);
        if (presentationDisplays is not null)
        {
            foreach (var d in presentationDisplays)
            {
                if (IsUsableSecondaryDisplay(d, ownId))
                    return d;
            }
        }

        if (IsDualScreenHandheld())
        {
            var allDisplays = manager.GetDisplays();
            if (allDisplays is not null)
            {
                foreach (var d in allDisplays)
                {
                    if (IsUsableSecondaryDisplay(d, ownId))
                        return d;
                }
            }
        }

        return null;
    }

    private static bool IsUsableSecondaryDisplay(AndroidDisplay? d, int ownId)
    {
        if (d is null)
            return false;
        if (d.DisplayId == ownId || d.DisplayId == AndroidDisplay.DefaultDisplay)
            return false;
        if (!d.IsValid || d.State == DisplayState.Off)
            return false;
        if ((d.Flags & DisplayFlags.Private) != 0)
            return false;

        string name = d.Name ?? string.Empty;
        bool isEmulator = false;
#if DEBUG
        string hw = Build.Hardware ?? string.Empty;
        isEmulator = hw.Contains("ranchu", StringComparison.OrdinalIgnoreCase)
            || hw.Contains("goldfish", StringComparison.OrdinalIgnoreCase);
#endif

        foreach (string keyword in VirtualDisplayKeywords)
        {
            if (isEmulator && keyword == "overlay")
                continue;
            if (name.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    private static ScreenPanel ReadPanel(AndroidDisplay? display, int fallbackId)
    {
        if (display is null)
            return new ScreenPanel(fallbackId, 1080, 2400, 2.75);

        int width = 0;
        int height = 0;
        double density = 2.0;

        try
        {
            var mode = display.GetMode();
            if (mode is not null && mode.PhysicalWidth > 0 && mode.PhysicalHeight > 0)
            {
                width = mode.PhysicalWidth;
                height = mode.PhysicalHeight;
            }
        }
        catch { }

        try
        {
            using var displayContext = Platform.AppContext.CreateDisplayContext(display);
            var dm = displayContext?.Resources?.DisplayMetrics;
            if (dm is not null)
            {
                if (dm.Density > 0.5f)
                    density = dm.Density;
                if (width <= 0 || height <= 0)
                {
                    width = dm.WidthPixels;
                    height = dm.HeightPixels;
                }
            }
        }
        catch { }

        if (width <= 0 || height <= 0)
        {
            width = 1080;
            height = 1920;
        }

        return new ScreenPanel(display.DisplayId, width, height, density);
    }

    private static AndroidDisplay? GetActivityDisplay(Activity? activity)
    {
        if (activity is null)
            return null;

        if (OperatingSystem.IsAndroidVersionAtLeast(30))
            return activity.Display;

        if (Platform.AppContext.GetSystemService(Context.DisplayService) is DisplayManager manager)
            return manager.GetDisplay(AndroidDisplay.DefaultDisplay);

        return null;
    }

    private static int GetActivityDisplayId(Activity activity)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
            return activity.Display?.DisplayId ?? AndroidDisplay.DefaultDisplay;

        return AndroidDisplay.DefaultDisplay;
    }

    private void RegisterDisplayWaiter()
    {
        if (_displayWaiter is not null)
            return;

        if (Platform.AppContext.GetSystemService(Context.DisplayService) is not DisplayManager manager)
            return;

        var handler = new Handler(Looper.MainLooper!);
        _displayWaiter = new DisplayWaiter(manager, handler, () => MainThread.BeginInvokeOnMainThread(ShowOnMainThread));
        manager.RegisterDisplayListener(_displayWaiter, handler);
    }

    private void UnregisterDisplayWaiter()
    {
        if (_displayWaiter is null)
            return;

        _displayWaiter.Unregister();
        _displayWaiter.Dispose();
        _displayWaiter = null;
    }

    private sealed class DisplayWaiter(DisplayManager manager, Handler handler, Action onDisplayReady)
        : Java.Lang.Object, DisplayManager.IDisplayListener
    {
        private bool _unregistered;

        public void OnDisplayAdded(int displayId)
        {
            if (displayId != AndroidDisplay.DefaultDisplay)
                onDisplayReady();
        }

        public void OnDisplayChanged(int displayId)
        {
            if (displayId != AndroidDisplay.DefaultDisplay)
                onDisplayReady();
        }

        public void OnDisplayRemoved(int displayId) { }

        public void Unregister()
        {
            if (_unregistered)
                return;
            _unregistered = true;
            try { manager.UnregisterDisplayListener(this); }
            catch { }
            handler.Dispose();
        }
    }

    private sealed class PagePresentation(
        Activity activity,
        AndroidDisplay display,
        ContentPage page,
        IServiceProvider services,
        Action onDisplayRemoved) : Presentation(activity, display)
    {
        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            Window?.AddFlags(WindowManagerFlags.Fullscreen);
            Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
            // Allow touch interaction on the companion screen without stealing gamepad/Back focus.
            Window?.AddFlags(WindowManagerFlags.NotFocusable);

            // Use the Activity context (not the Presentation context) so MAUI resolves all styles & resources.
            var mauiContext = new MauiContext(services, activity);
            SetContentView(page.ToPlatform(mauiContext));
        }

        public void DetachPage()
        {
            page.BindingContext = null;
            page.Handler?.DisconnectHandler();
        }

        public override void OnDisplayRemoved()
        {
            base.OnDisplayRemoved();
            onDisplayRemoved();
        }

        public override bool DispatchKeyEvent(KeyEvent e) => activity.DispatchKeyEvent(e);
    }
}
