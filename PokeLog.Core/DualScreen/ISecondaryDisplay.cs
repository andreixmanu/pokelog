namespace PokeLog.DualScreen;

/// <summary>
/// Physical relationship between the main display and secondary display on a dual-screen handheld.
/// </summary>
public enum ScreenArrangement
{
    /// <summary>Main display has larger physical pixel area (e.g. AYN Thor, Anbernic RG DDS).</summary>
    MainOnTop,

    /// <summary>Equal-size panels (e.g. Anbernic RG DS) or smaller main display.</summary>
    Unknown,
}

/// <summary>
/// User-selectable display mode allowing seamless switching between vertical single-screen phone
/// usage and horizontal dual-screen handheld usage.
/// </summary>
public enum DisplayModePreference
{
    /// <summary>Automatically use dual-screen when a supported second panel is present, else single-screen.</summary>
    Auto = 0,

    /// <summary>Force single-screen mode (vertical phone layout; frees the second panel for emulators).</summary>
    SingleScreen = 1,

    /// <summary>Prefer horizontal dual-screen handheld layout and activate the companion screen when available.</summary>
    DualScreen = 2,
}

/// <summary>
/// Recognized handheld / phone display profile used to tune grid columns, spacing, and sprite sizing.
/// </summary>
public enum DisplayHardwareKind
{
    Phone = 0,
    AynThor = 1,
    AnbernicRgDds = 2,
    AnbernicRgDs = 3,
    GenericDualScreen = 4,
}

/// <summary>
/// Physical pixel dimensions and density of a display panel.
/// </summary>
public readonly record struct ScreenPanel(int Id, int Width, int Height, double Density = 2.0)
{
    public long Area => (long)Width * Height;
    public int LandscapeWidth => Math.Max(Width, Height);
    public int LandscapeHeight => Math.Min(Width, Height);
    public double EffectiveDensity => Density > 0.5 ? Density : 2.0;
    public double LandscapeWidthDp => LandscapeWidth / EffectiveDensity;
    public double LandscapeHeightDp => LandscapeHeight / EffectiveDensity;
    public string ResolutionDisplay => $"{LandscapeWidth}×{LandscapeHeight}";
}

/// <summary>
/// Responsive layout metrics tailored to the active device profile (Phone, AYN Thor, Anbernic RG DDS, etc.).
/// </summary>
public sealed record DisplayLayoutMetrics(
    DisplayHardwareKind HardwareKind,
    string DeviceLabel,
    string ResolutionSummary,
    int PrimaryDexColumns,
    int SecondaryBadgeColumns,
    double PrimaryPagePadding,
    double SecondaryPagePadding,
    double SecondaryCardPadding,
    double CompanionSpriteSize,
    bool IsCompactSecondary,
    bool PreferLandscape);

/// <summary>
/// Pure, unit-testable display profile resolver with native support for:
/// - AYN Thor: Top 1920×1080 (6.0" 16:9 AMOLED) + Bottom 1240×1080 (3.92" 31:27 AMOLED)
/// - Anbernic RG DDS: Top 1200×720 (4.7" 5:3 IPS, 300 PPI) + Bottom 960×720 (4.0" 4:3 IPS, 300 PPI)
/// - Anbernic RG DS / RG DS Plus: Dual 4:3 (640×480 / 1024×768)
/// - Standard vertical phones &amp; generic dual-screen handhelds / emulators.
/// </summary>
public static class DualScreenLayout
{
    public static ScreenArrangement Arrange(ScreenPanel main, ScreenPanel second) =>
        main.Area > second.Area ? ScreenArrangement.MainOnTop : ScreenArrangement.Unknown;

