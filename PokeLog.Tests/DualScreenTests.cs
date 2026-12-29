using PokeLog.DualScreen;
using PokeLog.ViewModels;
using Xunit;

namespace PokeLog.Tests;

public sealed class DualScreenTests
{
    [Fact]
    public void DualScreenLayout_RecognizesAynThor_BothOrientations()
    {
        // AYN Thor: 6.0" 1920x1080 top + 3.92" 1240x1080 bottom (some Android builds report portrait WxH)
        var main = new ScreenPanel(0, 1080, 1920, Density: 2.3);
        var second = new ScreenPanel(2, 1080, 1240, Density: 2.3);

        Assert.Equal(ScreenArrangement.MainOnTop, DualScreenLayout.Arrange(main, second));

        var metrics = DualScreenLayout.ResolveMetrics(main, second, dualScreenActive: true, manufacturer: "AYN", model: "Thor");
        Assert.Equal(DisplayHardwareKind.AynThor, metrics.HardwareKind);
        Assert.Equal("AYN Thor", metrics.DeviceLabel);
        Assert.Equal("1920×1080 + 1240×1080", metrics.ResolutionSummary);
        Assert.Equal(6, metrics.PrimaryDexColumns);
        Assert.True(metrics.PreferLandscape);
        Assert.False(metrics.IsCompactSecondary);
    }

    [Fact]
    public void DualScreenLayout_RecognizesAnbernicRgDds_CompactDensity()
    {
        // Anbernic RG DDS: 4.7" 1200x720 (5:3, 300 PPI) top + 4.0" 960x720 (4:3, 300 PPI) bottom
        var main = new ScreenPanel(0, 1200, 720, Density: 1.875);
        var second = new ScreenPanel(2, 960, 720, Density: 1.875);

        Assert.Equal(ScreenArrangement.MainOnTop, DualScreenLayout.Arrange(main, second));

        var metrics = DualScreenLayout.ResolveMetrics(main, second, dualScreenActive: true, manufacturer: "Anbernic", model: "RG DDS");
        Assert.Equal(DisplayHardwareKind.AnbernicRgDds, metrics.HardwareKind);
        Assert.Equal("Anbernic RG DDS", metrics.DeviceLabel);
        Assert.Equal("1200×720 + 960×720", metrics.ResolutionSummary);
        Assert.Equal(5, metrics.PrimaryDexColumns);
        Assert.True(metrics.IsCompactSecondary);
        Assert.True(metrics.PreferLandscape);
        Assert.Equal(8, metrics.SecondaryPagePadding);
        Assert.Equal(72, metrics.CompanionSpriteSize);
    }

    [Fact]
    public void DualScreenLayout_RecognizesAnbernicRgDs_AndPortraitPhone()
    {
        var rgDsMain = new ScreenPanel(0, 640, 480, Density: 1.25);
        var rgDsSec = new ScreenPanel(2, 640, 480, Density: 1.25);

        Assert.Equal(ScreenArrangement.Unknown, DualScreenLayout.Arrange(rgDsMain, rgDsSec));
        var rgDsMetrics = DualScreenLayout.ResolveMetrics(rgDsMain, rgDsSec, dualScreenActive: true);
        Assert.Equal(DisplayHardwareKind.AnbernicRgDs, rgDsMetrics.HardwareKind);
        Assert.Equal(4, rgDsMetrics.PrimaryDexColumns);

        var phone = new ScreenPanel(0, 1080, 2400, Density: 2.75);
        var phoneMetrics = DualScreenLayout.ResolveMetrics(phone, second: null, dualScreenActive: false);
        Assert.Equal(DisplayHardwareKind.Phone, phoneMetrics.HardwareKind);
        Assert.Equal(3, phoneMetrics.PrimaryDexColumns);
        Assert.False(phoneMetrics.PreferLandscape);
    }

    [Fact]
    public void SecondScreenRoutes_TracksOwnershipStackAndCascadesOverlayRelease()
    {
        var routes = new SecondScreenRoutes();
        Assert.Equal(SecondScreenOwner.Idle, routes.Current);

        var profile = routes.CreateClaim(SecondScreenOwner.Profile);
        var overview = routes.CreateClaim(SecondScreenOwner.Overview);

        profile.Activate();
        Assert.Equal(SecondScreenOwner.Profile, routes.Current);

        overview.Activate();
        Assert.Equal(SecondScreenOwner.Overview, routes.Current);

        // Open a child overlay on top of overview; releasing overview must cascade-release the overlay too.
        var overlay = routes.OpenOverlay(overview, SecondScreenOwner.Pokedex);
        Assert.Equal(SecondScreenOwner.Pokedex, routes.Current);

        overview.Release();
        Assert.Equal(SecondScreenOwner.Profile, routes.Current);

        overlay.Dispose();
        profile.Dispose();
        Assert.Equal(SecondScreenOwner.Idle, routes.Current);
    }

