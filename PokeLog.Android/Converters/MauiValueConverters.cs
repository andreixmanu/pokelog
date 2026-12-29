using System.Collections.Concurrent;
using System.Globalization;
using PokeLog.Models;

namespace PokeLog.Android.Converters;

/// <summary>
/// Resolves platform-neutral relative sprite keys (e.g. "badges/zephyr.png", "regular/001.png")
/// from bundled MAUI assets under "sprites/" with an in-memory byte cache for 60fps scrolling.
/// </summary>
public sealed class SpriteKeyToImageSourceConverter : IValueConverter
{
    private static readonly ConcurrentDictionary<string, byte[]?> BytesCache = new(StringComparer.OrdinalIgnoreCase);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string key || string.IsNullOrWhiteSpace(key))
            return null;

        string normalized = key.Replace('\\', '/').TrimStart('/');
        string assetPath = normalized.StartsWith("sprites/", StringComparison.OrdinalIgnoreCase)
            ? normalized
            : $"sprites/{normalized}";

        return ImageSource.FromStream(async ct =>
        {
            if (BytesCache.TryGetValue(assetPath, out byte[]? cached))
                return cached is not null ? new MemoryStream(cached, writable: false) : Stream.Null;

            try
            {
                await using var stream = await FileSystem.OpenAppPackageFileAsync(assetPath);
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms, ct);
                byte[] bytes = ms.ToArray();
                BytesCache[assetPath] = bytes;
                return new MemoryStream(bytes, writable: false);
            }
            catch (OperationCanceledException)
            {
                return Stream.Null;
            }
            catch
            {
                BytesCache[assetPath] = null;
                return Stream.Null;
            }
        });
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b ? !b : true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b ? !b : false;
}

public sealed class PercentToProgressConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double d ? Math.Clamp(d / 100.0, 0.0, 1.0) : 0.0;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class DexStatusToSpriteOpacityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DexEntryStatus status
            ? status switch
            {
                DexEntryStatus.Caught => 1.0,
                DexEntryStatus.SeenOnly => 0.52,
                _ => 0.18,
            }
            : 0.18;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class DexStatusToCardBgConverter : IValueConverter
{
    private static readonly Color CaughtBg = Color.FromArgb("#17F5B041");
    private static readonly Color SeenBg = Color.FromArgb("#1438BDF8");
    private static readonly Color MissingBg = Color.FromArgb("#06FFFFFF");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DexEntryStatus status
            ? status switch
            {
                DexEntryStatus.Caught => CaughtBg,
                DexEntryStatus.SeenOnly => SeenBg,
                _ => MissingBg,
            }
            : MissingBg;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class DexStatusToCardBorderConverter : IValueConverter
{
    private static readonly Color CaughtBorder = Color.FromArgb("#52F5B041");
    private static readonly Color SeenBorder = Color.FromArgb("#4738BDF8");
    private static readonly Color MissingBorder = Color.FromArgb("#12FFFFFF");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DexEntryStatus status
            ? status switch
            {
                DexEntryStatus.Caught => CaughtBorder,
                DexEntryStatus.SeenOnly => SeenBorder,
                _ => MissingBorder,
            }
            : MissingBorder;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class DexStatusToNameColorConverter : IValueConverter
{
    private static readonly Color CaughtFg = Color.FromArgb("#F3F5F9");
    private static readonly Color SeenFg = Color.FromArgb("#7DD3FC");
    private static readonly Color MissingFg = Color.FromArgb("#646E7E");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DexEntryStatus status
            ? status switch
            {
                DexEntryStatus.Caught => CaughtFg,
                DexEntryStatus.SeenOnly => SeenFg,
                _ => MissingFg,
            }
            : MissingFg;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class PillSelectedToBgConverter : IValueConverter
{
    private static readonly Color SelectedBg = Color.FromArgb("#1FF5B041");
    private static readonly Color DefaultBg = Color.FromArgb("#06FFFFFF");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? SelectedBg : DefaultBg;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class PillSelectedToBorderConverter : IValueConverter
{
    private static readonly Color SelectedBorder = Color.FromArgb("#F5B041");
    private static readonly Color DefaultBorder = Color.FromArgb("#12FFFFFF");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? SelectedBorder : DefaultBorder;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class PillSelectedToFgConverter : IValueConverter
{
    private static readonly Color SelectedFg = Color.FromArgb("#F5B041");
    private static readonly Color DefaultFg = Color.FromArgb("#9AA4B2");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? SelectedFg : DefaultFg;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class StarEarnedToColorConverter : IValueConverter
{
    private static readonly Color Earned = Color.FromArgb("#F5B041");
    private static readonly Color Unearned = Color.FromArgb("#2E3646");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Earned : Unearned;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class HexToColorConverter : IValueConverter
{
    private static readonly Color Fallback = Color.FromArgb("#0B0D13");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string hex && !string.IsNullOrWhiteSpace(hex))
        {
            try
            {
                return Color.FromArgb(hex);
            }
            catch
            {
                return Fallback;
            }
        }
        return Fallback;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
