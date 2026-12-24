using System.Collections.Concurrent;
using SkiaSharp;

namespace Waygate.App.Controls.Painting;

internal static class Fonts
{
    public const string Reading = "Segoe UI";

    private static readonly ConcurrentDictionary<(string Family, bool IsBold), SKTypeface> Faces = new();
    private static readonly ConcurrentDictionary<int, SKTypeface> Symbols = new();
    private static readonly ConcurrentDictionary<(string Text, string Family, bool IsMarked), SKPath> Engravings = new();

    public static SKTypeface Face(string family, bool isBold = false) =>
        Faces.GetOrAdd((family, isBold), k => SKTypeface.FromFamilyName(k.Family, k.IsBold ? SKFontStyle.Bold : SKFontStyle.Normal) ?? SKTypeface.Default);

    public static SKFont Of(string family, double size, bool isBold = false) =>
        new(Face(family, isBold), (float)size) { Subpixel = true, Edging = SKFontEdging.Antialias };

    // Names and arrows may be missing in a display font; then the whole text uses a font that has them.
    public static SKFont For(string text, string family, double size, bool isBold = false)
    {
        foreach (var candidate in new[] { family, Reading })
        {
            var font = Of(candidate, size, isBold);
            if (font.ContainsGlyphs(text))
            {
                return font;
            }

            font.Dispose();
        }

        using var plain = Of(Reading, size);
        var missing = text.EnumerateRunes().FirstOrDefault(r => !plain.ContainsGlyph(r.Value));
        return new SKFont(Symbols.GetOrAdd(missing.Value, l => SKFontManager.Default.MatchCharacter(l) ?? SKTypeface.Default), (float)size) { Subpixel = true };
    }

    public static SKFont ForSymbol(string text, double size)
    {
        var letter = char.ConvertToUtf32(text, 0);
        return new SKFont(Symbols.GetOrAdd(letter, l => SKFontManager.Default.MatchCharacter("Segoe UI Emoji", l) ?? SKTypeface.Default), (float)size);
    }

    // Outline of a number, centred on the origin, digits one unit tall. Marked: a line tells 6 from 9.
    public static SKPath Engraving(string text, string family, bool isMarked) =>
        Engravings.GetOrAdd((text, family, isMarked), k => Engrave(k.Text, k.Family, k.IsMarked && k.Text is "6" or "9"));

    public static string Shorten(string text, SKFont font, double width)
    {
        if (font.MeasureText(text) <= width)
        {
            return text;
        }

        var length = font.BreakText(text, (float)width - font.MeasureText("…"));
        return string.Concat(text.AsSpan(0, Math.Max(0, length)).TrimEnd(), "…");
    }

    public static double Baseline(SKFont font) => -(font.Metrics.Ascent + font.Metrics.Descent) / 2;

    private static SKPath Engrave(string text, string family, bool isMarked)
    {
        using var font = new SKFont(Face(family, true), 100);
        using var raw = font.GetTextPath(text);
        using var digit = font.GetTextPath("8");
        var height = digit.TightBounds.Height;
        using var builder = new SKPathBuilder(raw);
        var bounds = raw.TightBounds;
        if (isMarked)
        {
            builder.AddRect(new SKRect(bounds.Left, digit.TightBounds.Bottom + (height * 0.13f), bounds.Right, digit.TightBounds.Bottom + (height * 0.24f)));
        }

        var path = builder.Detach();
        path.Transform(SKMatrix.CreateScale(1 / height, 1 / height).PreConcat(SKMatrix.CreateTranslation(-bounds.MidX, -digit.TightBounds.MidY)));
        return path;
    }
}