    [Fact]
    public async Task DualScreenViewModel_SwitchesBetweenPhoneAndHandheldModesCleanly()
    {
        var fakeHost = new FakeSecondaryDisplay(
            main: new ScreenPanel(0, 1200, 720, 1.875),
            second: new ScreenPanel(2, 960, 720, 1.875));

        DisplayModePreference persisted = DisplayModePreference.Auto;
        var vm = new DualScreenViewModel(
            new SecondScreenRoutes(),
            fakeHost,
            initialPreference: DisplayModePreference.Auto,
            savePreference: p => persisted = p);

        // Starts in Auto with hardware available -> Dual-Screen active (Anbernic RG DDS).
        await vm.SetPreferenceAsync(DisplayModePreference.Auto);
        Assert.True(vm.IsDualScreenActive);
        Assert.False(vm.ShowInlineCompanionSections);
        Assert.Equal(DisplayHardwareKind.AnbernicRgDds, vm.Metrics.HardwareKind);
        Assert.Equal(5, vm.PrimaryDexColumns);

        // User switches to Phone (SingleScreen) -> dismisses 2nd screen and restores inline sections.
        await vm.SetModeAsync("SingleScreen");
        Assert.Equal(DisplayModePreference.SingleScreen, persisted);
        Assert.False(vm.IsDualScreenActive);
        Assert.True(vm.ShowInlineCompanionSections);
        Assert.Equal(DisplayHardwareKind.Phone, vm.Metrics.HardwareKind);

        // Invalid numeric enum strings must be ignored without corrupting Preference.
        await vm.SetModeAsync("99");
        Assert.Equal(DisplayModePreference.SingleScreen, vm.Preference);
        Assert.Equal(DisplayModePreference.SingleScreen, persisted);

        // Toggle back to DualScreen -> re-activates RG DDS layout.
        await vm.ToggleSingleDualCommand.ExecuteAsync(null);
        Assert.Equal(DisplayModePreference.DualScreen, persisted);
        Assert.True(vm.IsDualScreenActive);
        Assert.False(vm.ShowInlineCompanionSections);
        Assert.Equal("Anbernic RG DDS", vm.Metrics.DeviceLabel);

        // ModeShortLabel must raise PropertyChanged when IsDualScreenActive changes.
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        await vm.SetModeAsync("SingleScreen");
        Assert.Contains(nameof(DualScreenViewModel.ModeShortLabel), changed);
    }

    [Fact]
    public async Task DualScreenViewModel_NotifiesModeStatusText_WhenPreferenceChangesWithoutHost()
    {
        var vm = new DualScreenViewModel();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        await vm.SetPreferenceAsync(DisplayModePreference.DualScreen);

        Assert.Contains(nameof(DualScreenViewModel.ModeStatusText), changed);
        Assert.Contains("waiting for 2nd display", vm.ModeStatusText, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class FakeSecondaryDisplay(ScreenPanel main, ScreenPanel second) : ISecondaryDisplay
    {
        public bool IsHardwareAvailable => true;
        public bool IsActive { get; private set; }
        public ScreenArrangement Arrangement => DualScreenLayout.Arrange(main, second);
        public DisplayLayoutMetrics Metrics => DualScreenLayout.ResolveMetrics(main, second, IsActive);

        public event EventHandler? StateChanged;

        public ValueTask ApplyPreferenceAsync(DisplayModePreference preference, CancellationToken ct = default)
        {
            IsActive = preference != DisplayModePreference.SingleScreen;
            StateChanged?.Invoke(this, EventArgs.Empty);
            return ValueTask.CompletedTask;
        }

        public ValueTask ShowAsync(CancellationToken ct = default)
        {
            IsActive = true;
            StateChanged?.Invoke(this, EventArgs.Empty);
            return ValueTask.CompletedTask;
        }

        public ValueTask DismissAsync(CancellationToken ct = default)
        {
            IsActive = false;
            StateChanged?.Invoke(this, EventArgs.Empty);
            return ValueTask.CompletedTask;
        }
    }
}
