using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Theming;
using Waygate.Core.Catalog;

namespace Waygate.App.Controls.Graphs;

internal sealed class GraphPainter(SKCanvas canvas, SKSize size, GraphScene scene, ThemePalette palette)
{
    private const double EdgeLabelScale = 1.35;

    private readonly Tone deep = Tone.Of(palette.StageDeep);
    private readonly Tone text = Tone.Of(palette.Text);
    private readonly Tone soft = Tone.Of(palette.TextSoft);
    private readonly Tone accent = Tone.Of(palette.Accent);
    private readonly List<SKRect> taken = [];

    public void Draw()
    {
        foreach (var (from, to, edge) in scene.Layout.Links)
        {
            this.DrawLink(from, to, edge);
        }

        foreach (var body in scene.Layout.Bodies.Where(this.IsInView))
        {
            this.DrawBody(body);
        }

        this.DrawLabels();
        this.DrawEdgeLabels();
    }

    private static SKPoint Middle(SKPoint from, SKPoint bend, SKPoint to) => new((from.X + (2 * bend.X) + to.X) / 4, (from.Y + (2 * bend.Y) + to.Y) / 4);

    // Links bow to their right, so two links between the same nodes stay apart.
    private static SKPoint Bend(SKPoint from, SKPoint to) => new(((from.X + to.X) / 2) - ((to.Y - from.Y) * 0.09f), ((from.Y + to.Y) / 2) + ((to.X - from.X) * 0.09f));

    private bool IsInView(GraphBody body)
    {
        var at = scene.View.ToScreen(body.X, body.Y);
        var reach = scene.RadiusOf(body) + 60;
        return at.X > -reach && at.Y > -reach && at.X < size.Width + reach && at.Y < size.Height + reach;
    }

    private bool IsTouched(GraphEdge edge) => scene.HoveredId is { } id && (edge.FromId == id || edge.ToId == id);

