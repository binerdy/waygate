using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.Core.Battles;

namespace Waygate.App.Controls.Boards;

// What lasts: bubbles while poisoned, hearts while charmed, a failing heartbeat while dying.
internal sealed class AuraPainter(SKCanvas canvas, BoardScene scene, EffectStyle style)
{
    private const float Smallest = 12;

    private static readonly Tone Life = new(0.5, 0.95, 0.62);
    private static readonly Tone Death = new(0.95, 0.24, 0.22);
    private static readonly Tone Blank = new(0.25, 0.24, 0.27);

    private readonly SpriteBatch sprites = new();

    public static bool Has(BoardToken token) => token.Conditions.Count > 0 || token.IsConcentrating || token.IsDying;

    public static double Beat(double time) => Math.Pow(Math.Max(0, Math.Sin(time * 4.4)), 6);

    public void DrawBelow(BoardToken token, SKPoint at, float radius)
    {
        if (radius < Smallest)
        {
            return;
        }

        if (token.IsConcentrating)
        {
            RingPainter.Draw(canvas, at, radius * 1.3, radius * 0.07, new Tone(0.45, 0.68, 1), 0.55 + (0.2 * Math.Sin(scene.Now * 2)), style.Ring, scene.Now * 0.6);
        }

        if (token.IsDying)
        {
            var beat = Beat(scene.Now);
            this.sprites.Add(Sprite.Glow, at, radius * (4.4 + (0.9 * beat)), 0, Death.ToColor(0.35 + (0.5 * beat)), true);
            this.sprites.Draw(canvas);
            var wave = Ease.Fraction(scene.Now * 0.7);
            RingPainter.Draw(canvas, at, radius * (1.1 + wave), radius * 0.09 * (1 - wave), Death, 0.8 * (1 - wave), style.Ring, 0);
        }
    }

    public void DrawAbove(BoardToken token, SKPoint at, float radius)
    {
        if (radius < Smallest)
        {
            return;
        }

        var seed = Chance.SeedOf(token.Id) & 1023;
        foreach (var condition in token.Conditions.Where(c => c != Combatant.Unconscious || !token.IsHero).Take(4))
        {
            this.AddCondition(condition.ToUpperInvariant(), ConditionMark.Of(condition), at, radius, scene.Now + (seed * 0.37));
        }

        if (token.IsConcentrating)
        {
            this.Orbit(Sprite.Glow, new Tone(0.55, 0.76, 1), at, radius, scene.Now * 0.8, 3, 0.4);
        }

        this.sprites.Draw(canvas);
        if (token.IsDying || token.IsStable)
        {
            this.DrawPips(token, at, radius);
        }
    }

    private void AddCondition(string id, ConditionMark mark, SKPoint at, float radius, double time)
    {
        var tone = Tone.Mix(mark.Tone, Tone.White, 0.25);
        switch (id)
        {
            case "POISONED":
                this.Stream(Sprite.Bubble, new Tone(0.55, 0.95, 0.35), at, radius, time, 6, -1.5);
                this.Stream(Sprite.Puff, new Tone(0.3, 0.6, 0.2), at, radius, time * 0.7, 3, -1.1);
                break;
            case "CHARMED":
                this.Stream(Sprite.Heart, new Tone(1, 0.45, 0.7), at, radius, time, 4, -1.6);
                break;
            case "EXHAUSTION" or "FRIGHTENED":
                this.Stream(Sprite.Drop, new Tone(0.6, 0.8, 1), at, radius, time * 1.2, 4, 1.1);
                break;
            case "UNCONSCIOUS":
                this.Sleep(at, radius, time);
                break;
            case "STUNNED":
                this.Orbit(Sprite.Star, new Tone(1, 0.88, 0.4), new SKPoint(at.X, at.Y - (radius * 0.85f)), radius * 0.75f, time * 2.6, 4, 0.5);
                break;
            case "INVISIBLE":
                this.Orbit(Sprite.Star, new Tone(0.75, 0.92, 1), at, radius, time * 0.5, 5, 0.3);
                break;
            case "PARALYZED":
                this.Shock(at, radius, time);
                break;
            case "GRAPPLED":
                this.Chain(tone, at, radius * (float)(1.02 + (0.03 * Math.Sin(time * 5))), time * 0.5, 8);
                break;
            case "RESTRAINED":
                this.Chain(new Tone(0.78, 0.82, 0.88), at, radius * 1.02f, 0, 14);
                break;
            case "BLINDED":
                this.Fog(new Tone(0.08, 0.08, 0.12), at, radius, time, -0.18, 0.85);
                break;
            case "INCAPACITATED":
                this.Fog(new Tone(0.6, 0.6, 0.62), at, radius, time, 0, 0.45);
                break;
            case "DEAFENED":
                this.Hush(tone, at, radius, time);
                break;
            case "PETRIFIED" or "PRONE":
                break;
            default:
                this.Stream(style.Spark, tone, at, radius, time, 4, -1.1);
                break;
        }

        this.Stream(style.Ornament, Tone.Mix(tone, style.Tint, 0.4), at, radius, time * 0.6, 2, style.Weight > 0 ? 0.9 : -1.3, 0.6);
    }

