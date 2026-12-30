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

public sealed class EvalStatusToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush GoldBrush = Freeze(0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush WarningBrush = Freeze(0xD2, 0x99, 0x22);
    private static readonly SolidColorBrush SlateBrush = Freeze(0x8B, 0x94, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is EvaluationResult res)
        {
            if (res.IsUnverified) return WarningBrush;
            if (res.IsDone || res.Current > 0) return GoldBrush;
            return SlateBrush;
        }

        return SlateBrush;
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
    private static readonly SolidColorBrush GoldTint = Freeze(0x29, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush InProgressTint = Freeze(0x1C, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush WarningTint = Freeze(0x28, 0xD2, 0x99, 0x22);
    private static readonly SolidColorBrush SlateTint = Freeze(0x1C, 0x8B, 0x94, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is EvaluationResult res)
        {
            if (res.IsUnverified) return WarningTint;
            if (res.IsDone) return GoldTint;
            return res.Current > 0 ? InProgressTint : SlateTint;
        }

        return SlateTint;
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
    private static readonly SolidColorBrush MissingBrush = Freeze(0x8B, 0x94, 0x9E);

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
    private static readonly SolidColorBrush CaughtTint = Freeze(0x29, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush SeenTint = Freeze(0x28, 0xD2, 0x99, 0x22);
    private static readonly SolidColorBrush MissingTint = Freeze(0x1C, 0x8B, 0x94, 0x9E);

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

public sealed class GameIdToAmbientGlowConverter : IValueConverter
{
    private static readonly ConcurrentDictionary<string, RadialGradientBrush> Cache = new(StringComparer.OrdinalIgnoreCase);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string gameId = value as string ?? "heartgold";
        return Cache.GetOrAdd(gameId, static id =>
        {
            Color accent = ResolveGameAccentColor(id);
            var brush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.5, 0.5),
                Center = new Point(0.5, 0.5),
                RadiusX = 0.5,
                RadiusY = 0.5,
            };
            // Subtle 7.5% opacity center fading smoothly to transparent
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x14, accent.R, accent.G, accent.B), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x0A, accent.R, accent.G, accent.B), 0.55));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, accent.R, accent.G, accent.B), 1.0));
            brush.Freeze();
            return brush;
        });
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    internal static Color ResolveGameAccentColor(string gameId) => gameId.Trim().ToLowerInvariant() switch
    {
        "heartgold" => Color.FromRgb(0xF5, 0xB0, 0x41),
        "soulsilver" => Color.FromRgb(0xA8, 0xC4, 0xE0),
        "emerald" => Color.FromRgb(0x3F, 0xB9, 0x50),
        "ruby" or "firered" or "red" => Color.FromRgb(0xE0, 0x52, 0x52),
        "sapphire" or "blue" => Color.FromRgb(0x58, 0xA6, 0xFF),
        "leafgreen" => Color.FromRgb(0x4C, 0xC3, 0x8A),
        "yellow" => Color.FromRgb(0xF2, 0xCC, 0x60),
        "gold" => Color.FromRgb(0xE5, 0xB5, 0x3B),
        "silver" => Color.FromRgb(0xB0, 0xC4, 0xDE),
        "crystal" => Color.FromRgb(0x64, 0xD2, 0xFF),
        "diamond" => Color.FromRgb(0x6C, 0xB4, 0xEE),
        "pearl" => Color.FromRgb(0xE6, 0xA4, 0xB4),
        "platinum" => Color.FromRgb(0xB8, 0xC4, 0xD0),
        "black" or "black2" => Color.FromRgb(0x8B, 0x94, 0x9E),
        "white" or "white2" => Color.FromRgb(0xD0, 0xD7, 0xDE),
        "x" => Color.FromRgb(0x3B, 0x82, 0xF6),
        "y" => Color.FromRgb(0xE0, 0x52, 0x52),
        "omegaruby" => Color.FromRgb(0xDC, 0x3C, 0x3C),
        "alphasapphire" => Color.FromRgb(0x3A, 0x8F, 0xE6),
        _ => Color.FromRgb(0xF5, 0xB0, 0x41),
    };
}