    public static DisplayLayoutMetrics ResolveMetrics(
        ScreenPanel main,
        ScreenPanel? second,
        bool dualScreenActive,
        string? manufacturer = null,
        string? model = null)
    {
        if (!dualScreenActive || second is null)
        {
            bool isLandscape = main.Width > main.Height;
            int cols = isLandscape
                ? Math.Clamp((int)(main.Width / main.EffectiveDensity / 120.0), 4, 7)
                : 3;

            return new DisplayLayoutMetrics(
                HardwareKind: DisplayHardwareKind.Phone,
                DeviceLabel: "Single Screen",
                ResolutionSummary: $"{main.Width}×{main.Height}",
                PrimaryDexColumns: cols,
                SecondaryBadgeColumns: 8,
                PrimaryPagePadding: 12,
                SecondaryPagePadding: 12,
                SecondaryCardPadding: 12,
                CompanionSpriteSize: 80,
                IsCompactSecondary: false,
                PreferLandscape: false);
        }

        var sec = second.Value;
        string mfg = manufacturer ?? string.Empty;
        string mdl = model ?? string.Empty;

        // AYN Thor: 1920×1080 (16:9) top + 1240×1080 (31:27) bottom
        if (MatchesPanel(main, 1920, 1080) && MatchesPanel(sec, 1240, 1080)
            || (mfg.Contains("AYN", StringComparison.OrdinalIgnoreCase) && mdl.Contains("Thor", StringComparison.OrdinalIgnoreCase)))
        {
            return new DisplayLayoutMetrics(
                HardwareKind: DisplayHardwareKind.AynThor,
                DeviceLabel: "AYN Thor",
                ResolutionSummary: $"{main.ResolutionDisplay} + {sec.ResolutionDisplay}",
                PrimaryDexColumns: 6,
                SecondaryBadgeColumns: 8,
                PrimaryPagePadding: 12,
                SecondaryPagePadding: 12,
                SecondaryCardPadding: 12,
                CompanionSpriteSize: 92,
                IsCompactSecondary: false,
                PreferLandscape: true);
        }

        // Anbernic RG DDS: 1200×720 (5:3, 4.7" 300 PPI) top + 960×720 (4:3, 4.0" 300 PPI) bottom
        if (MatchesPanel(main, 1200, 720) && MatchesPanel(sec, 960, 720)
            || (mfg.Contains("Anbernic", StringComparison.OrdinalIgnoreCase) && mdl.Contains("DDS", StringComparison.OrdinalIgnoreCase)))
        {
            return new DisplayLayoutMetrics(
                HardwareKind: DisplayHardwareKind.AnbernicRgDds,
                DeviceLabel: "Anbernic RG DDS",
                ResolutionSummary: $"{main.ResolutionDisplay} + {sec.ResolutionDisplay}",
                PrimaryDexColumns: 5,
                SecondaryBadgeColumns: 8,
                PrimaryPagePadding: 8,
                SecondaryPagePadding: 8,
                SecondaryCardPadding: 9,
                CompanionSpriteSize: 72,
                IsCompactSecondary: true,
                PreferLandscape: true);
        }

        // Anbernic RG DS (dual 640×480) or RG DS Plus (dual 1024×768)
        if ((MatchesPanel(main, 640, 480) && MatchesPanel(sec, 640, 480))
            || (MatchesPanel(main, 1024, 768) && MatchesPanel(sec, 1024, 768)))
        {
            return new DisplayLayoutMetrics(
                HardwareKind: DisplayHardwareKind.AnbernicRgDs,
                DeviceLabel: "Anbernic RG DS",
                ResolutionSummary: $"{main.ResolutionDisplay} + {sec.ResolutionDisplay}",
                PrimaryDexColumns: 4,
                SecondaryBadgeColumns: 8,
                PrimaryPagePadding: 6,
                SecondaryPagePadding: 6,
                SecondaryCardPadding: 8,
                CompanionSpriteSize: 64,
                IsCompactSecondary: true,
                PreferLandscape: true);
        }

        // Generic dual-screen handheld or emulator overlay display
        bool compactSec = sec.LandscapeHeight <= 768 || sec.LandscapeHeightDp <= 410;
        int primaryCols = Math.Clamp((int)Math.Round(main.LandscapeWidthDp / 128.0), 4, 6);

        return new DisplayLayoutMetrics(
            HardwareKind: DisplayHardwareKind.GenericDualScreen,
            DeviceLabel: "Dual Screen",
            ResolutionSummary: $"{main.ResolutionDisplay} + {sec.ResolutionDisplay}",
            PrimaryDexColumns: primaryCols,
            SecondaryBadgeColumns: 8,
            PrimaryPagePadding: compactSec ? 8 : 12,
            SecondaryPagePadding: compactSec ? 8 : 12,
            SecondaryCardPadding: compactSec ? 9 : 12,
            CompanionSpriteSize: compactSec ? 72 : 88,
            IsCompactSecondary: compactSec,
            PreferLandscape: true);
    }

    private static bool MatchesPanel(ScreenPanel panel, int targetW, int targetH, int tolerancePx = 32) =>
        Math.Abs(panel.LandscapeWidth - targetW) <= tolerancePx
        && Math.Abs(panel.LandscapeHeight - targetH) <= tolerancePx;
}

/// <summary>
/// Platform abstraction controlling the Android secondary physical display (Presentation).
/// </summary>
public interface ISecondaryDisplay
{
    bool IsHardwareAvailable { get; }
    bool IsActive { get; }
    ScreenArrangement Arrangement { get; }
    DisplayLayoutMetrics Metrics { get; }

    event EventHandler? StateChanged;

    ValueTask ApplyPreferenceAsync(DisplayModePreference preference, CancellationToken ct = default);
    ValueTask ShowAsync(CancellationToken ct = default);
    ValueTask DismissAsync(CancellationToken ct = default);
}
