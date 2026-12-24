using SkiaSharp;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Scenery;

// Every fir is 100 high with its foot at 0,0.
internal static class Fir
{
    private static readonly SKPath[] Distant = [.. Enumerable.Range(1, 6).Select(i => Grow(i, 12, 0.4))];
    private static readonly SKPath[] Close = [.. Enumerable.Range(20, 5).Select(i => Grow(i, 24, 0.66))];

    public static void Draw(SKCanvas canvas, SKPaint paint, SKPoint foot, double height, int kind) => Draw(canvas, paint, foot, height, 0, Distant[kind % Distant.Length]);

    public static void DrawClose(SKCanvas canvas, SKPaint paint, SKPoint foot, double height, double lean, int kind) => Draw(canvas, paint, foot, height, lean, Close[kind % Close.Length]);

    private static void Draw(SKCanvas canvas, SKPaint paint, SKPoint foot, double height, double lean, SKPath shape)
    {
        canvas.Save();
        canvas.Translate(foot.X, foot.Y);
        canvas.RotateDegrees((float)lean);
        canvas.Scale((float)(height / 100));
        canvas.DrawPath(shape, paint);
        canvas.Restore();
    }

    private static SKPath Grow(int seed, int tiers, double core)
    {
        var chance = new Chance(seed);
        var width = chance.Between(19, 25);
        using var builder = new SKPathBuilder();
        foreach (var side in (ReadOnlySpan<int>)[1, -1])
        {
            builder.MoveTo(0, -100);
            for (var i = 1; i <= tiers; i++)
            {
                var share = (double)i / tiers;
                var reach = (1.5 + (width * Math.Pow(share, 0.85))) * chance.Between(0.62, 1.12);
                var y = -98 + (92 * share);
                builder.QuadTo((float)(side * reach * (core + 0.12)), (float)(y - (30.0 / tiers)), (float)(side * reach), (float)(y + chance.Between(-1, 1.5)));
                builder.LineTo((float)(side * reach * core), (float)(y - (12.0 / tiers)));
            }

            builder.LineTo(side * 2.2f, -7);
            builder.LineTo(side * 2.6f, 5);
            builder.LineTo(0, 5);
            builder.Close();
        }

        return builder.Detach();
    }
}
