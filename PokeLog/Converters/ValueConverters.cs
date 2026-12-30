using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PokeLog.Models;
using Wpf.Ui.Controls;

namespace PokeLog.Converters;

public sealed class SpriteUriToImageSourceConverter : IValueConverter
{
    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.Ordinal);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string uri || string.IsNullOrWhiteSpace(uri))
            return null;

        return Cache.GetOrAdd(uri, static key =>
        {
            try
            {
                string resolved = key.StartsWith("pack://", StringComparison.OrdinalIgnoreCase)
                    ? key
                    : $"pack://application:,,,/Assets/Sprites/{key.TrimStart('/')}";

                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(resolved, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        });
    }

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
                DexEntryStatus.SeenOnly => 0.48,
                _ => 0.15,
            }
            : 0.15;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class DexStatusToNameBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush CaughtBrush = Freeze(0xF0, 0xF4, 0xF8);
    private static readonly SolidColorBrush SeenBrush = Freeze(0x8E, 0x9B, 0xB0);
    private static readonly SolidColorBrush MissingBrush = Freeze(0x4E, 0x5A, 0x6D);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DexEntryStatus status
            ? status switch
            {
                DexEntryStatus.Caught => CaughtBrush,
                DexEntryStatus.SeenOnly => SeenBrush,
                _ => MissingBrush,
            }
            : MissingBrush;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool flag = value is true;
        if (Invert) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Visibility.Visible ^ Invert;
}

public sealed class EvalStatusToSymbolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is EvaluationResult res)
        {
            if (res.IsUnverified) return SymbolRegular.Warning20;
            return res.IsDone ? SymbolRegular.CheckmarkCircle20 : SymbolRegular.Circle20;
        }

        return SymbolRegular.Circle20;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class DexStatusToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush FallbackCaughtBrush = Freeze(0xE5, 0xB5, 0x52);
    private static readonly SolidColorBrush SeenBrush = Freeze(0xC9, 0x90, 0x3A);
    private static readonly SolidColorBrush MissingBrush = Freeze(0x8B, 0x94, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DexEntryStatus status
            ? status switch
            {
                DexEntryStatus.Caught => ValueConverterTheme.AccentBrush(FallbackCaughtBrush),
                DexEntryStatus.SeenOnly => SeenBrush,
                _ => MissingBrush,
            }
            : MissingBrush;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class KpiProgressToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush FallbackCompleteBrush = Freeze(0xE5, 0xB5, 0x52);
    private static readonly SolidColorBrush ActiveBrush = Freeze(0xF2, 0xF4, 0xF7);
    private static readonly SolidColorBrush ZeroBrush = Freeze(0x8B, 0x94, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        double pct = value is double d ? d : 0.0;
        if (pct >= 100.0) return ValueConverterTheme.AccentBrush(FallbackCompleteBrush);
        if (pct > 0.0) return ActiveBrush;
        return ZeroBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class NextUpPillForegroundConverter : IValueConverter
{
    private static readonly SolidColorBrush FallbackGoldFg = Freeze(0xE5, 0xB5, 0x52);
    private static readonly SolidColorBrush MutedFg = Freeze(0x8B, 0x94, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value as string) is "Priority" or "Active" ? ValueConverterTheme.AccentBrush(FallbackGoldFg) : MutedFg;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class GameIdToDotBrushConverter : IValueConverter
{
    private static readonly ConcurrentDictionary<string, SolidColorBrush> Cache = new(StringComparer.OrdinalIgnoreCase);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string key = (value as string ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(key))
            key = "heartgold";

        return Cache.GetOrAdd(key, static raw =>
        {
            var accent = (Color)ColorConverter.ConvertFromString(ThemeCatalog.ResolveGameHex(raw));
            var brush = new SolidColorBrush(accent);
            brush.Freeze();
            return brush;
        });
    }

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

public sealed class EvalStatusToRedesignBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush FallbackCompletedGold = Freeze(0xE5, 0xB5, 0x52);
    private static readonly SolidColorBrush UnverifiedAmber = Freeze(0xC9, 0x90, 0x3A);
    private static readonly SolidColorBrush AvailableCyan = Freeze(0x58, 0xB8, 0xC9);
    private static readonly SolidColorBrush NeutralGray = Freeze(0x8B, 0x94, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is EvaluationResult res)
        {
            if (res.IsDone) return ValueConverterTheme.AccentBrush(FallbackCompletedGold);
            if (res.IsUnverified) return UnverifiedAmber;
            if (res.Current > 0 && res.Target > 1) return NeutralGray;
            return AvailableCyan;
        }

        return NeutralGray;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class EvalStatusToRedesignLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is EvaluationResult res)
        {
            if (res.IsDone)
                return res.Target > 1 ? $"{res.Current} / {res.Target} · COMPLETED" : "COMPLETED";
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

public sealed class PlainTabForegroundConverter : IValueConverter
{
    private static readonly SolidColorBrush ActiveBrush = Freeze(0xF2, 0xF4, 0xF7);
    private static readonly SolidColorBrush InactiveBrush = Freeze(0x7E, 0x87, 0x94);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? ActiveBrush : InactiveBrush;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class PlainTabUnderlineConverter : IValueConverter
{
    private static readonly SolidColorBrush FallbackActiveGold = Freeze(0xE5, 0xB5, 0x52);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? ValueConverterTheme.AccentBrush(FallbackActiveGold) : Brushes.Transparent;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class EntrySelectedToVisibilityConverter : IMultiValueConverter
{
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Length >= 2 && values[0] is int entryId && values[1] is int selectedId && entryId == selectedId
            ? Visibility.Visible
            : Visibility.Collapsed;

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        [];
}

public sealed class EntrySelectedToBorderBrushConverter : IMultiValueConverter
{
    private static readonly SolidColorBrush FallbackSelectedBrush = Freeze(0x55, 0xE5, 0xB5, 0x52);

    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Length >= 2 && values[0] is not null && ReferenceEquals(values[0], values[1])
            ? Application.Current?.Resources["HeartGoldSelectedBrush"] as SolidColorBrush ?? FallbackSelectedBrush
            : Brushes.Transparent;

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        [];

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

internal static class ValueConverterTheme
{
    public static SolidColorBrush AccentBrush(SolidColorBrush fallback) =>
        Application.Current?.Resources["HeartGoldAccentBrush"] as SolidColorBrush ?? fallback;
}