    private void Stream(Sprite sprite, Tone tone, SKPoint at, float radius, double time, int count, double way, double strength = 1)
    {
        for (var i = 0; i < count; i++)
        {
            var share = Ease.Fraction((time * 0.45) + (i / (double)count));
            var column = Ease.Fraction((i * 0.618) + 0.2) - 0.5;
            var x = at.X + (radius * ((column * 1.5) + (0.14 * Math.Sin((time * 3) + (i * 2)))));
            var y = at.Y + (radius * ((way < 0 ? 0.55 : -0.7) + (way * share)));
            this.sprites.Add(sprite, new SKPoint((float)x, (float)y), radius * (0.42 + (0.16 * (i % 3))) * (0.7 + (0.4 * share)), 0, tone.ToColor(strength * 0.95 * Math.Sin(Math.PI * share)), false);
        }
    }

    private void Orbit(Sprite sprite, Tone tone, SKPoint at, float radius, double time, int count, double flatness)
    {
        for (var i = 0; i < count; i++)
        {
            var angle = time + (i * Math.Tau / count);
            var spot = new SKPoint((float)(at.X + (Math.Cos(angle) * radius * 1.15)), (float)(at.Y + (Math.Sin(angle) * radius * 1.15 * flatness)));
            this.sprites.Add(sprite, spot, radius * (0.55 + (0.12 * Math.Sin(angle))), angle * 0.5, tone.ToColor(0.75 + (0.25 * Math.Sin(angle))), true);
        }
    }

    private void Sleep(SKPoint at, float radius, double time)
    {
        for (var i = 0; i < 3; i++)
        {
            var share = Ease.Fraction((time * 0.3) + (i / 3.0));
            var spot = new SKPoint((float)(at.X + (radius * (0.35 + (0.7 * share) + (0.1 * Math.Sin(share * 9))))), (float)(at.Y - (radius * (0.5 + (1.1 * share)))));
            this.sprites.Add(Sprite.Zed, spot, radius * (0.25 + (0.35 * share)), -0.25, new Tone(0.72, 0.84, 1).ToColor(Math.Sin(Math.PI * share)), false);
        }
    }

    private void Shock(SKPoint at, float radius, double time)
    {
        var step = Math.Floor(time * 5);
        var chance = new Chance((long)step);
        var fade = 1 - Ease.Fraction(time * 5);
        for (var i = 0; i < 3; i++)
        {
            var angle = chance.Between(0, Math.Tau);
            var spot = new SKPoint((float)(at.X + (Math.Cos(angle) * radius * 0.85)), (float)(at.Y + (Math.Sin(angle) * radius * 0.85)));
            this.sprites.Add(Sprite.Bolt, spot, radius * 0.9, angle + chance.Between(-0.6, 0.6), new Tone(1, 0.92, 0.5).ToColor(fade), true);
        }
    }

    private void Chain(Tone tone, SKPoint at, float radius, double turn, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var angle = turn + (i * Math.Tau / count);
            var spot = new SKPoint((float)(at.X + (Math.Cos(angle) * radius)), (float)(at.Y + (Math.Sin(angle) * radius)));
            this.sprites.Add(Sprite.Link, spot, radius * Math.Tau / count * 1.45, angle + (Math.PI / 2), tone.ToColor(), false);
        }
    }

    private void Fog(Tone tone, SKPoint at, float radius, double time, double height, double strength)
    {
        for (var i = 0; i < 5; i++)
        {
            var x = at.X + (radius * (((i - 2) * 0.36) + (0.1 * Math.Sin(time + i))));
            this.sprites.Add(Sprite.Puff, new SKPoint((float)x, (float)(at.Y + (radius * (height + (0.05 * Math.Sin((time * 1.3) + (i * 2))))))), radius * 1.05, (time * 0.3) + i, tone.ToColor(strength), false);
        }
    }

    private void Hush(Tone tone, SKPoint at, float radius, double time)
    {
        foreach (var side in new[] { -1, 1 })
        {
            var share = Ease.Fraction(time * 0.6);
            this.sprites.Add(Sprite.Bubble, new SKPoint(at.X + (side * radius), at.Y), radius * (1.1 - (0.8 * share)), 0, tone.ToColor(share), false);
        }
    }

    private void DrawPips(BoardToken token, SKPoint at, float radius)
    {
        using var paint = new SKPaint { IsAntialias = true };
        var pip = Math.Clamp(radius * 0.15f, 3.2f, 9);
        for (var i = 0; i < 6; i++)
        {
            var isLife = i < 3;
            var isFilled = isLife ? 3 - i <= token.DeathSaveSuccesses : i - 3 < token.DeathSaveFailures;
            var x = at.X + ((i - 2.5f) * pip * 2.7f) + (isLife ? -pip : pip);
            paint.Color = SKColors.Black.WithAlpha(210);
            canvas.DrawCircle(x, at.Y - (radius * 1.3f), pip * 1.35f, paint);
            paint.Color = (isFilled, isLife) switch
            {
                (true, true) => Life.ToColor(),
                (true, false) => Death.ToColor(),
                _ => Blank.ToColor(),
            };
            canvas.DrawCircle(x, at.Y - (radius * 1.3f), pip, paint);
        }
    }
}