public sealed class PokemonTypeToCardBackgroundConverter : IValueConverter
{
    private static readonly ConcurrentDictionary<string, Brush> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Color BaseColor = Color.FromRgb(0x11, 0x16, 0x1D);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string type = value as string ?? "Normal";
        return Cache.GetOrAdd(type, static t =>
        {
            Color accent = ResolveTypeColor(t);
            // Blend 16% type tint into dark card base at top-center, fading cleanly to base
            Color topTint = Blend(BaseColor, accent, 0.16);
            Color midTint = Blend(BaseColor, accent, 0.06);

            var brush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.5, 0.25),
                Center = new Point(0.5, 0.25),
                RadiusX = 0.85,
                RadiusY = 0.85,
            };
            brush.GradientStops.Add(new GradientStop(topTint, 0.0));
            brush.GradientStops.Add(new GradientStop(midTint, 0.55));
            brush.GradientStops.Add(new GradientStop(BaseColor, 1.0));
            brush.Freeze();
            return brush;
        });
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    internal static Color ResolveTypeColor(string type) => type.Trim().ToLowerInvariant() switch
    {
        "fire" => Color.FromRgb(0xE8, 0x5D, 0x3F),
        "water" => Color.FromRgb(0x4A, 0x90, 0xE2),
        "electric" => Color.FromRgb(0xF5, 0xC2, 0x42),
        "grass" => Color.FromRgb(0x4E, 0xB8, 0x62),
        "ice" => Color.FromRgb(0x63, 0xC5, 0xDA),
        "fighting" => Color.FromRgb(0xC8, 0x4B, 0x4B),
        "poison" => Color.FromRgb(0x9E, 0x5B, 0xB8),
        "ground" => Color.FromRgb(0xC9, 0x9E, 0x5B),
        "flying" => Color.FromRgb(0x88, 0xA4, 0xE6),
        "psychic" => Color.FromRgb(0xD6, 0x6B, 0xA0),
        "bug" => Color.FromRgb(0x8E, 0xB0, 0x3B),
        "rock" => Color.FromRgb(0xA6, 0x92, 0x5C),
        "ghost" => Color.FromRgb(0x74, 0x5E, 0xA8),
        "dragon" => Color.FromRgb(0x6C, 0x63, 0xD9),
        "dark" => Color.FromRgb(0x70, 0x66, 0x7A),
        "steel" => Color.FromRgb(0x8E, 0xA4, 0xB8),
        "fairy" => Color.FromRgb(0xE0, 0x8D, 0xB8),
        "egg" => Color.FromRgb(0xD4, 0xB4, 0x75),
        _ => Color.FromRgb(0x8B, 0x94, 0x9E),
    };

    private static Color Blend(Color bg, Color fg, double alpha) => Color.FromRgb(
        (byte)Math.Clamp(bg.R + (fg.R - bg.R) * alpha, 0, 255),
        (byte)Math.Clamp(bg.G + (fg.G - bg.G) * alpha, 0, 255),
        (byte)Math.Clamp(bg.B + (fg.B - bg.B) * alpha, 0, 255));
}

