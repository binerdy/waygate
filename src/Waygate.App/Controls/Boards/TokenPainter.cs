using SkiaSharp;
using Waygate.App.Controls.Graphs;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;
using Waygate.Core.Battles;

namespace Waygate.App.Controls.Boards;

internal sealed class TokenPainter(SKCanvas canvas, SKSize size, BoardScene scene, PictureShelf shelf, ThemePalette palette)
{
    private const int MostBadges = 4;
    private const float Top = -90;

    private static readonly Tone Blood = new(0.62, 0.08, 0.07);

    private readonly AuraPainter auras = new(canvas, scene, EffectStyle.Of(palette));
    private readonly Tone deep = Tone.Of(palette.StageDeep);
    private readonly Tone accent = Tone.Of(palette.Accent);
    private readonly Tone danger = Tone.Of(palette.Danger);
    private readonly Tone success = Tone.Of(palette.Success);
    private readonly List<SKRect> named = [];
    private readonly float unit = (float)(scene.Grid.CellSize * scene.View.Scale);

    public void Draw()
    {
        var ordered = scene.Tokens
            .OrderBy(v => v.Token.Id == scene.DraggedId)
            .ThenBy(v => scene.Timeline.MoveOf(v.Token.Id) is not null)
            .ThenByDescending(v => v.Token.IsMarker)
            .ThenByDescending(v => v.Token.IsDown && !IsFallenHero(v.Token))
            .ThenBy(v => v.Token.IsCurrent)
            .ThenByDescending(v => v.Token.Size);
        foreach (var view in ordered)
        {
            this.DrawToken(view);
        }
    }

    private static void DrawArc(SKCanvas on, SKPoint at, float radius, double share, SKPaint paint)
    {
        using var builder = new SKPathBuilder();
        builder.AddArc(new SKRect(at.X - radius, at.Y - radius, at.X + radius, at.Y + radius), Top, (float)(359.9 * share));
        using var arc = builder.Detach();
        on.DrawPath(arc, paint);
    }

    private static string InitialsOf(string label)
    {
        var words = label.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var first = words.FirstOrDefault() ?? "?";
        var last = words.Length > 1 ? words[^1] : string.Empty;
        var isNumbered = last.All(char.IsDigit);
        return string.Concat(first[..1].ToUpperInvariant(), isNumbered ? last : last[..1].ToUpperInvariant());
    }

    private static double VisibilityOf(BoardToken token, double now)
    {
        if (token.IsHidden)
        {
            return 0.48;
        }

        return token.Conditions.Contains("invisible") ? 0.55 + (0.15 * Math.Sin(now * 1.8)) : 1;
    }

    private static double PallorOf(TokenView view)
    {
        if (view.Token.Conditions.Contains("petrified"))
        {
            return 1;
        }

        return IsFallenHero(view.Token) ? 0 : view.Fall;
    }

    // A hero who may still live is no corpse.
    private static bool IsFallenHero(BoardToken token) => token.IsDying || token.IsStable;

    private static IReadOnlyList<string> ShownConditions(BoardToken token) => IsFallenHero(token) ? [.. token.Conditions.Where(c => c != Combatant.Unconscious)] : token.Conditions;

    private static float[] Faded(float share)
    {
        float Mix(float own, float grey) => (own * (1 - share)) + (grey * share * 0.75f);
        return
        [
            Mix(1, 0.3f), Mix(0, 0.59f), Mix(0, 0.11f), 0, 0,
            Mix(0, 0.3f), Mix(1, 0.59f), Mix(0, 0.11f), 0, 0,
            Mix(0, 0.3f), Mix(0, 0.59f), Mix(1, 0.11f), 0, 0,
            0, 0, 0, 1, 0,
        ];
    }

