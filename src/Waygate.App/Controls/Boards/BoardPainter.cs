using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Controls.Shaping;
using Waygate.App.Theming;
using Waygate.Core.Table;

namespace Waygate.App.Controls.Boards;

internal sealed class BoardPainter(SKCanvas canvas, SKSize size, BoardScene scene, PictureShelf shelf, ThemePalette palette)
{
    private const string Clouds = """
        half4 main(float2 at) {
            float2 p = at / size;
            float2 drift = float2(fbm(p * 3.0, float2(3.0)), fbm(p * 3.0 + 5.0, float2(3.0)));
            float cloud = fbm(p * 4.0 + drift * 1.4, float2(4.0));
            return half4(mix(a.rgb, b.rgb, half(smoothstep(0.3, 0.8, cloud))), 1);
        }
        """;

    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    private readonly BoardGround ground = BoardGround.Of(palette);
    private readonly Tone accent = Tone.Of(palette.Accent);
    private readonly Tone danger = Tone.Of(palette.Danger);
    private readonly float unit = (float)(scene.Grid.CellSize * scene.View.Scale);

    private SKMatrix CellMatrix
    {
        get
        {
            var origin = scene.CellToScreen(0, 0);
            return SKMatrix.CreateScaleTranslation(this.unit, this.unit, origin.X, origin.Y);
        }
    }

    public void Draw()
    {
        if (scene.Map is not { } map)
        {
            return;
        }

        canvas.Save();
        var (joltX, joltY) = this.JoltOf();
        canvas.Translate((float)joltX, (float)joltY);
        var picture = shelf.Full(scene.PictureId);
        if (picture is null)
        {
            this.DrawGround();
        }
        else
        {
            var from = scene.View.ToScreen(0, 0);
            canvas.DrawImage(picture, SKRect.Create(from.X, from.Y, (float)(scene.PictureSize.Width * scene.View.Scale), (float)(scene.PictureSize.Height * scene.View.Scale)), Sampling);
        }

        canvas.Save();
        canvas.Concat(this.CellMatrix);
        this.DrawTerrain(picture is not null);
        this.DrawWalls(picture is not null);
        this.DrawGrid(picture is not null);
        if (map.HasFog)
        {
            this.DrawFog();
        }

        this.DrawPatch(scene.Reachable, this.accent, 0.26, 0.9);
        this.DrawPatch(scene.Area, this.danger, 0.38, 1);
        this.DrawPatch(scene.Painted, this.accent, 0.4, 0.9);
        this.DrawPointedCells();
        canvas.Restore();

        var tokens = new TokenPainter(canvas, size, scene, shelf, palette);
        var effects = new EffectPainter(canvas, scene, palette);
        effects.DrawBelow();
        tokens.Draw();
        effects.DrawAbove();
        canvas.Restore();
    }

    private (double X, double Y) JoltOf()
    {
        var reach = scene.Timeline.Effects
            .Where(e => (e.Kind == SignalKind.Strike && e.IsCritical) || e.Kind == SignalKind.Area)
            .Select(e => scene.Now - e.Start - BoardTimeline.Contact)
            .Where(t => t is > 0 and < 0.35)
            .Select(t => 0.09 * this.unit * (1 - (t / 0.35)))
            .DefaultIfEmpty(0)
            .Max();
        return (reach * Math.Sin(scene.Now * 71), reach * Math.Cos(scene.Now * 57));
    }

    private void DrawGround()
    {
        var bounds = scene.Bounds();
        var from = scene.View.ToScreen(bounds.Left, bounds.Top);
        var to = scene.View.ToScreen(bounds.Right, bounds.Bottom);
        var rect = new SKRect(from.X, from.Y, to.X, to.Y);
        var tile = this.unit * BoardGround.CellsPerTile / this.ground.Picture.Width;
        using var texture = this.ground.Picture.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, Sampling, SKMatrix.CreateScaleTranslation(tile, tile, from.X, from.Y));
        using var paint = new SKPaint { IsAntialias = true };
        using (var shadow = SKImageFilter.CreateDropShadow(0, 6, 18, 18, SKColors.Black.WithAlpha(150)))
        {
            paint.ImageFilter = shadow;
            canvas.DrawRect(rect, paint);
            paint.ImageFilter = null;
        }

