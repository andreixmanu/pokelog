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
            string normalized = raw
                .Replace("pokémon ", string.Empty)
                .Replace("pokemon ", string.Empty)
                .Replace(" ", string.Empty);

            Color accent = ResolveGameAccentColor(normalized);
            var brush = new SolidColorBrush(accent);
            brush.Freeze();
            return brush;
        });
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static Color ResolveGameAccentColor(string gameId) => gameId switch
    {
        "heartgold" => Color.FromRgb(0xE5, 0xB5, 0x52),
        "soulsilver" => Color.FromRgb(0xA8, 0xC4, 0xE0),
        "emerald" => Color.FromRgb(0x3F, 0xB9, 0x50),
        "ruby" or "firered" or "red" or "y" => Color.FromRgb(0xE0, 0x52, 0x52),
        "sapphire" or "blue" => Color.FromRgb(0x58, 0xA6, 0xFF),
        "leafgreen" => Color.FromRgb(0x4C, 0xC3, 0x8A),
        "yellow" => Color.FromRgb(0xF2, 0xCC, 0x60),
        "gold" => Color.FromRgb(0xE5, 0xB5, 0x3B),
        "silver" => Color.FromRgb(0xB0, 0xC4, 0xDE),
        "crystal" => Color.FromRgb(0x64, 0xD2, 0xFF),
        "diamond" => Color.FromRgb(0x6C, 0xB4, 0xEE),
        "pearl" => Color.FromRgb(0xE6, 0xA4, 0xB4),
        "platinum" => Color.FromRgb(0xB8, 0xC4, 0xD0),
        "black" or "black2" => Color.FromRgb(0x7A, 0x86, 0x99),
        "white" or "white2" => Color.FromRgb(0xD0, 0xD7, 0xDE),
        "x" => Color.FromRgb(0x3B, 0x82, 0xF6),
        "omegaruby" => Color.FromRgb(0xDC, 0x3C, 0x3C),
        "alphasapphire" => Color.FromRgb(0x3A, 0x8F, 0xE6),
        "sun" => Color.FromRgb(0xF5, 0x82, 0x20),
        "moon" => Color.FromRgb(0x60, 0x91, 0xF5),
        "ultrasun" => Color.FromRgb(0xF5, 0x64, 0x19),
        "ultramoon" => Color.FromRgb(0x78, 0x73, 0xF5),
        "sword" => Color.FromRgb(0x38, 0xBD, 0xF8),
        "shield" => Color.FromRgb(0xF4, 0x3F, 0x5E),
        "brilliantdiamond" => Color.FromRgb(0x60, 0xA5, 0xFA),
        "shiningpearl" => Color.FromRgb(0xEC, 0x78, 0xAF),
        "legendsarceus" => Color.FromRgb(0xF5, 0xC3, 0x41),
        "scarlet" => Color.FromRgb(0xEF, 0x44, 0x44),
        "violet" => Color.FromRgb(0xA8, 0x55, 0xF7),
        "legendsza" => Color.FromRgb(0x34, 0xD3, 0x99),
        _ => Color.FromRgb(0xE5, 0xB5, 0x52),
    };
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
            ? ValueConverterTheme.AccentAlphaBrush(0x55, FallbackSelectedBrush)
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

    public static SolidColorBrush AccentAlphaBrush(byte alpha, SolidColorBrush fallback)
    {
        if (Application.Current?.Resources["HeartGoldAccentBrush"] is SolidColorBrush brush)
        {
            var c = brush.Color;
            return new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        }

        return fallback;
    }
}