    private void DrawToken(TokenView view)
    {
        var pose = TokenPose.Of(scene, view);
        var at = scene.CellToScreen(view.CenterX + pose.X, view.CenterY + pose.Y);
        var isDragged = view.Token.Id == scene.DraggedId;
        var isHovered = view.Token.Id == scene.HoveredId;
        var throb = view.Token.IsDying ? 0.07 * AuraPainter.Beat(scene.Now) : 0;
        var fallen = IsFallenHero(view.Token) ? 0.24 + throb : -0.12;
        var grown = pose.Scale * Ease.Overshoot(view.Presence) * (1 + (fallen * view.Fall)) * (isDragged ? 1.12 : 1) * (isHovered ? 1.04 : 1);
        var radius = (float)(this.unit * view.Token.Size * 0.4 * grown);
        if (radius < 1 || at.X < -radius * 2 || at.Y < -radius * 2 || at.X > size.Width + (radius * 2) || at.Y > size.Height + (radius * 2))
        {
            return;
        }

        var visible = VisibilityOf(view.Token, scene.Now);
        this.DrawShadow(at, radius, isDragged ? 0.34f : 0.1f, visible);
        this.DrawMarks(view.Token, at, radius);
        this.auras.DrawBelow(view.Token, at, radius);
        if (visible < 1)
        {
            using var faded = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * visible)) };
            canvas.SaveLayer(SKRect.Create(at.X - (radius * 1.6f), at.Y - (radius * 1.6f), radius * 3.2f, radius * 3.2f), faded);
        }

        var isProne = view.Token.Conditions.Contains("prone");
        if (isProne)
        {
            canvas.Save();
            canvas.RotateDegrees(-14, at.X, at.Y);
            canvas.Scale(1.06f, 0.66f, at.X, at.Y);
        }

        this.DrawFace(view, at, radius);
        this.DrawRim(view, at, radius, pose.Flash);
        if (isProne)
        {
            canvas.Restore();
        }

        if (visible < 1)
        {
            canvas.Restore();
        }

        this.auras.DrawAbove(view.Token, at, radius);
        this.DrawBadges(view.Token, at, radius);
        this.DrawName(view.Token, at, radius, isHovered);
    }

    private void DrawShadow(SKPoint at, float radius, float lift, double visible)
    {
        var center = new SKPoint(at.X + (radius * lift * 0.5f), at.Y + (radius * (lift + 0.06f)));
        using var shade = SKShader.CreateRadialGradient(center, radius * 1.22f, [SKColors.Black.WithAlpha((byte)(170 * visible)), SKColors.Transparent], [0.76f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shade };
        canvas.DrawCircle(center, radius * 1.22f, paint);
    }

    private void DrawMarks(BoardToken token, SKPoint at, float radius)
    {
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round };
        if (token.IsCurrent)
        {
            var pulse = 0.5 + (0.5 * Math.Sin(scene.Now * 3.2));
            using var glow = SKShader.CreateRadialGradient(at, radius * 1.75f, [this.accent.ToColor(0.55 + (0.25 * pulse)), this.accent.ToColor(0)], [0.6f, 1], SKShaderTileMode.Clamp);
            using var light = new SKPaint { Shader = glow };
            canvas.DrawCircle(at, radius * 1.75f, light);
            var ring = radius * 1.34f;
            using var dash = SKPathEffect.CreateDash([ring * 0.55f, ring * 0.235f], (float)(scene.Now * -ring * 0.35));
            paint.PathEffect = dash;
            paint.StrokeWidth = Math.Max(1.8f, radius * 0.09f);
            paint.Color = Tone.Mix(this.accent, Tone.White, 0.25).ToColor();
            canvas.DrawCircle(at, ring, paint);
            paint.PathEffect = null;
        }

        if (token.IsTargetable)
        {
            var share = Ease.Fraction(scene.Now * 0.8);
            paint.StrokeWidth = Math.Max(1.6f, radius * 0.1f);
            paint.Color = this.danger.ToColor(0.95);
            canvas.DrawCircle(at, radius * 1.24f, paint);
            paint.StrokeWidth *= (float)(1 - (share * 0.7));
            paint.Color = this.danger.ToColor(0.8 * (1 - share));
            canvas.DrawCircle(at, (float)(radius * (1.24 + (0.42 * share))), paint);
        }

        if (token.IsSelected)
        {
            paint.StrokeWidth = Math.Max(4, radius * 0.24f);
            paint.Color = this.accent.ToColor(0.4);
            canvas.DrawCircle(at, radius * 1.22f, paint);
            paint.StrokeWidth = Math.Max(2, radius * 0.1f);
            paint.Color = SKColors.White;
            canvas.DrawCircle(at, radius * 1.22f, paint);
        }
    }

    private void DrawFace(TokenView view, SKPoint at, float radius)
    {
        var token = view.Token;
        var pallor = PallorOf(view);
        var tone = Tone.Of(token.Color).Grey(0.75 * pallor) * (1 - (0.35 * view.Fall));
        using var paint = new SKPaint { IsAntialias = true };
        using var fill = SKShader.CreateRadialGradient(new SKPoint(at.X - (radius * 0.3f), at.Y - (radius * 0.45f)), radius * 1.7f, [Tone.Mix(tone, Tone.White, 0.3).ToColor(), tone.ToColor(), (tone * 0.5).ToColor()], [0, 0.42f, 1], SKShaderTileMode.Clamp);
        paint.Shader = fill;
        canvas.DrawCircle(at, radius, paint);
        paint.Shader = null;
        if (shelf.Portrait(token.PictureId) is { } portrait)
        {
            using var grey = pallor > 0 ? SKColorFilter.CreateColorMatrix(Faded((float)pallor)) : null;
            paint.ColorFilter = grey;
            canvas.Save();
            using var builder = new SKPathBuilder();
            builder.AddCircle(at.X, at.Y, radius * 0.96f);
            using var round = builder.Detach();
            canvas.ClipPath(round, SKClipOperation.Intersect, true);
            canvas.DrawImage(portrait, new SKRect(at.X - radius, at.Y - radius, at.X + radius, at.Y + radius), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), paint);
            canvas.Restore();
        }
        else if (radius > 6)
        {
            this.DrawSign(token, tone, at, radius);
        }

        if (token.IsDying)
        {
            using var blood = SKShader.CreateRadialGradient(at, radius, [Blood.ToColor(0.1 * view.Fall), Blood.ToColor((0.6 + (0.3 * AuraPainter.Beat(scene.Now))) * view.Fall)], [0.25f, 1], SKShaderTileMode.Clamp);
            paint.ColorFilter = null;
            paint.Color = SKColors.White;
            paint.Shader = blood;
            canvas.DrawCircle(at, radius, paint);
        }
    }

    private void DrawSign(BoardToken token, Tone tone, SKPoint at, float radius)
    {
        using var paint = new SKPaint { IsAntialias = true };
        if (token.Icon.Length > 0)
        {
            using var symbol = Fonts.ForSymbol(token.Icon, radius * 1.05);
            paint.Color = SKColors.White;
            canvas.DrawText(token.Icon, at.X, at.Y + (float)Fonts.Baseline(symbol), SKTextAlign.Center, symbol, paint);
            return;
        }

        if (token.Kind.Length > 0)
        {
            var drawing = KindMark.Of(token.Kind).Drawing;
            var scale = radius * 1.15f / 24;
            canvas.Save();
            canvas.Translate(at.X - (12 * scale), at.Y - (12 * scale));
            canvas.Scale(scale);
            paint.Color = SKColors.Black.WithAlpha(110);
            canvas.Translate(0, 1.2f);
            canvas.DrawPath(drawing, paint);
            canvas.Translate(0, -1.2f);
            paint.Color = SKColors.White;
            canvas.DrawPath(drawing, paint);
            canvas.Restore();
            return;
        }

        var initials = InitialsOf(token.Label);
        using var font = Fonts.For(initials, palette.DisplayFont, radius * (initials.Length > 2 ? 0.75 : 0.95), true);
        var baseline = at.Y + (float)Fonts.Baseline(font);
        var isBright = tone.Brightness > 0.6;
        paint.Color = isBright ? SKColors.White.WithAlpha(90) : SKColors.Black.WithAlpha(110);
        canvas.DrawText(initials, at.X, baseline + Math.Max(1, radius * 0.05f), SKTextAlign.Center, font, paint);
        paint.Color = isBright ? (tone * 0.2).ToColor() : SKColors.White;
        canvas.DrawText(initials, at.X, baseline, SKTextAlign.Center, font, paint);
    }

    private void DrawRim(TokenView view, SKPoint at, float radius, double flash)
    {
        var token = view.Token;
        var tone = Tone.Of(token.Color).Grey(0.7 * view.Fall);
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke };
        paint.StrokeWidth = Math.Max(1.5f, radius * 0.17f);
        paint.Color = (this.deep * 0.8).ToColor();
        canvas.DrawCircle(at, radius, paint);
        if (token.HealthShare is not null)
        {
            this.DrawHealth(view, at, radius, paint);
        }
        else
        {
            using var bevel = SKShader.CreateLinearGradient(new SKPoint(at.X - radius, at.Y - radius), new SKPoint(at.X + radius, at.Y + radius), [Tone.Mix(tone, Tone.White, 0.55).ToColor(), tone.ToColor(), (tone * 0.55).ToColor()], SKShaderTileMode.Clamp);
            using var dash = token.IsHidden ? SKPathEffect.CreateDash([radius * 0.3f, radius * 0.2f], 0) : null;
            paint.Shader = bevel;
            paint.PathEffect = dash;
            paint.Color = SKColors.White;
            paint.StrokeWidth = Math.Max(1, radius * 0.11f);
            canvas.DrawCircle(at, radius, paint);
            paint.Shader = null;
            paint.PathEffect = null;
        }

        if (IsFallenHero(token))
        {
            paint.StrokeWidth = Math.Max(2, radius * 0.16f);
            paint.Color = (token.IsDying ? Tone.Mix(this.danger, Tone.White, 0.25 * AuraPainter.Beat(scene.Now)) : this.success).ToColor(view.Fall);
            canvas.DrawCircle(at, radius, paint);
        }
        else if (view.Fall > 0 && token.IsHero)
        {
            using var candle = Fonts.ForSymbol("🕯", radius * 1.2);
            paint.Style = SKPaintStyle.Fill;
            paint.Color = SKColors.White.WithAlpha((byte)(255 * view.Fall));
            canvas.DrawText("🕯", at.X, at.Y + (float)Fonts.Baseline(candle), SKTextAlign.Center, candle, paint);
            paint.Style = SKPaintStyle.Stroke;
        }
        else if (view.Fall > 0)
        {
            this.DrawCross(at, radius * 0.5f, view.Fall);
        }

        if (flash > 0)
        {
            paint.Style = SKPaintStyle.Fill;
            paint.Color = SKColors.White.WithAlpha((byte)(190 * flash * flash));
            canvas.DrawCircle(at, radius, paint);
        }
    }

    private void DrawHealth(TokenView view, SKPoint at, float radius, SKPaint paint)
    {
        var share = Ease.Clamp(view.Health);
        var goal = Ease.Clamp(view.Token.HealthShare ?? 1);
        var tone = share > 0.5 ? Tone.Mix(new Tone(0.95, 0.75, 0.25), this.success, (share - 0.5) * 2) : Tone.Mix(this.danger, new Tone(0.95, 0.75, 0.25), share * 2);
        paint.StrokeWidth = Math.Max(1.2f, radius * 0.12f);
        paint.Color = new Tone(0.22, 0.2, 0.2).ToColor();
        canvas.DrawCircle(at, radius, paint);
        paint.StrokeCap = SKStrokeCap.Butt;
        if (share > goal)
        {
            paint.Color = SKColors.White;
            DrawArc(canvas, at, radius, share, paint);
            share = goal;
        }

        if (share > 0)
        {
            paint.Color = tone.ToColor();
            DrawArc(canvas, at, radius, share, paint);
        }

        paint.StrokeWidth = Math.Max(1, radius * 0.045f);
        paint.Color = Tone.Of(view.Token.Color).Grey(0.7 * view.Fall).ToColor();
        canvas.DrawCircle(at, radius * 0.915f, paint);
    }

    private void DrawCross(SKPoint at, float reach, double share)
    {
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round };
        var first = (float)Ease.Out(Ease.Share(share, 0, 0.6));
        var second = (float)Ease.Out(Ease.Share(share, 0.4, 0.6));
        foreach (var (width, tone) in new[] { (0.42f, this.deep), (0.24f, Tone.Mix(Blood, this.danger, 0.55)) })
        {
            paint.StrokeWidth = reach * width;
            paint.Color = tone.ToColor(Math.Min(1, share * 2));
            canvas.DrawLine(at.X - reach, at.Y - reach, at.X - reach + (2 * reach * first), at.Y - reach + (2 * reach * first), paint);
            if (second > 0)
            {
                canvas.DrawLine(at.X + reach, at.Y - reach, at.X + reach - (2 * reach * second), at.Y - reach + (2 * reach * second), paint);
            }
        }
    }

    private void DrawBadges(BoardToken token, SKPoint at, float radius)
    {
        var conditions = ShownConditions(token);
        if (conditions.Count == 0 || radius < 11)
        {
            return;
        }

        var badge = Math.Clamp(radius * 0.29f, 6.5f, 15);
        var count = Math.Min(conditions.Count, MostBadges);
        var step = 2.15 * badge / (radius * 1.02);
        for (var i = 0; i < count; i++)
        {
            var angle = (-Math.PI / 4) + ((i - ((count - 1) / 2.0)) * step);
            var spot = new SKPoint((float)(at.X + (Math.Cos(angle) * radius * 1.02)), (float)(at.Y + (Math.Sin(angle) * radius * 1.02)));
            var isRest = i == MostBadges - 1 && conditions.Count > MostBadges;
            this.DrawBadge(isRest ? new ConditionMark($"+{conditions.Count - i}", new Tone(0.35, 0.35, 0.4)) : ConditionMark.Of(conditions[i]), spot, badge);
        }
    }

    private void DrawBadge(ConditionMark mark, SKPoint at, float radius)
    {
        using var paint = new SKPaint { IsAntialias = true, Color = this.deep.ToColor() };
        canvas.DrawCircle(at, radius * 1.16f, paint);
        paint.Color = Tone.Mix(mark.Tone, Tone.White, 0.12).ToColor();
        canvas.DrawCircle(at, radius, paint);
        var isWord = char.IsAscii(mark.Icon[0]);
        using var font = isWord ? Fonts.Of(Fonts.Reading, radius * 1.15, true) : Fonts.ForSymbol(mark.Icon, radius * 1.2);
        paint.Color = SKColors.White;
        canvas.DrawText(mark.Icon, at.X, at.Y + (float)Fonts.Baseline(font), SKTextAlign.Center, font, paint);
    }

    private Tone NameToneOf(BoardToken token)
    {
        if (token.IsDying)
        {
            return Tone.Mix(this.danger, Tone.White, 0.35);
        }

        return token.IsCurrent ? Tone.Mix(this.accent, Tone.White, 0.3) : Tone.Of(palette.Text);
    }

    private bool IsNamed(SKRect place) => this.named.Exists(n => n.IntersectsWith(place));

    private void DrawName(BoardToken token, SKPoint at, float radius, bool isHovered)
    {
        if (token.Label.Length == 0 || (!isHovered && radius < 17 && !(token.IsMarker && radius > 5) && !IsFallenHero(token)))
        {
            return;
        }

        var height = Math.Clamp(radius * 0.4, 10.5, 16);
        using var font = Fonts.For(token.Label, Fonts.Reading, height, true);
        var name = Fonts.Shorten(token.Label, font, isHovered || token.IsMarker || IsFallenHero(token) ? 260 : Math.Max(56, this.unit * token.Size * 1.05));
        var width = font.MeasureText(name) + (float)height;
        var tall = (float)height * 1.4f;
        SKRect[] places = [SKRect.Create(at.X - (width / 2), at.Y + (radius * 1.08f) + 1, width, tall), SKRect.Create(at.X - (width / 2), at.Y - (radius * 1.08f) - tall - 1, width, tall)];
        var isCrowded = token.IsMarker && !isHovered && Array.TrueForAll(places, this.IsNamed);
        if (isCrowded)
        {
            return;
        }

        var box = token.IsMarker && this.IsNamed(places[0]) ? places[1] : places[0];
        this.named.Add(box);
        using var paint = new SKPaint { IsAntialias = true, Color = this.deep.ToColor(isHovered ? 0.95 : 0.72) };
        canvas.DrawRoundRect(box, box.Height / 2, box.Height / 2, paint);
        var tone = this.NameToneOf(token);
        paint.Color = tone.ToColor(token.IsHidden ? 0.7 : 1);
        canvas.DrawText(name, box.MidX, box.MidY + (float)Fonts.Baseline(font), SKTextAlign.Center, font, paint);
    }
}