public sealed class PokemonTypeToCardBorderConverter : IValueConverter
{
    private static readonly ConcurrentDictionary<string, SolidColorBrush> Cache = new(StringComparer.OrdinalIgnoreCase);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string type = value as string ?? "Normal";
        return Cache.GetOrAdd(type, static t =>
        {
            Color accent = PokemonTypeToCardBackgroundConverter.ResolveTypeColor(t);
            var brush = new SolidColorBrush(Color.FromArgb(0x40, accent.R, accent.G, accent.B));
            brush.Freeze();
            return brush;
        });
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class StarItemToSymbolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is EvaluationResult res)
        {
            string key = $"{res.ItemId} {res.Title}".ToLowerInvariant();
            if (key.Contains("hall_of_fame") || key.Contains("hall of fame") || key.Contains("champion"))
                return SymbolRegular.Trophy20;
            if (key.Contains("leaf") || key.Contains("crown"))
                return SymbolRegular.LeafTwo20;
            if (key.Contains("pokeathlon") || key.Contains("pokéathlon") || key.Contains("contest") || key.Contains("musical") || key.Contains("painting"))
                return SymbolRegular.Ribbon20;
            if (key.Contains("tower") || key.Contains("frontier") || key.Contains("subway") || key.Contains("battle"))
                return SymbolRegular.Shield20;
            if (key.Contains("dex") || key.Contains("pokédex") || key.Contains("pokedex"))
                return SymbolRegular.BookOpen20;
            if (key.Contains("underground") || key.Contains("flag"))
                return SymbolRegular.Flag20;
        }

        return SymbolRegular.Star20;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class KpiProgressToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush CompleteBrush = Freeze(0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush ActiveBrush = Freeze(0xF0, 0xF4, 0xF8);
    private static readonly SolidColorBrush ZeroBrush = Freeze(0x8B, 0x94, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        double pct = value is double d ? d : 0.0;
        if (pct >= 100.0) return CompleteBrush;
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

public sealed class PriorityCardBackgroundConverter : IValueConverter
{
    private static readonly SolidColorBrush PriorityBg = Freeze(0x14, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush DefaultBg = Freeze(0xFF, 0x11, 0x16, 0x1D);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? PriorityBg : DefaultBg;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class PriorityCardBorderConverter : IValueConverter
{
    private static readonly SolidColorBrush PriorityBorder = Freeze(0x66, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush DefaultBorder = Freeze(0xFF, 0x26, 0x2E, 0x3B);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? PriorityBorder : DefaultBorder;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class NextUpPillBackgroundConverter : IValueConverter
{
    private static readonly SolidColorBrush PriorityBg = Freeze(0x29, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush ActiveBg = Freeze(0x1E, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush MutedBg = Freeze(0x1C, 0x8B, 0x94, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value as string) switch
        {
            "Priority" => PriorityBg,
            "Active" => ActiveBg,
            _ => MutedBg,
        };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class NextUpPillBorderConverter : IValueConverter
{
    private static readonly SolidColorBrush PriorityBorder = Freeze(0x73, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush ActiveBorder = Freeze(0x4D, 0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush MutedBorder = Freeze(0x33, 0x8B, 0x94, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value as string) switch
        {
            "Priority" => PriorityBorder,
            "Active" => ActiveBorder,
            _ => MutedBorder,
        };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class NextUpPillForegroundConverter : IValueConverter
{
    private static readonly SolidColorBrush GoldFg = Freeze(0xF5, 0xB0, 0x41);
    private static readonly SolidColorBrush MutedFg = Freeze(0x8B, 0x94, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value as string) is "Priority" or "Active" ? GoldFg : MutedFg;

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

            Color accent = GameIdToAmbientGlowConverter.ResolveGameAccentColor(normalized);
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
    private static readonly SolidColorBrush CompletedGold = Freeze(0xE5, 0xB5, 0x52);
    private static readonly SolidColorBrush UnverifiedAmber = Freeze(0xC9, 0x90, 0x3A);
    private static readonly SolidColorBrush AvailableCyan = Freeze(0x58, 0xB8, 0xC9);
    private static readonly SolidColorBrush NeutralGray = Freeze(0x8B, 0x94, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is EvaluationResult res)
        {
            if (res.IsDone) return CompletedGold;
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
            {
                return res.Target > 1 ? $"{res.Current} / {res.Target} · COMPLETED" : "COMPLETED";
            }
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
    private static readonly SolidColorBrush ActiveGold = Freeze(0xE5, 0xB5, 0x52);
    private static readonly SolidColorBrush Transparent = Brushes.Transparent;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? ActiveGold : Transparent;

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
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Length >= 2
            && values[0] is int entryId
            && values[1] is int selectedId
            && entryId == selectedId)
        {
            return Visibility.Visible;
        }

        return Visibility.Collapsed;
    }

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        [];
}

public sealed class EntrySelectedToBorderBrushConverter : IMultiValueConverter
{
    private static readonly SolidColorBrush SelectedBrush = Freeze(0x55, 0xE5, 0xB5, 0x52);

    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Length >= 2
            && values[0] is int entryId
            && values[1] is int selectedId
            && entryId == selectedId)
        {
            return SelectedBrush;
        }

        return Brushes.Transparent;
    }

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        [];

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