    private void DrawLink(GraphBody a, GraphBody b, GraphEdge edge)
    {
        var from = scene.View.ToScreen(a.X, a.Y);
        var to = scene.View.ToScreen(b.X, b.Y);
        if (Math.Max(from.X, to.X) < 0 || Math.Max(from.Y, to.Y) < 0 || Math.Min(from.X, to.X) > size.Width || Math.Min(from.Y, to.Y) > size.Height)
        {
            return;
        }

        var isTouched = this.IsTouched(edge);
        var isSelected = scene.SelectedId is { } id && (edge.FromId == id || edge.ToId == id);
        var calm = scene.HoveredId is null ? 1 : 0.6;
        var visible = isTouched ? 1 : calm * Math.Min(scene.VisibilityOf(edge.FromId), scene.VisibilityOf(edge.ToId));
        var strength = edge.IsMention ? 0.38 : 0.62;
        var tone = isTouched || isSelected ? Tone.Mix(this.accent, this.text, 0.2) : this.soft;
        var scale = Math.Clamp(scene.View.Scale, 0.45, 1.5);
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeCap = SKStrokeCap.Round,
            StrokeWidth = (float)((edge.IsMention ? 1.3 : 1.7) * scale * (isTouched ? 1.5 : 1)),
            Color = tone.ToColor(visible * (isTouched || isSelected ? 0.95 : strength)),
        };
        using var dash = edge.IsMention ? SKPathEffect.CreateDash([(float)(5 * scale), (float)(6 * scale)], 0) : null;
        paint.PathEffect = dash;
        var bend = Bend(from, to);
        using var builder = new SKPathBuilder();
        builder.MoveTo(from);
        builder.QuadTo(bend, to);
        using var path = builder.Detach();
        canvas.DrawPath(path, paint);
        if (!edge.IsMention && scene.View.Scale > 0.3)
        {
            paint.PathEffect = null;
            this.DrawArrow(bend, to, scene.RadiusOf(b) + 3, 9 * scale, paint);
        }
    }

    private void DrawArrow(SKPoint bend, SKPoint to, double gap, double length, SKPaint paint)
    {
        var x = to.X - bend.X;
        var y = to.Y - bend.Y;
        var distance = Math.Max(1, Math.Sqrt((x * x) + (y * y)));
        var tip = new SKPoint((float)(to.X - (x / distance * gap)), (float)(to.Y - (y / distance * gap)));
        using var builder = new SKPathBuilder();
        builder.AddPoly(
        [
            tip,
            new SKPoint((float)(tip.X - (((x * 0.94) - (y * 0.42)) / distance * length)), (float)(tip.Y - (((y * 0.94) + (x * 0.42)) / distance * length))),
            new SKPoint((float)(tip.X - (((x * 0.94) + (y * 0.42)) / distance * length)), (float)(tip.Y - (((y * 0.94) - (x * 0.42)) / distance * length))),
        ]);
        using var arrow = builder.Detach();
        paint.Style = SKPaintStyle.Fill;
        canvas.DrawPath(arrow, paint);
    }

    private void DrawBody(GraphBody body)
    {
        var mark = KindMark.Of(body.Node.Kind);
        var at = scene.View.ToScreen(body.X, body.Y);
        var isHovered = body.Node.Id == scene.HoveredId;
        var isSelected = body.Node.Id == scene.SelectedId;
        var radius = (float)(scene.RadiusOf(body) * (isHovered ? 1 + (0.12 * scene.Focus) : 1));
        var visible = scene.VisibilityOf(body.Node.Id);
        using var paint = new SKPaint { IsAntialias = true };
        if (visible > 0.5)
        {
            var reach = radius * (isHovered || isSelected ? 2.3f : 1.7f);
            using var glow = SKShader.CreateRadialGradient(at, reach, [mark.Tone.ToColor(visible * (isHovered || isSelected ? 0.5 : 0.24)), mark.Tone.ToColor(0)], [0.45f, 1], SKShaderTileMode.Clamp);
            paint.Shader = glow;
            canvas.DrawCircle(at, reach, paint);
        }

        using (var fill = SKShader.CreateRadialGradient(new SKPoint(at.X - (radius * 0.35f), at.Y - (radius * 0.45f)), radius * 1.6f, [Tone.Mix(mark.Tone, Tone.White, 0.25).ToColor(), mark.Tone.ToColor(), (mark.Tone * 0.62).ToColor()], [0, 0.4f, 1], SKShaderTileMode.Clamp))
        {
            // The dark disc keeps links from shining through a faded node.
            paint.Shader = null;
            paint.Color = this.deep.ToColor();
            canvas.DrawCircle(at, radius, paint);
            paint.Color = SKColors.White.WithAlpha((byte)(255 * visible));
            paint.Shader = fill;
            canvas.DrawCircle(at, radius, paint);
        }

        paint.Shader = null;
        paint.Style = SKPaintStyle.Stroke;
        this.DrawRims(body, at, radius, visible, paint);
        if (radius > 7)
        {
            paint.Style = SKPaintStyle.Fill;
            paint.Color = (this.deep * 0.9).ToColor(visible * 0.9);
            var scale = radius * 1.12f / 24;
            canvas.Save();
            canvas.Translate(at.X - (12 * scale), at.Y - (12 * scale));
            canvas.Scale(scale);
            canvas.DrawPath(mark.Drawing, paint);
            canvas.Restore();
        }
    }

    private void DrawRims(GraphBody body, SKPoint at, float radius, double visible, SKPaint paint)
    {
        var isHero = body.Node.Kind == EntryKind.Hero;
        paint.StrokeWidth = Math.Max(1, radius * 0.07f);
        paint.Color = Tone.White.ToColor(visible * (isHero ? 0.85 : 0.35));
        canvas.DrawCircle(at, radius, paint);
        if (isHero)
        {
            paint.Color = KindMark.Of(EntryKind.Hero).Tone.ToColor(visible * 0.7);
            canvas.DrawCircle(at, radius * 1.17f, paint);
        }

        if (scene.Fresh.Contains(body.Node.Id))
        {
            var spot = new SKPoint(at.X + (radius * 0.8f), at.Y - (radius * 0.8f));
            var dot = Math.Max(4, radius * 0.34f);
            paint.Style = SKPaintStyle.Fill;
            paint.Color = this.deep.ToColor(visible);
            canvas.DrawCircle(spot, dot + 2, paint);
            paint.Color = this.accent.ToColor(visible);
            canvas.DrawCircle(spot, dot, paint);
            paint.Style = SKPaintStyle.Stroke;
        }

        if (body.Node.Id == scene.SelectedId)
        {
            paint.StrokeWidth = Math.Max(2, radius * 0.11f);
            paint.Color = this.accent.ToColor();
            canvas.DrawCircle(at, radius * 1.32f, paint);
        }
    }

    // The most important names are placed first; a name without a free spot is left out.
    private void DrawLabels()
    {
        var scale = scene.View.Scale;
        this.taken.AddRange(scene.Layout.Bodies.Where(this.IsInView).Select(b =>
        {
            var at = scene.View.ToScreen(b.X, b.Y);
            var reach = (float)(scene.RadiusOf(b) * 0.9);
            return new SKRect(at.X - reach, at.Y - reach, at.X + reach, at.Y + reach);
        }));
        var ordered = scene.Layout.Bodies.Where(this.IsInView)
            .OrderByDescending(b => b.Node.Id == scene.HoveredId)
            .ThenByDescending(b => b.Node.Id == scene.SelectedId)
            .ThenByDescending(b => scene.VisibilityOf(b.Node.Id))
            .ThenByDescending(b => scene.IsNextToSelection(b.Node.Id))
            .ThenByDescending(b => b.Radius)
            .ThenBy(b => b.Node.Id, StringComparer.Ordinal);
        foreach (var body in ordered)
        {
            this.DrawLabel(body, scale);
        }
    }

    private void DrawLabel(GraphBody body, double scale)
    {
        var visible = scene.VisibilityOf(body.Node.Id);
        var isMain = body.Node.Id == scene.HoveredId || body.Node.Id == scene.SelectedId;
        if (visible < 0.3)
        {
            return;
        }

        var height = Math.Clamp(12.5 * Math.Sqrt(scale), 10.5, 17) * (isMain ? 1.15 : 1);
        using var font = Fonts.For(body.Node.Name, Fonts.Reading, height, isMain || body.Node.Kind == EntryKind.Hero);
        var name = Fonts.Shorten(body.Node.Name, font, 190);
        var width = font.MeasureText(name);
        if (this.FreeSpot(body, width, (float)(height * 1.3), isMain) is not { } box)
        {
            return;
        }

        this.taken.Add(box);
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeJoin = SKStrokeJoin.Round, StrokeWidth = 3.4f, Color = this.deep.ToColor(0.85 * visible) };
        var baseline = box.MidY + (float)Fonts.Baseline(font);
        canvas.DrawText(name, box.MidX, baseline, SKTextAlign.Center, font, paint);
        paint.Style = SKPaintStyle.Fill;
        paint.Color = (isMain ? Tone.Mix(this.accent, Tone.White, 0.35) : this.text).ToColor(visible);
        canvas.DrawText(name, box.MidX, baseline, SKTextAlign.Center, font, paint);
    }

    private SKRect? FreeSpot(GraphBody body, float width, float height, bool isForced)
    {
        var at = scene.View.ToScreen(body.X, body.Y);
        var reach = (float)(scene.RadiusOf(body) + 4);
        SKRect[] spots =
        [
            SKRect.Create(at.X - (width / 2), at.Y + reach, width, height),
            SKRect.Create(at.X - (width / 2), at.Y - reach - height, width, height),
            SKRect.Create(at.X + reach + 2, at.Y - (height / 2), width, height),
            SKRect.Create(at.X - reach - 2 - width, at.Y - (height / 2), width, height),
        ];
        var free = Array.FindIndex(spots, s => !this.taken.Exists(t => t.IntersectsWith(s)));
        if (free >= 0)
        {
            return spots[free];
        }

        return isForced ? spots[0] : null;
    }

    private void DrawEdgeLabels()
    {
        var isClose = scene.View.Scale >= EdgeLabelScale;
        using var font = Fonts.Of(Fonts.Reading, 11.5);
        using var paint = new SKPaint { IsAntialias = true };
        foreach (var (from, to, edge) in scene.Layout.Links.Where(l => l.Edge.Label.Length > 0 && (isClose || this.IsTouched(l.Edge))))
        {
            var isTouched = this.IsTouched(edge);
            var visible = isTouched ? scene.Focus : Math.Min(scene.VisibilityOf(edge.FromId), scene.VisibilityOf(edge.ToId));
            var start = scene.View.ToScreen(from.X, from.Y);
            var end = scene.View.ToScreen(to.X, to.Y);
            var at = Middle(start, Bend(start, end), end);
            var words = Fonts.Shorten(edge.Label, font, 150);
            var width = font.MeasureText(words) + 12;
            var box = SKRect.Create(at.X - (width / 2), at.Y - 9, width, 18);
            if (visible < 0.3 || this.taken.Exists(t => t.IntersectsWith(box)))
            {
                continue;
            }

            this.taken.Add(box);
            paint.Color = this.deep.ToColor(0.8 * visible);
            canvas.DrawRoundRect(box, 9, 9, paint);
            paint.Color = (isTouched ? this.accent : this.soft).ToColor(visible);
            canvas.DrawText(words, at.X, at.Y + (float)Fonts.Baseline(font), SKTextAlign.Center, font, paint);
        }
    }
}
