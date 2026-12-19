namespace PokeLog.Android.Controls;

/// <summary>
/// Lightweight GraphicsView drawable rendering PokéLog's HeartGold completion ring.
/// </summary>
public sealed class CompletionRingDrawable : IDrawable
{
    private static readonly Color TrackColor = Color.FromArgb("#262E3B");
    private static readonly Color AccentColor = Color.FromArgb("#F5B041");

    public double Percent { get; set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float stroke = 9f;
        float size = Math.Min(dirtyRect.Width, dirtyRect.Height) - stroke;
        if (size <= 0)
            return;

        float x = dirtyRect.Center.X - size / 2f;
        float y = dirtyRect.Center.Y - size / 2f;

        canvas.Antialias = true;
        canvas.StrokeSize = stroke;
        canvas.StrokeLineCap = LineCap.Round;

        // Background track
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
