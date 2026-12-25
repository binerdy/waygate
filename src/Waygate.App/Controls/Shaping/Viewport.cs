using SkiaSharp;

namespace Waygate.App.Controls.Shaping;

internal sealed class Viewport(double smallest, double largest)
{
    private double targetScale = 1;
    private double targetX;
    private double targetY;

    public double Scale { get; private set; } = 1;

    public double X { get; private set; }

    public double Y { get; private set; }

    public bool IsMoving => Math.Abs(this.targetScale - this.Scale) > this.Scale * 0.001 || Math.Abs(this.targetX - this.X) > 0.3 || Math.Abs(this.targetY - this.Y) > 0.3;

    public SKMatrix Matrix => SKMatrix.CreateScaleTranslation((float)this.Scale, (float)this.Scale, (float)this.X, (float)this.Y);

    public SKPoint ToScreen(double x, double y) => new((float)((x * this.Scale) + this.X), (float)((y * this.Scale) + this.Y));

    public SKPoint ToWorld(SKPoint point) => new((float)((point.X - this.X) / this.Scale), (float)((point.Y - this.Y) / this.Scale));

    public void Advance(double seconds)
    {
        if (!this.IsMoving)
        {
            this.Settle();
            return;
        }

        var share = 1 - Math.Exp(-seconds * 14);
        this.Scale = Ease.Lerp(this.Scale, this.targetScale, share);
        this.X = Ease.Lerp(this.X, this.targetX, share);
        this.Y = Ease.Lerp(this.Y, this.targetY, share);
    }

    public void Settle()
    {
        this.Scale = this.targetScale;
        this.X = this.targetX;
        this.Y = this.targetY;
    }

    public void Pan(double x, double y)
    {
        this.X += x;
        this.Y += y;
        this.targetX += x;
        this.targetY += y;
    }

    public void Zoom(SKPoint around, double factor)
    {
        var scale = Math.Clamp(this.targetScale * factor, smallest, largest);
        var change = scale / this.targetScale;
        this.targetX = around.X - ((around.X - this.targetX) * change);
        this.targetY = around.Y - ((around.Y - this.targetY) * change);
        this.targetScale = scale;
    }

    // The middle of the screen always shows a part of the world, so it cannot get lost.
    public void KeepOn(SKRect world, SKSize size)
    {
        this.targetX = Inside(this.targetX, world.Left, world.Right, size.Width, this.targetScale);
        this.targetY = Inside(this.targetY, world.Top, world.Bottom, size.Height, this.targetScale);
        this.X = Inside(this.X, world.Left, world.Right, size.Width, this.Scale);
        this.Y = Inside(this.Y, world.Top, world.Bottom, size.Height, this.Scale);
    }

    public void Center(double x, double y, SKSize size)
    {
        this.targetX = (size.Width / 2) - (x * this.targetScale);
        this.targetY = (size.Height / 2) - (y * this.targetScale);
    }

    public void Show(double x, double y, double scale, SKSize size)
    {
        this.targetScale = Math.Clamp(Math.Max(scale, this.targetScale), smallest, largest);
        this.Center(x, y, size);
    }

    public void Fit(SKRect world, SKSize size, double margin)
    {
        var wide = Math.Max(1, size.Width - (2 * margin)) / Math.Max(1, world.Width);
        var high = Math.Max(1, size.Height - (2 * margin)) / Math.Max(1, world.Height);
        this.targetScale = Math.Clamp(Math.Min(wide, high), smallest, largest);
        this.Center(world.MidX, world.MidY, size);
    }

    private static double Inside(double offset, double from, double to, double length, double scale) => Math.Clamp(offset, (length / 2) - (to * scale), (length / 2) - (from * scale));
}