        paint.Shader = texture;
        canvas.DrawRect(rect, paint);
        using var shade = SKShader.CreateRadialGradient(new SKPoint(rect.MidX, rect.MidY), SKPoint.Distance(from, to) / 2, [SKColors.Transparent, SKColors.Black.WithAlpha(120)], [0.55f, 1], SKShaderTileMode.Clamp);
        paint.Shader = shade;
        canvas.DrawRect(rect, paint);
        paint.Shader = null;
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = Math.Max(1.5f, this.unit * 0.05f);
        paint.Color = (this.ground.Ink * 0.7).ToColor(0.8);
        canvas.DrawRect(rect, paint);
    }

    private void DrawGrid(bool isOnPicture)
    {
        var grid = scene.Grid;
        if ((!grid.IsVisible && !scene.IsEditing) || this.unit < 5)
        {
            return;
        }

        using var builder = new SKPathBuilder();
        for (var x = 0; x <= grid.Columns; x++)
        {
            builder.MoveTo(x, 0);
            builder.LineTo(x, grid.Rows);
        }

        for (var y = 0; y <= grid.Rows; y++)
        {
            builder.MoveTo(0, y);
            builder.LineTo(grid.Columns, y);
        }

        using var lines = builder.Detach();
        var fade = Ease.Clamp((this.unit - 5) / 12) * (scene.IsEditing ? 1.5 : 1);
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke };
        if (isOnPicture)
        {
            // Dark and light together stay readable on any picture.
            paint.StrokeWidth = 2.4f / this.unit;
            paint.Color = SKColors.Black.WithAlpha((byte)Math.Min(255, 70 * fade));
            canvas.DrawPath(lines, paint);
        }

        paint.StrokeWidth = 1f / this.unit;
        paint.Color = (isOnPicture ? Tone.White : this.ground.Ink).ToColor((isOnPicture ? 0.3 : 0.34) * fade);
        canvas.DrawPath(lines, paint);
    }

    private void DrawWalls(bool isOnPicture)
    {
        if (scene.Walls.IsEmpty)
        {
            return;
        }

        var outline = scene.Walls.Outline;
        var strength = (isOnPicture, scene.IsEditing) switch
        {
            (true, true) => 0.62,
            (true, false) => 0.3,
            _ => 1.0,
        };
        var (fill, edge) = this.WallTones();
        using var corners = SKPathEffect.CreateCorner(palette.Id == "pirate" ? 0.45f : 0.12f);
        using var paint = new SKPaint { IsAntialias = true, PathEffect = corners };
        if (!isOnPicture)
        {
            canvas.Save();
            canvas.Translate(0.07f, 0.12f);
            paint.Color = SKColors.Black.WithAlpha(90);
            canvas.DrawPath(outline, paint);
            canvas.Restore();
        }

        paint.Color = fill.ToColor(strength);
        canvas.DrawPath(outline, paint);
        canvas.Save();
        canvas.ClipPath(outline, SKClipOperation.Intersect, true);
        paint.PathEffect = null;
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 0.035f;
        paint.Color = edge.ToColor(strength * 0.4);
        this.DrawHatch(outline.Bounds, 0.24f, paint);
        canvas.Restore();
        paint.PathEffect = corners;
        paint.StrokeWidth = 0.08f;
        paint.Color = edge.ToColor(Math.Min(1, strength * 1.2));
        canvas.DrawPath(outline, paint);
    }

    private (Tone Fill, Tone Edge) WallTones() => palette.Id switch
    {
        "pirate" => (new Tone(0.72, 0.6, 0.4), new Tone(0.96, 0.88, 0.68)),
        "wizard" => (new Tone(0.1, 0.085, 0.19), new Tone(0.52, 0.47, 0.78)),
        _ => (new Tone(0.32, 0.22, 0.14), new Tone(0.13, 0.08, 0.04)),
    };

    private void DrawHatch(SKRect bounds, float gap, SKPaint paint)
    {
        using var builder = new SKPathBuilder();
        for (var x = bounds.Left - bounds.Height; x < bounds.Right; x += gap)
        {
            builder.MoveTo(x, bounds.Bottom);
            builder.LineTo(x + bounds.Height, bounds.Top);
        }

        using var hatch = builder.Detach();
        canvas.DrawPath(hatch, paint);
    }

    // Only a stitched seam while nobody asks; the ground itself speaks up under the mouse.
    private void DrawTerrain(bool isOnPicture)
    {
        if (scene.Terrain.IsEmpty)
        {
            return;
        }

        var outline = scene.Terrain.Outline;
        var isAsked = scene.StressesTerrain || scene.Terrain.Has(scene.HoveredCell) || scene.Terrain.Has(scene.DropCell());
        var ink = isOnPicture ? new Tone(1, 0.93, 0.78) : this.ground.Ink;
        using var corners = SKPathEffect.CreateCorner(0.3f);
        using var paint = new SKPaint { IsAntialias = true, PathEffect = corners, Color = SKColors.Black.WithAlpha((byte)(isAsked ? 60 : 22)) };
        canvas.DrawPath(outline, paint);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeCap = SKStrokeCap.Round;
        if (isAsked)
        {
            canvas.Save();
            canvas.ClipPath(outline, SKClipOperation.Intersect, true);
            paint.PathEffect = null;
            paint.StrokeWidth = 0.035f;
            paint.Color = ink.ToColor(0.34);
            this.DrawHatch(outline.Bounds, 0.5f, paint);
            canvas.Restore();
        }

        using var stitches = SKPathEffect.CreateDash([0.001f, 0.2f], 0);
        using var seam = SKPathEffect.CreateCompose(stitches, corners);
        paint.PathEffect = seam;
        if (isOnPicture)
        {
            paint.StrokeWidth = 0.1f;
            paint.Color = SKColors.Black.WithAlpha((byte)(isAsked ? 130 : 60));
            canvas.DrawPath(outline, paint);
        }

        paint.StrokeWidth = 0.06f;
        paint.Color = ink.ToColor(isAsked ? 0.95 : 0.42);
        canvas.DrawPath(outline, paint);
    }

    private void DrawFog()
    {
        const int CellsPerCloud = 9;
        var world = scene.Bounds();
        var grid = scene.Grid;
        var all = SKRect.Create((float)((world.Left - grid.OffsetX) / grid.CellSize), (float)((world.Top - grid.OffsetY) / grid.CellSize), (float)(world.Width / grid.CellSize), (float)(world.Height / grid.CellSize));
        all.Inflate(0.05f, 0.05f);
        var deep = Tone.Of(palette.StageDeep);
        var clouds = Textures.Get("fog", Clouds, 512, 512, deep * 0.6, Tone.Mix(deep, Tone.Of(palette.TextSoft), 0.2), Tone.White);
        var tile = CellsPerCloud / (float)clouds.Width;
        using var texture = clouds.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, Sampling, SKMatrix.CreateScale(tile, tile));
        using var paint = new SKPaint { IsAntialias = true, Shader = texture };
        canvas.Save();
        if (!scene.Uncovered.IsEmpty)
        {
            canvas.ClipPath(scene.Uncovered.Outline, SKClipOperation.Difference, true);
        }

        paint.Color = SKColors.White.WithAlpha((byte)(scene.SeesThroughFog ? 150 : 255));
        canvas.DrawRect(all, paint);
        canvas.Restore();
        if (scene.Uncovered.IsEmpty)
        {
            return;
        }

        paint.Shader = null;
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeJoin = SKStrokeJoin.Round;
        paint.Color = deep.ToColor(scene.SeesThroughFog ? 0.14 : 0.26);
        foreach (var width in new[] { 0.9f, 0.6f, 0.34f, 0.14f })
        {
            paint.StrokeWidth = width;
            canvas.DrawPath(scene.Uncovered.Outline, paint);
        }
    }

    private void DrawPatch(CellPatch patch, Tone tone, double fill, double edge)
    {
        if (patch.IsEmpty)
        {
            return;
        }

        var pulse = 0.85 + (0.15 * Math.Sin(scene.Now * 2.6));
        using var corners = SKPathEffect.CreateCorner(0.18f);
        using var paint = new SKPaint { IsAntialias = true, PathEffect = corners, Color = tone.ToColor(fill * pulse) };
        canvas.DrawPath(patch.Outline, paint);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = Math.Max(0.14f, 5f / this.unit);
        paint.Color = (tone * 0.35).ToColor(edge * 0.5);
        canvas.DrawPath(patch.Outline, paint);
        paint.StrokeWidth = Math.Max(0.035f, 1.6f / this.unit);
        paint.Color = Tone.Mix(tone, Tone.White, 0.25).ToColor(edge);
        canvas.DrawPath(patch.Outline, paint);
    }

    private void DrawPointedCells()
    {
        using var paint = new SKPaint { IsAntialias = true };
        if (scene.DropCell() is { } drop && scene.Find(scene.DraggedId) is { } dragged)
        {
            paint.Color = this.accent.ToColor(0.32);
            canvas.DrawRoundRect(drop.X + 0.03f, drop.Y + 0.03f, dragged.Token.Size - 0.06f, dragged.Token.Size - 0.06f, 0.14f, 0.14f, paint);
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 0.06f;
            paint.Color = this.accent.ToColor();
            canvas.DrawRoundRect(drop.X + 0.03f, drop.Y + 0.03f, dragged.Token.Size - 0.06f, dragged.Token.Size - 0.06f, 0.14f, 0.14f, paint);
        }
        else if (scene.HoveredCell is { } cell && scene.HoveredId is null)
        {
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = Math.Max(0.04f, 1.6f / this.unit);
            paint.Color = SKColors.White.WithAlpha(scene.IsEditing ? (byte)230 : (byte)120);
            canvas.DrawRoundRect(cell.X + 0.04f, cell.Y + 0.04f, 0.92f, 0.92f, 0.12f, 0.12f, paint);
        }
    }
}
