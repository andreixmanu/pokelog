namespace PokeLog.Android.Controls;

/// <summary>
/// Renders PokéLog's completion ring with a subtle ambient radial glow.
/// </summary>
public sealed class CompletionRingDrawable : IDrawable
{
    private static readonly Color TrackColor = Color.FromArgb("#1AFFFFFF");
    private static readonly Color AccentColor = Color.FromArgb("#F5B041");
    private static readonly Color GlowColor = Color.FromArgb("#1AF5B041");

    public double Percent { get; set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float stroke = 7f;
        float size = Math.Min(dirtyRect.Width, dirtyRect.Height) - stroke;
        if (size <= 0)
            return;

        float cx = dirtyRect.Center.X;
        float cy = dirtyRect.Center.Y;
        float x = cx - size / 2f;
        float y = cy - size / 2f;

        canvas.Antialias = true;

        // Soft ambient radial glow behind ring
        var glowPaint = new RadialGradientPaint
        {
            StartColor = GlowColor,
            EndColor = Colors.Transparent,
            Center = new Point(0.5, 0.5),
            Radius = 0.5,
        };
        canvas.SetFillPaint(glowPaint, dirtyRect);
        canvas.FillEllipse(dirtyRect);

        canvas.StrokeSize = stroke;
        canvas.StrokeLineCap = LineCap.Round;

        // Hairline background track
        canvas.StrokeColor = TrackColor;
        canvas.DrawEllipse(x, y, size, size);

        // Progress arc (starts at 12 o'clock, sweeps clockwise)
        float clamped = (float)Math.Clamp(Percent, 0.0, 100.0);
        if (clamped <= 0.01f)
            return;

        canvas.StrokeColor = AccentColor;
        if (clamped >= 99.99f)
        {
            canvas.DrawEllipse(x, y, size, size);
            return;
        }

        float sweep = clamped / 100f * 360f;
        canvas.DrawArc(x, y, size, size, 90f, 90f - sweep, clockwise: true, closed: false);
    }
}
