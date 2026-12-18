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

public sealed class DexStatusToCardBackgroundConverter : IValueConverter
{
    private static readonly SolidColorBrush CaughtBg = Freeze(0xFF, 0x22, 0x1E, 0x16);
    private static readonly SolidColorBrush SeenBg = Freeze(0xFF, 0x14, 0x19, 0x23);
    private static readonly SolidColorBrush MissingBg = Freeze(0xFF, 0x0F, 0x13, 0x1A);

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

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class DexStatusToCardBorderConverter : IValueConverter
{
    private static readonly SolidColorBrush CaughtBorder = Freeze(0xCC, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush SeenBorder = Freeze(0x66, 0x58, 0xA6, 0xFF);
    private static readonly SolidColorBrush MissingBorder = Freeze(0xFF, 0x1E, 0x25, 0x30);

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

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class DexStatusToCardBorderThicknessConverter : IValueConverter
{
    private static readonly Thickness CaughtThickness = new(1.5);
    private static readonly Thickness DefaultThickness = new(1.0);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DexEntryStatus.Caught ? CaughtThickness : DefaultThickness;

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

public sealed class StringNotEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s && !string.IsNullOrWhiteSpace(s) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class EvalStatusToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush GoldBrush = Freeze(0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush WarningBrush = Freeze(0xD2, 0x99, 0x22);
    private static readonly SolidColorBrush CrimsonBrush = Freeze(0xE0, 0x52, 0x52);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is EvaluationResult res)
        {
            if (res.IsUnverified) return WarningBrush;
            return res.IsDone ? GoldBrush : CrimsonBrush;
        }

        return CrimsonBrush;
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

public sealed class EvalStatusToTintBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush GoldTint = Freeze(0x28, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush WarningTint = Freeze(0x28, 0xD2, 0x99, 0x22);
    private static readonly SolidColorBrush CrimsonTint = Freeze(0x24, 0xE0, 0x52, 0x52);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is EvaluationResult res)
        {
            if (res.IsUnverified) return WarningTint;
            return res.IsDone ? GoldTint : CrimsonTint;
        }

        return CrimsonTint;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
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
    private static readonly SolidColorBrush CaughtBrush = Freeze(0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush SeenBrush = Freeze(0xD2, 0x99, 0x22);
    private static readonly SolidColorBrush MissingBrush = Freeze(0xE0, 0x52, 0x52);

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

public sealed class DexStatusToTintBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush CaughtTint = Freeze(0x28, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush SeenTint = Freeze(0x28, 0xD2, 0x99, 0x22);
    private static readonly SolidColorBrush MissingTint = Freeze(0x24, 0xE0, 0x52, 0x52);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DexEntryStatus status
            ? status switch
            {
                DexEntryStatus.Caught => CaughtTint,
                DexEntryStatus.SeenOnly => SeenTint,
                _ => MissingTint,
            }
            : MissingTint;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class BadgeToBackgroundConverter : IValueConverter
{
    private static readonly SolidColorBrush JohtoEarned = Freeze(0x33, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush KantoEarned = Freeze(0x33, 0x58, 0xA6, 0xFF);
    private static readonly SolidColorBrush Dimmed = Freeze(0xFF, 0x11, 0x16, 0x1D);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is BadgeStatus b && b.IsEarned)
            return b.IsKanto ? KantoEarned : JohtoEarned;
        return Dimmed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class BadgeToForegroundConverter : IValueConverter
{
    private static readonly SolidColorBrush JohtoEarned = Freeze(0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush KantoEarned = Freeze(0x58, 0xA6, 0xFF);
    private static readonly SolidColorBrush Dimmed = Freeze(0x4E, 0x5A, 0x6B);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is BadgeStatus b && b.IsEarned)
            return b.IsKanto ? KantoEarned : JohtoEarned;
        return Dimmed;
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

public sealed class BadgeToBorderConverter : IValueConverter
{
    private static readonly SolidColorBrush JohtoEarned = Freeze(0x99, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush KantoEarned = Freeze(0x99, 0x58, 0xA6, 0xFF);
    private static readonly SolidColorBrush Dimmed = Freeze(0xFF, 0x26, 0x2E, 0x3B);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is BadgeStatus b && b.IsEarned)
            return b.IsKanto ? KantoEarned : JohtoEarned;
        return Dimmed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class StarEarnedToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush EarnedBrush = Freeze(0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush UnearnedBrush = Freeze(0x3D, 0x48, 0x59);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? EarnedBrush : UnearnedBrush;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class StringToSymbolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string s && Enum.TryParse<SymbolRegular>(s, ignoreCase: true, out var symbol))
            return symbol;
        return SymbolRegular.Trophy24;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class PillSelectedToBackgroundConverter : IValueConverter
{
    private static readonly SolidColorBrush ActiveBrush = Freeze(0x33, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush InactiveBrush = Freeze(0xFF, 0x16, 0x1B, 0x22);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? ActiveBrush : InactiveBrush;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class PillSelectedToBorderConverter : IValueConverter
{
    private static readonly SolidColorBrush ActiveBrush = Freeze(0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush InactiveBrush = Freeze(0x26, 0x2E, 0x3B);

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

public sealed class PillSelectedToForegroundConverter : IValueConverter
{
    private static readonly SolidColorBrush ActiveBrush = Freeze(0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush InactiveBrush = Freeze(0x9B, 0xA7, 0xB8);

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
