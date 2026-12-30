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
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is double d)
            return Math.Clamp(d / 100.0, 0.0, 1.0);
        if (value is string s && double.TryParse(s.Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            return Math.Clamp(parsed / 100.0, 0.0, 1.0);
        return 0.0;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class IvToProgressConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int iv ? Math.Clamp(iv / 31.0, 0.0, 1.0) : 0.0;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class EvToProgressConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int ev ? Math.Clamp(ev / 252.0, 0.0, 1.0) : 0.0;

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
                DexEntryStatus.SeenOnly => 0.45,
                _ => 0.12,
            }
            : 0.12;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class DexStatusToNameColorConverter : IValueConverter
{
    private static readonly Color CaughtFg = Color.FromArgb("#F2F4F7");
    private static readonly Color SeenFg = Color.FromArgb("#9AA3AF");
    private static readonly Color MissingFg = Color.FromArgb("#454C58");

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

public sealed class PillSelectedToBorderConverter : IValueConverter
{
    private static readonly Color FallbackSelectedBorder = Color.FromArgb("#E5B552");
    private static readonly Color DefaultBorder = Colors.Transparent;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? AndroidThemeColor.Accent(FallbackSelectedBorder) : DefaultBorder;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class PillSelectedToFgConverter : IValueConverter
{
    private static readonly Color SelectedFg = Color.FromArgb("#F2F4F7");
    private static readonly Color DefaultFg = Color.FromArgb("#7E8794");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? SelectedFg : DefaultFg;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class StringToUpperConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s ? s.ToUpperInvariant() : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class GameIdToDotColorConverter : IValueConverter
{
    private static readonly ConcurrentDictionary<string, Color> Cache = new(StringComparer.OrdinalIgnoreCase);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string raw = (value as string ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(raw))
            return Color.FromArgb("#E5B552");

        return Cache.GetOrAdd(raw, static key =>
        {
            string id = key
                .Replace("pokémon ", string.Empty)
                .Replace("pokemon ", string.Empty)
                .Replace(" ", string.Empty);

            return id switch
            {
                "heartgold" => Color.FromArgb("#E5B552"),
                "soulsilver" => Color.FromArgb("#A8C4E0"),
                "emerald" => Color.FromArgb("#3FB950"),
                "ruby" or "firered" or "red" or "y" => Color.FromArgb("#E05252"),
                "sapphire" or "blue" => Color.FromArgb("#58A6FF"),
                "leafgreen" => Color.FromArgb("#4CC38A"),
                "yellow" => Color.FromArgb("#F2CC60"),
                "gold" => Color.FromArgb("#E5B53B"),
                "silver" => Color.FromArgb("#B0C4DE"),
                "crystal" => Color.FromArgb("#64D2FF"),
                "diamond" => Color.FromArgb("#6CB4EE"),
                "pearl" => Color.FromArgb("#E6A4B4"),
                "platinum" => Color.FromArgb("#B8C4D0"),
                "black" or "black2" => Color.FromArgb("#7A8699"),
                "white" or "white2" => Color.FromArgb("#D0D7DE"),
                "x" => Color.FromArgb("#3B82F6"),
                "omegaruby" => Color.FromArgb("#DC3C3C"),
                "alphasapphire" => Color.FromArgb("#3A8FE6"),
                "sun" => Color.FromArgb("#F58220"),
                "moon" => Color.FromArgb("#6091F5"),
                "ultrasun" => Color.FromArgb("#F56419"),
                "ultramoon" => Color.FromArgb("#7873F5"),
                "sword" => Color.FromArgb("#38BDF8"),
                "shield" => Color.FromArgb("#F43F5E"),
                "brilliantdiamond" => Color.FromArgb("#60A5FA"),
                "shiningpearl" => Color.FromArgb("#EC78AF"),
                "legendsarceus" or "legends:arceus" => Color.FromArgb("#F5C341"),
                "scarlet" => Color.FromArgb("#EF4444"),
                "violet" => Color.FromArgb("#A855F7"),
                "legendsza" or "legends:z-a" => Color.FromArgb("#34D399"),
                _ => Color.FromArgb("#E5B552"),
            };
        });
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class EvalStatusToRedesignColorConverter : IValueConverter
{
    private static readonly Color FallbackCompletedGold = Color.FromArgb("#E5B552");
    private static readonly Color UnverifiedAmber = Color.FromArgb("#C9903A");
    private static readonly Color AvailableCyan = Color.FromArgb("#58B8C9");
    private static readonly Color NeutralGray = Color.FromArgb("#8B949E");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is EvaluationResult res)
        {
            if (res.IsDone) return AndroidThemeColor.Accent(FallbackCompletedGold);
            if (res.IsUnverified) return UnverifiedAmber;
            if (res.Current > 0 && res.Target > 1) return NeutralGray;
            return AvailableCyan;
        }
        return NeutralGray;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class EvalStatusToRedesignLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is EvaluationResult res)
        {
            if (res.IsDone) return res.Target > 1 ? $"{res.Current} / {res.Target}" : "COMPLETED";
            if (res.IsUnverified) return "UNVERIFIED";
            if (res.Current > 0 && res.Target > 1) return $"{res.ProgressPercent:F1}%";
            if (res.Current > 0) return "IN PROGRESS";
            return "AVAILABLE";
        }
        return string.Empty;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

internal static class AndroidThemeColor
{
    public static Color Accent(Color fallback) =>
        Application.Current?.Resources.TryGetValue("HeartGoldAccentColor", out object? val) == true && val is Color c
            ? c
            : fallback;
}
