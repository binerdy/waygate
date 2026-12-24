using SkiaSharp;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Painting;

internal sealed class DiePainter(SKCanvas canvas, Lens lens, StageLight light)
{
    private const float TextureScale = 1 / 120f;

    public void Draw(DieLook look, Pose pose, DieMood mood)
    {
        var eye = (lens.Eye - pose.Position).Unit;
        var visible = look.Solid.Patches.Where(p => pose.Turn.Apply(p.Normal).Dot(lens.Eye - pose.Apply(p.Center)) > 0).ToList();
        if (visible.Count == 0 || mood.Opacity <= 0.01)
        {
            return;
        }

        var bounds = this.Bounds(look, pose);
        using var layer = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * Math.Min(1, mood.Opacity))) };
        if (mood.Opacity < 1)
        {
            canvas.SaveLayer(bounds, layer);
        }

        this.DrawBase(look, pose, visible, mood);
        foreach (var patch in visible)
        {
            if (patch.Kind == SolidPatchKind.Face)
            {
                this.DrawFace(look, pose, patch, eye, mood);
            }
            else
            {
                this.DrawBevel(look, pose, patch, eye, mood);
            }
        }

        if (mood.Opacity < 1)
        {
            canvas.Restore();
        }
    }

    public void DrawShadow(DieLook look, Pose pose, double strength)
    {
        var height = Math.Max(0, pose.Position.Z - look.Solid.Height(pose.Turn));
        var points = look.Solid.Vertices.Select(pose.Apply).ToList();
        var pixels = lens.PixelsPerUnit(pose.Position);
        var slide = light.Key * (1 / light.Key.Z);
        using var cast = Outline([.. points.Select(p => lens.Project((p - (slide * (p.Z * 0.75))) with { Z = 0 }))]);
        using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, (float)(pixels * (0.1 + (height * 0.12))));
        using var paint = new SKPaint { IsAntialias = true, MaskFilter = blur, Color = SKColors.Black.WithAlpha((byte)(150 * strength / (1 + (height * 0.45)))) };
        canvas.DrawPath(cast, paint);
        if (height < 1.4)
        {
            using var contact = Outline([.. points.Select(p => lens.Project(Vec.Lerp(pose.Position, p, 0.86) with { Z = 0 }))]);
            using var tight = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, (float)(pixels * 0.07));
            paint.MaskFilter = tight;
            paint.Color = SKColors.Black.WithAlpha((byte)(170 * strength * (1 - (height / 1.4))));
            canvas.DrawPath(contact, paint);
        }

        if (look.Material.IsClear && height < 3)
        {
            this.DrawCaustic(look, pose, slide, strength * (1 - (height / 3)));
        }
    }

    public SKPath Silhouette(DieLook look, Pose pose) => Outline([.. look.Solid.Vertices.Select(v => lens.Project(pose.Apply(v)))]);

    private static SKPath Outline(IReadOnlyList<SKPoint> points)
    {
        using var builder = new SKPathBuilder();
        builder.AddPoly([.. Hull.Around(points)]);
        return builder.Detach();
    }

    private static Tone Dimmed(Tone tone, DieMood mood) => mood.Dim <= 0 ? tone : Tone.Mix(tone, tone.Grey(0.75) * 0.42, mood.Dim);

    private void DrawCaustic(DieLook look, Pose pose, Vec slide, double strength)
    {
        var middle = (pose.Position - (slide * (pose.Position.Z * 0.95))) with { Z = 0 };
        var plane = lens.Plane(middle, Vec.AxisX, Vec.AxisY);
        using var shader = SKShader.CreateRadialGradient(default, 1.25f, [look.Material.Body.ToColor(0.26 * strength), look.Material.Body.ToColor(0.13 * strength), look.Material.Body.ToColor(0.03 * strength), look.Material.Body.ToColor(0)], [0, 0.4f, 0.75f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { IsAntialias = true, Shader = shader, BlendMode = SKBlendMode.Plus };
        canvas.Save();
        canvas.Concat(plane);
        canvas.DrawCircle(0, 0, 1.25f, paint);
        canvas.Restore();
    }

    private SKRect Bounds(DieLook look, Pose pose)
    {
        var middle = lens.Project(pose.Position);
        var reach = (float)(lens.PixelsPerUnit(pose.Position) * look.Solid.Radius * 1.6);
        return new SKRect(middle.X - reach, middle.Y - reach, middle.X + reach, middle.Y + reach);
    }

    // Lies below all sides and hides the hairline gaps that antialiasing leaves between them.
    private void DrawBase(DieLook look, Pose pose, List<SolidPatch> visible, DieMood mood)
    {
        using var hull = Outline([.. visible.SelectMany(p => p.Points).Select(p => lens.Project(pose.Apply(p)))]);
        using var paint = new SKPaint { IsAntialias = true, Color = Dimmed(Tone.Mix(look.Material.Dark, look.Material.Edge, 0.3), mood).ToColor() };
        canvas.DrawPath(hull, paint);
    }

    private Tone Lit(Tone surface, Vec normal, Vec eye, double gloss)
    {
        var diffuse = Math.Max(0, (normal.Dot(light.Key) * 0.8) + 0.2);
        var shine = Math.Pow(Math.Max(0, normal.Dot((light.Key + eye).Unit)), 26) * gloss;
        var rim = Math.Pow(1 - Math.Max(0, normal.Dot(eye)), 3) * 0.55;
        var below = Math.Max(0, -normal.Z) + (Math.Max(0, 1 - Math.Abs(normal.Z)) * 0.35);
        return (surface * (light.Ambient + (light.KeyTone * diffuse) + (light.Ground * below))) + (light.KeyTone * shine) + (light.Rim * (rim * (0.3 + (gloss * 0.4))));
    }

    private void DrawBevel(DieLook look, Pose pose, SolidPatch patch, Vec eye, DieMood mood)
    {
        var normal = pose.Turn.Apply(patch.Normal);
        var surface = Tone.Mix(look.Material.Body, look.Material.Edge, look.Material.IsMetal ? 0.55 : 0.62);
        var points = patch.Points.Select(p => lens.Project(pose.Apply(p))).ToArray();
        using var builder = new SKPathBuilder();
        builder.AddPoly(points);
        using var path = builder.Detach();
        using var paint = new SKPaint { IsAntialias = true };
        if (patch.Kind == SolidPatchKind.Edge)
        {
            // Along the edge the light changes, which makes it read as rounded.
            var along = pose.Turn.Apply(patch.Points[0] - patch.Points[1]).Unit;
            var from = Dimmed(this.Lit(surface, (normal + (along * 0.3)).Unit, eye, 1.1), mood).ToColor();
            var to = Dimmed(this.Lit(surface, (normal - (along * 0.3)).Unit, eye, 1.1), mood).ToColor();
            using var shader = SKShader.CreateLinearGradient(points[0], points[1], [from, to], SKShaderTileMode.Clamp);
            paint.Shader = shader;
            canvas.DrawPath(path, paint);
            return;
        }

        paint.Color = Dimmed(this.Lit(surface, normal, eye, 1.3), mood).ToColor();
        canvas.DrawPath(path, paint);
    }

    private void DrawFace(DieLook look, Pose pose, SolidPatch patch, Vec eye, DieMood mood)
    {
        var face = look.Solid.Faces[patch.FaceIndex];
        var normal = pose.Turn.Apply(patch.Normal);
        var world = patch.Points.Select(pose.Apply).ToArray();
        var points = world.Select(lens.Project).ToArray();
        using var builder = new SKPathBuilder();
        builder.AddPoly(points);
        using var path = builder.Detach();
        var center = pose.Apply(patch.Center);
        var tones = world.Select(p => this.Lit(Tone.White * 0.98, (normal + ((p - center) * 0.42)).Unit, eye, 0)).ToArray();
        var bright = Array.IndexOf(tones, tones.MaxBy(t => t.Brightness));
        var dark = Array.IndexOf(tones, tones.MinBy(t => t.Brightness));
        var plane = lens.Plane(pose.Apply(face.Center), pose.Turn.Apply(face.Right), pose.Turn.Apply(-face.Up));
        this.FillFace(look, path, plane, [Dimmed(tones[dark] * 0.88, mood).ToColor(), Dimmed(tones[bright], mood).ToColor()], [points[dark], points[bright]], patch.FaceIndex);
        this.DrawSheen(path, center, normal, eye, face, look.Material.Gloss * (1 - (mood.Dim * 0.8)));
        this.DrawLabels(look, pose, face, normal, mood);
    }

    private void FillFace(DieLook look, SKPath path, SKMatrix plane, SKColor[] colors, SKPoint[] ends, int offset)
    {
        var local = plane.PreConcat(SKMatrix.CreateScale(TextureScale, TextureScale)).PreConcat(SKMatrix.CreateTranslation(offset * 37, offset * 71));
        using var texture = SKShader.CreateImage(look.Material.Texture, SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None), local);
        using var shade = SKShader.CreateLinearGradient(ends[0], ends[1], colors, SKShaderTileMode.Clamp);
        using var shader = SKShader.CreateBlend(SKBlendMode.Modulate, texture, shade);
        using var paint = new SKPaint { IsAntialias = true, Shader = shader };
        canvas.DrawPath(path, paint);
    }

    private void DrawSheen(SKPath path, Vec center, Vec normal, Vec eye, SolidFace face, double gloss)
    {
        var half = (light.Key + eye).Unit;
        var alignment = normal.Dot(half);
        if (alignment < 0.62)
        {
            return;
        }

        var spot = center + (half.Without(normal) * (face.InnerRadius * 3.2));
        var strength = Math.Pow((alignment - 0.62) / 0.38, 1.6) * gloss;
        var radius = (float)(face.InnerRadius * 2.1 * lens.PixelsPerUnit(center));
        using var shader = SKShader.CreateRadialGradient(lens.Project(spot), radius, [light.KeyTone.ToColor(0.62 * strength), light.KeyTone.ToColor(0.2 * strength), light.KeyTone.ToColor(0)], [0, 0.45f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { IsAntialias = true, Shader = shader, BlendMode = SKBlendMode.Plus };
        canvas.DrawPath(path, paint);
    }

    private void DrawLabels(DieLook look, Pose pose, SolidFace face, Vec normal, DieMood mood)
    {
        if (!look.Solid.ReadsCorners)
        {
            if (face.Value > 0)
            {
                this.DrawLabel(look, pose, face, face.Center, face.Up, look.Labels[face.Value], face.InnerRadius, normal, face.Value == look.Result ? mood : mood with { Glow = 0 });
            }

            return;
        }

        foreach (var corner in face.Corners)
        {
            var toCorner = look.Solid.Vertices[corner] - face.Center;
            var isResult = corner + 1 == look.Result;
            this.DrawLabel(look, pose, face, face.Center + (toCorner * 0.44), toCorner.Unit, look.Labels[corner + 1], face.InnerRadius * 0.62, normal, isResult ? mood : mood with { Glow = 0 });
        }
    }

    private void DrawLabel(DieLook look, Pose pose, SolidFace face, Vec at, Vec up, string text, double room, Vec normal, DieMood mood)
    {
        var glyph = Fonts.Engraving(text, look.Font, look.Solid.Sides >= 10);
        var bounds = glyph.TightBounds;
        var size = Math.Min(room * (face.Corners.Count == 3 && !look.Solid.ReadsCorners ? 2.1 : 1.8) / Math.Sqrt((bounds.Width * bounds.Width) + (bounds.Height * bounds.Height)), room * 1.16);
        var right = pose.Turn.Apply(up.Cross(face.Normal));
        var down = pose.Turn.Apply(-up);
        var plane = lens.Plane(pose.Apply(at), right * size, down * size);
        var facing = Math.Max(0, normal.Dot(light.Key));
        using var paint = new SKPaint { IsAntialias = true };
        canvas.Save();
        canvas.Concat(plane);
        var slope = light.Key.Without(normal);
        var shift = new SKPoint((float)slope.Dot(right), (float)slope.Dot(down));
        var bodyLight = look.Material.Ink.Brightness > 0.5 ? 0.3 : 0.55;
        this.DrawGlyph(glyph, shift, 0.055f, paint, (look.Material.Dark * 0.35).ToColor(0.85));
        this.DrawGlyph(glyph, shift, -0.045f, paint, Tone.Mix(look.Material.Body, Tone.White, 0.55).ToColor(bodyLight * (1 - mood.Dim)));
        if (mood.Glow > 0.01)
        {
            using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 0.16f);
            paint.MaskFilter = blur;
            paint.BlendMode = SKBlendMode.Plus;
            this.DrawGlyph(glyph, default, 0, paint, look.Material.Edge.ToColor(mood.Glow));
            paint.MaskFilter = null;
            paint.BlendMode = SKBlendMode.SrcOver;
        }

        var ink = Tone.Mix(look.Material.Ink * (0.62 + (0.38 * facing)), look.Material.Ink.Brightness > 0.5 ? Tone.White : look.Material.Ink, mood.Glow * 0.8);
        this.DrawGlyph(glyph, default, 0, paint, Dimmed(ink, mood).ToColor());
        canvas.Restore();
    }

    private void DrawGlyph(SKPath glyph, SKPoint shift, float distance, SKPaint paint, SKColor color)
    {
        paint.Color = color;
        canvas.Save();
        canvas.Translate(shift.X * distance, shift.Y * distance);
        canvas.DrawPath(glyph, paint);
        canvas.Restore();
    }
}
