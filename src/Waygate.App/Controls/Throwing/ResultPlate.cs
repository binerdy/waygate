using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;
using Waygate.Core.Dice;

namespace Waygate.App.Controls.Throwing;

internal sealed class ResultPlate(ThemePalette palette)
{
    private const double HeadHeight = 30;
    private const float RowHeight = 24;
    private const int MostRows = 5;

    private readonly Tone panel = Tone.Of(palette.Panel);
    private readonly Tone raised = Tone.Of(palette.PanelRaised);
    private readonly Tone deep = Tone.Of(palette.StageDeep);
    private readonly Tone text = Tone.Of(palette.Text);
    private readonly Tone soft = Tone.Of(palette.TextSoft);
    private readonly Tone accent = Tone.Of(palette.Accent);
    private readonly Tone danger = Tone.Of(palette.Danger);
    private readonly Tone success = Tone.Of(palette.Success);

    // Digits of equal height; the display fonts of two themes use old-style figures.
    public static string NumberFont(ThemePalette palette) => palette.Id switch
    {
        "pirate" => "Rockwell",
        "wizard" => "Palatino Linotype",
        _ => "Cambria",
    };

    public static double Covers(SKSize size, IReadOnlyList<DiceThrow> throws)
    {
        var unit = Math.Clamp(size.Height / 900, 0.62, 1.4);
        var (_, rows) = Grid(throws.Count);
        var head = IsFromOne(throws) ? HeadHeight : 0;
        return throws.Count == 1 ? (0.015 * size.Height) + (232 * unit) : ((rows * 34) + 66 + head) * unit;
    }

    public static bool IsFromOne(IReadOnlyList<DiceThrow> throws) => throws.All(t => t.Thrower == throws[0].Thrower);

    public static float CaptionHeight(IReadOnlyList<DiceThrow> throws) => 12 + (RowHeight * Math.Min(throws.Count, MostRows));

    public void DrawCard(SKCanvas canvas, SKRect card) => this.DrawPanel(canvas, card, 0.7, this.accent, -1);

    public void DrawCaption(SKCanvas canvas, SKRect box, IReadOnlyList<DiceThrow> throws, double age)
    {
        const float Side = 16;
        using var name = Fonts.For(string.Concat(throws.Select(t => t.Thrower)), Fonts.Reading, 14, true);
        using var label = Fonts.Of(Fonts.Reading, 12.5);
        using var number = Fonts.Of(NumberFont(palette), 20, true);
        using var paint = new SKPaint { IsAntialias = true };
        var y = box.Top + 4 + (RowHeight / 2);
        foreach (var (index, thrown) in throws.Take(MostRows).Index())
        {
            var total = age > 0 ? RollText.Text(thrown.Roll.Total) : "…";
            if (index == MostRows - 1 && throws.Count > MostRows)
            {
                paint.Color = this.soft.ToColor();
                canvas.DrawText($"+{throws.Count - index}", box.Left + Side, y + (float)Fonts.Baseline(label), SKTextAlign.Left, label, paint);
                break;
            }

            paint.Color = (age > 0 ? this.RowTone(thrown) : this.soft).ToColor();
            canvas.DrawText(total, box.Right - Side, y + (float)Fonts.Baseline(number), SKTextAlign.Right, number, paint);
            var left = box.Left + Side;
            var free = box.Width - (2 * Side) - number.MeasureText(total) - 10;
            if (index == 0 || !IsFromOne(throws))
            {
                var who = Fonts.Shorten(thrown.Thrower, name, free * 0.6);
                paint.Color = Tone.Mix(this.accent, this.text, 0.15).ToColor();
                canvas.DrawText(who, left, y + (float)Fonts.Baseline(name), SKTextAlign.Left, name, paint);
                var width = name.MeasureText(who) + 8;
                left += width;
                free -= width;
            }

            paint.Color = this.soft.ToColor();
            canvas.DrawText(Fonts.Shorten(Said(thrown, age > 0), label, free), left, y + (float)Fonts.Baseline(label), SKTextAlign.Left, label, paint);
            y += RowHeight;
        }
    }

