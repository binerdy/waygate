using SkiaSharp;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Painting;

internal static class Runes
{
    public const int Count = 18;

    private static readonly Lazy<SKPath[]> Letters = new(() => [.. Enumerable.Range(0, Count).Select(Draw)]);

    public static SKPath Get(int index) => Letters.Value[index % Count];

    private static SKPath Draw(int index)
    {
        var chance = new Chance(index + 4100);
        using var builder = new SKPathBuilder();
        builder.MoveTo(0, -0.5f);
        builder.LineTo(0, 0.5f);
        var twigs = 1 + chance.Below(3);
        for (var i = 0; i < twigs; i++)
        {
            var y = (float)((chance.Below(4) * 0.25) - 0.5);
            var side = chance.Next() < 0.5 ? -0.3f : 0.3f;
            builder.MoveTo(0, y);
            builder.LineTo(side, y + (chance.Next() < 0.6 ? 0.25f : -0.2f));
            if (chance.Next() < 0.35)
            {
                builder.LineTo(0, y + 0.45f);
            }
        }

        if (chance.Next() < 0.4)
        {
            builder.AddCircle(chance.Next() < 0.5 ? 0.22f : -0.22f, chance.Next() < 0.5 ? 0.3f : -0.3f, 0.07f);
        }

        return builder.Detach();
    }
}
