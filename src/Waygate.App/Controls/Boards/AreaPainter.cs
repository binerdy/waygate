using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.Core.Catalog;

namespace Waygate.App.Controls.Boards;

internal sealed class AreaPainter(SKCanvas canvas, SpriteBatch sprites, BoardScene scene, EffectStyle style)
{
    private readonly float unit = (float)(scene.Grid.CellSize * scene.View.Scale);

    public void DrawGround(BoardEffect effect)
    {
        var tone = ToneOf(effect);
        using var paint = new SKPaint { IsAntialias = true };
        foreach (var (cell, age) in this.Aged(effect))
        {
            var strength = Ease.Share(age, 0, 0.08) * (1 - Ease.Smooth(Ease.Share(age, 0.25, 0.75)));
            var from = scene.CellToScreen(cell.X, cell.Y);
            paint.Color = Tone.Mix(tone, Tone.White, 0.5 * (1 - Ease.Share(age, 0, 0.25))).ToColor(0.62 * strength);
            canvas.DrawRect(SKRect.Create(from.X, from.Y, this.unit, this.unit), paint);
        }
    }

    public void DrawAbove(BoardEffect effect)
    {
        var tone = ToneOf(effect);
        var sprite = EffectLook.SpriteOf(effect.Style);
        var isLight = sprite is Sprite.Star or Sprite.Bolt or Sprite.Flame or Sprite.Rune;
        foreach (var (cell, age) in this.Aged(effect))
        {
            var chance = new Chance((cell.X * 977) + cell.Y);
            for (var i = 0; i < 4; i++)
            {
                var share = Ease.Share(age, chance.Between(0, 0.15), chance.Between(0.35, 0.8));
                var spot = scene.CellToScreen(cell.X + chance.Next(), cell.Y + chance.Next() - (0.7 * Ease.Out(share)));
                var size = this.unit * chance.Between(0.35, 0.85);
                if (share is <= 0 or >= 1)
                {
                    continue;
                }

                var isOrnament = i == 3;
                var fade = Math.Min(1, 2 * (1 - share));
                sprites.Add(isOrnament ? style.Ornament : sprite, spot, size * (1 - (0.4 * share)), sprite == Sprite.Shard ? chance.Between(-0.7, 0.7) : 0, (isOrnament ? Tone.Mix(tone, style.Tint, 0.6) : tone).ToColor(fade), isLight);
                sprites.Add(Sprite.Glow, spot, size * 1.7, 0, tone.ToColor(0.4 * fade), true);
            }
        }

        var (centerX, centerY) = CenterOf(effect.Path);
        var wave = Ease.Share(scene.Now, effect.Start + 0.1, 0.55);
        var reach = this.unit * Math.Sqrt(effect.Path.Count) * 0.62;
        RingPainter.Draw(canvas, scene.CellToScreen(centerX, centerY), reach * Ease.Out(wave), this.unit * 0.3 * (1 - wave), Tone.Mix(tone, Tone.White, 0.3), wave <= 0 ? 0 : 1 - wave, style.Ring, scene.Now);
    }

    private static Tone ToneOf(BoardEffect effect) => effect.Style.Length > 0 ? DamageTone.Of(effect.Style) : new Tone(0.72, 0.62, 1);

    private static (double X, double Y) CenterOf(IReadOnlyList<Cell> cells) => (cells.Average(c => c.X) + 0.5, cells.Average(c => c.Y) + 0.5);

    private static double Distance(Cell cell, double x, double y) => Math.Sqrt(Math.Pow(cell.X + 0.5 - x, 2) + Math.Pow(cell.Y + 0.5 - y, 2));

    // The wave starts at whoever stands outside the area, else in its middle.
    private IEnumerable<(Cell Cell, double Age)> Aged(BoardEffect effect)
    {
        if (effect.Path.Count == 0)
        {
            return [];
        }

        var center = CenterOf(effect.Path);
        var source = scene.Find(effect.SourceId);
        var touches = source is not null && effect.Path.Min(c => Distance(c, source.CenterX, source.CenterY)) < 1 + source.Token.Size;
        var (x, y) = touches ? (source!.CenterX, source.CenterY) : center;
        var farthest = Math.Max(1, effect.Path.Max(c => Distance(c, x, y)));
        return effect.Path.Select(c => (Cell: c, Age: scene.Now - effect.Start - (0.32 * Distance(c, x, y) / farthest))).Where(c => c.Age > 0);
    }
}