    public void Draw(SKCanvas canvas, SKSize size, DiceThrow thrown, int natural, double age)
    {
        if (age <= 0)
        {
            return;
        }

        var unit = Math.Clamp(size.Height / 900, 0.62, 1.4);
        var frame = this.Frame(natural);
        using var name = Fonts.For(thrown.Thrower, palette.DisplayFont, 19 * unit, true);
        using var label = Fonts.For(Read(thrown.Label), palette.DisplayFont, 19 * unit);
        using var small = Fonts.Of(Fonts.Reading, 18 * unit);
        using var number = Fonts.Of(NumberFont(palette), 92 * unit, true);
        var widest = Math.Min(size.Width * 0.86, 620 * unit);
        var thrower = Fonts.Shorten(thrown.Thrower, name, widest * 0.45);
        var what = Fonts.Shorten(Read(thrown.Label), label, widest * 0.5);
        var separator = thrower.Length > 0 && what.Length > 0 ? "   " : string.Empty;
        var headWidth = name.MeasureText(thrower + separator) + label.MeasureText(what);
        var parts = RollText.Breakdown(thrown.Roll);
        var partsWidth = parts.Sum(p => small.MeasureText(p.Text));
        var width = Math.Clamp(Math.Max(Math.Max(headWidth, partsWidth), 170 * unit) + (76 * unit), 250 * unit, widest + (76 * unit));
        var height = 186 * unit;
        var center = new SKPoint(size.Width / 2, (float)((size.Height * 0.985) - (height / 2) - (34 * unit)));
        var pop = Ease.Overshoot(age / 0.32);
        canvas.Save();
        canvas.Translate(center.X, center.Y + (float)((1 - pop) * 40 * unit));
        canvas.Scale((float)(0.8 + (0.2 * pop)));
        if (natural == 1)
        {
            canvas.RotateDegrees((float)(-3.4 * Ease.Out((age - 0.35) / 0.12)), (float)(-width / 2), (float)(-height / 2));
        }

        var box = SKRect.Create((float)(-width / 2), (float)(-height / 2), (float)width, (float)height);
        using var layer = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * Ease.Clamp(age / 0.16))) };
        canvas.SaveLayer(SKRect.Inflate(box, 90, 90), layer);
        this.DrawPanel(canvas, box, unit, frame, natural == 20 ? age : -1);
        using var paint = new SKPaint { IsAntialias = true };
        var y = box.Top + (float)(38 * unit);
        var x = -headWidth / 2;
        paint.Color = Tone.Mix(this.accent, this.text, 0.15).ToColor();
        canvas.DrawText(thrower, x, y, SKTextAlign.Left, name, paint);
        paint.Color = this.soft.ToColor();
        canvas.DrawText(what, x + name.MeasureText(thrower + separator), y, SKTextAlign.Left, label, paint);
        this.DrawTotal(canvas, thrown.Roll.Total, number, (float)(box.Top + (118 * unit)), frame, age);
        x = -partsWidth / 2;
        foreach (var (part, isDropped) in parts)
        {
            paint.Color = this.soft.ToColor(isDropped ? 0.55 : 1);
            canvas.DrawText(part, x, (float)(box.Top + (153 * unit)), SKTextAlign.Left, small, paint);
            x += small.MeasureText(part);
        }

        this.DrawOutcome(canvas, box, unit, thrown, natural, age);
        canvas.Restore();
        canvas.Restore();
    }

    // Several throws at once: one line each instead of one plate after the other.
    public void DrawList(SKCanvas canvas, SKSize size, IReadOnlyList<DiceThrow> throws, double age)
    {
        if (age <= 0)
        {
            return;
        }

        var unit = Math.Clamp(size.Height / 900, 0.62, 1.4);
        var (columns, rows) = Grid(throws.Count);
        var cell = new SKSize((float)Math.Min(330 * unit, size.Width * 0.94 / columns), (float)(34 * unit));
        var box = SKRect.Create((size.Width - (cell.Width * columns)) / 2, (float)(size.Height - (rows * cell.Height) - (46 * unit)), cell.Width * columns, rows * cell.Height);
        using var name = Fonts.For(string.Concat(throws.Select(t => t.Thrower)), palette.DisplayFont, 16 * unit, true);
        using var label = Fonts.Of(Fonts.Reading, 13 * unit);
        using var number = Fonts.Of(NumberFont(palette), 23 * unit, true);
        using var layer = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * Ease.Clamp(age / 0.2))) };
        canvas.SaveLayer(layer);
        var frame = SKRect.Inflate(box, (float)(16 * unit), (float)(12 * unit));
        var isFromOne = IsFromOne(throws);
        frame.Top -= isFromOne ? (float)(HeadHeight * unit) : 0;
        this.DrawPanel(canvas, frame, unit, this.accent, -1);
        using var paint = new SKPaint { IsAntialias = true };
        if (isFromOne)
        {
            paint.Color = Tone.Mix(this.accent, this.text, 0.15).ToColor();
            canvas.DrawText(throws[0].Thrower, frame.MidX, box.Top - (float)(8 * unit), SKTextAlign.Center, name, paint);
        }

        for (var i = 0; i < throws.Count; i++)
        {
            var shown = Ease.Out((age - (i * 0.04)) / 0.25);
            var left = box.Left + (i / rows * cell.Width) + (float)(12 * unit);
            var middle = box.Top + (cell.Height * (i % rows)) + (cell.Height / 2);
            var right = left + cell.Width - (float)(24 * unit);
            var thrown = throws[i];
            paint.Color = this.RowTone(thrown).ToColor(shown);
            canvas.DrawText(RollText.Text(thrown.Roll.Total), right, middle + (float)Fonts.Baseline(number), SKTextAlign.Right, number, paint);
            paint.Color = this.text.ToColor(shown);
            var who = isFromOne ? string.Empty : Fonts.Shorten(thrown.Thrower, name, cell.Width * 0.46);
            canvas.DrawText(who, left, middle + (float)Fonts.Baseline(name), SKTextAlign.Left, name, paint);
            paint.Color = this.soft.ToColor(shown);
            var at = left + (isFromOne ? 0 : name.MeasureText(who) + (float)(8 * unit));
            canvas.DrawText(Fonts.Shorten(Said(thrown, true), label, right - at - (44 * unit)), at, middle + (float)Fonts.Baseline(label), SKTextAlign.Left, label, paint);
        }

        canvas.Restore();
    }

    public void DrawTag(SKCanvas canvas, SKPoint at, string who, double unit, double opacity)
    {
        using var font = Fonts.For(who, Fonts.Reading, 12.5 * unit, true);
        var shown = Fonts.Shorten(who, font, 96 * unit);
        var width = font.MeasureText(shown) + (float)(16 * unit);
        var height = (float)(20 * unit);
        using var paint = new SKPaint { IsAntialias = true, Color = this.deep.ToColor(0.82 * opacity) };
        canvas.DrawRoundRect(at.X - (width / 2), at.Y, width, height, height / 2, height / 2, paint);
        paint.Color = this.text.ToColor(opacity);
        canvas.DrawText(shown, at.X, at.Y + (height / 2) + (float)Fonts.Baseline(font), SKTextAlign.Center, font, paint);
    }

    private static string Said(DiceThrow thrown, bool isKnown) => Read((isKnown ? thrown.Outcome : null) ?? thrown.Label) + (thrown.IsSecret ? $" · {Tr("secret")}" : string.Empty);

    private static (int Columns, int Rows) Grid(int count)
    {
        var columns = Math.Clamp((int)Math.Ceiling(count / 4.0), 1, 4);
        return (columns, (int)Math.Ceiling(count / (double)columns));
    }

    private Tone Frame(int natural) => natural switch
    {
        20 => new Tone(1, 0.84, 0.36),
        1 => this.danger,
        _ => this.accent,
    };

    private Tone RowTone(DiceThrow thrown)
    {
        if (thrown.Roll.Natural is 20 or 1)
        {
            return this.Frame(thrown.Roll.Natural);
        }

        return thrown.Outcome is { } outcome && RollText.IsBad(outcome) ? this.soft : this.text;
    }

    private void DrawPanel(SKCanvas canvas, SKRect box, double unit, Tone frame, double shimmer)
    {
        var round = (float)(palette.Id == "wizard" ? 26 * unit : 12 * unit);
        using var paint = new SKPaint { IsAntialias = true };
        using (var blur = Blur.Of(16 * unit))
        {
            paint.ImageFilter = blur;
            paint.Color = SKColors.Black.WithAlpha(170);
            canvas.DrawRoundRect(SKRect.Create(box.Left, box.Top + (float)(8 * unit), box.Width, box.Height), round, round, paint);
            paint.Color = frame.ToColor(shimmer >= 0 ? 0.6 : 0.16);
            canvas.DrawRoundRect(box, round, round, paint);
        }

        paint.ImageFilter = null;
        using (var fill = SKShader.CreateLinearGradient(new SKPoint(0, box.Top), new SKPoint(0, box.Bottom), [this.raised.ToColor(0.98), Tone.Mix(this.panel, this.deep, 0.35).ToColor(0.98)], SKShaderTileMode.Clamp))
        {
            paint.Color = SKColors.White;
            paint.Shader = fill;
            canvas.DrawRoundRect(box, round, round, paint);
        }

        paint.Shader = null;
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = (float)(2.4 * unit);
        paint.Color = frame.ToColor();
        canvas.DrawRoundRect(box, round, round, paint);
        var inner = SKRect.Inflate(box, (float)(-6 * unit), (float)(-6 * unit));
        paint.StrokeWidth = (float)(1.1 * unit);
        paint.Color = frame.ToColor(0.45);
        using var rope = palette.Id == "pirate" ? SKPathEffect.CreateDash([(float)(7 * unit), (float)(4 * unit)], 0) : null;
        paint.PathEffect = rope;
        canvas.DrawRoundRect(inner, round * 0.7f, round * 0.7f, paint);
        paint.PathEffect = null;
        this.DrawCorners(canvas, inner, unit, frame);
        if (shimmer is >= 0 and < 3)
        {
            var at = (float)(box.Left - 80 + ((box.Width + 160) * Ease.Fraction(shimmer * 0.9)));
            using var shine = SKShader.CreateLinearGradient(new SKPoint(at - 60, box.Top), new SKPoint(at + 60, box.Top + 40), [SKColors.Transparent, Tone.White.ToColor(0.22), SKColors.Transparent], SKShaderTileMode.Clamp);
            using var gloss = new SKPaint { IsAntialias = true, Shader = shine, BlendMode = SKBlendMode.Plus };
            canvas.DrawRoundRect(box, round, round, gloss);
        }
    }

    private void DrawCorners(SKCanvas canvas, SKRect inner, double unit, Tone frame)
    {
        using var paint = new SKPaint { IsAntialias = true };
        SKPoint[] corners = [new(inner.Left, inner.Top), new(inner.Right, inner.Top), new(inner.Right, inner.Bottom), new(inner.Left, inner.Bottom)];
        foreach (var corner in corners)
        {
            var at = new SKPoint(corner.X + (Math.Sign(inner.MidX - corner.X) * (float)(7 * unit)), corner.Y + (Math.Sign(inner.MidY - corner.Y) * (float)(7 * unit)));
            paint.Color = this.deep.ToColor();
            canvas.DrawCircle(at, (float)(5.6 * unit), paint);
            paint.Color = frame.ToColor();
            if (palette.Id == "wizard")
            {
                var batch = new SpriteBatch();
                batch.Add(Sprite.Star, at, 30 * unit, 0, frame.ToColor(), true);
                batch.Draw(canvas);
                continue;
            }

            canvas.DrawCircle(at, (float)(3.6 * unit), paint);
            paint.Color = Tone.Mix(frame, Tone.White, 0.6).ToColor();
            canvas.DrawCircle(at.X - (float)unit, at.Y - (float)unit, (float)(1.2 * unit), paint);
        }
    }

    private void DrawTotal(SKCanvas canvas, int total, SKFont font, float baseline, Tone frame, double age)
    {
        var share = Ease.Out(age / 0.3);
        var shown = share >= 1 ? total : (int)Math.Round(total * share);
        var jump = 1 + (0.22 * Ease.Bump(age, 0.26, 0.24));
        using var paint = new SKPaint { IsAntialias = true };
        canvas.Save();
        canvas.Scale((float)jump, (float)jump, 0, baseline - (font.Size * 0.33f));
        using (var blur = Blur.Of(font.Size * 0.16))
        {
            paint.ImageFilter = blur;
            paint.Color = frame.ToColor(0.55);
            canvas.DrawText(RollText.Text(shown), 0, baseline, SKTextAlign.Center, font, paint);
        }

        paint.ImageFilter = null;
        using var shader = SKShader.CreateLinearGradient(new SKPoint(0, baseline - (font.Size * 0.7f)), new SKPoint(0, baseline), [Tone.Mix(this.text, Tone.White, 0.5).ToColor(), Tone.Mix(this.text, frame, 0.6).ToColor()], SKShaderTileMode.Clamp);
        paint.Color = SKColors.White;
        paint.Shader = shader;
        canvas.DrawText(RollText.Text(shown), 0, baseline, SKTextAlign.Center, font, paint);
        canvas.Restore();
    }

    private void DrawOutcome(SKCanvas canvas, SKRect box, double unit, DiceThrow thrown, int natural, double age)
    {
        var words = natural > 0 ? Tr($"NATURAL {RollText.Text(natural)}") : string.Empty;
        if (thrown.Outcome is { Length: > 0 } outcome)
        {
            words = words.Length > 0 ? $"{words} · {Read(outcome)}" : Read(outcome);
        }

        if (thrown.IsSecret)
        {
            words = words.Length > 0 ? $"{words} · {Tr("secret")}" : Tr("secret");
        }

        var shown = Ease.Overshoot((age - 0.32) / 0.22);
        if (words.Length == 0 || age < 0.32)
        {
            return;
        }

        using var font = Fonts.For(words, NumberFont(palette), 18 * unit, true);
        var width = font.MeasureText(words) + (float)(40 * unit);
        var height = (float)(34 * unit);
        var tone = this.OutcomeTone(thrown, natural);
        using var paint = new SKPaint { IsAntialias = true };
        canvas.Save();
        canvas.Translate(0, box.Bottom);
        canvas.Scale((float)shown);
        paint.Color = tone.ToColor();
        var pill = SKRect.Create(-width / 2, -height / 2, width, height);
        canvas.DrawRoundRect(pill, height / 2, height / 2, paint);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = (float)(1.4 * unit);
        paint.Color = Tone.Mix(tone, Tone.White, 0.5).ToColor(0.8);
        canvas.DrawRoundRect(SKRect.Inflate(pill, -2, -2), height / 2, height / 2, paint);
        paint.Style = SKPaintStyle.Fill;
        paint.Color = (tone.Brightness > 0.45 ? this.deep : Tone.White).ToColor();
        canvas.DrawText(words, 0, (float)Fonts.Baseline(font), SKTextAlign.Center, font, paint);
        canvas.Restore();
    }

    private Tone OutcomeTone(DiceThrow thrown, int natural)
    {
        if (natural > 0)
        {
            return this.Frame(natural);
        }

        if (thrown.Outcome is not { Length: > 0 } outcome)
        {
            return this.soft;
        }

        return RollText.IsBad(outcome) ? this.danger : this.success;
    }
}
