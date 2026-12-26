using System.Collections.Concurrent;
using System.Text;
using SkiaSharp;
using Waygate.App.Controls.Painting;

namespace Waygate.App.Printing;

internal static class PrintText
{
    public static readonly SKColor Ink = new(0x1C, 0x1A, 0x18);
    public static readonly SKColor Soft = new(0x66, 0x60, 0x5A);
    public static readonly SKColor Line = new(0xB9, 0xB2, 0xA9);
    public static readonly SKColor Accent = new(0x8A, 0x4B, 0x12);

    private static readonly ConcurrentDictionary<bool, SKTypeface> Faces = new();
    private static readonly ConcurrentDictionary<int, SKTypeface?> Others = new();

    public static float Measure(string text, PrintStyle style) => Runs(text, style).Sum(r =>
    {
        using var font = new SKFont(r.Face, style.Size);
        return font.MeasureText(r.Text);
    });

    public static float Draw(SKCanvas canvas, string text, float x, float baseline, PrintStyle style, SKColor? color = null)
    {
        using var paint = new SKPaint { Color = color ?? (style.IsSoft ? Soft : Ink), IsAntialias = true };
        foreach (var (run, face) in Runs(text, style))
        {
            using var font = new SKFont(face, style.Size);
            canvas.DrawText(run, x, baseline, SKTextAlign.Left, font, paint);
            x += font.MeasureText(run);
        }

        return x;
    }

    public static string Shorten(string text, PrintStyle style, float width)
    {
        if (Measure(text, style) <= width)
        {
            return text;
        }

        var shorter = text;
        while (shorter.Length > 0 && Measure($"{shorter}…", style) > width)
        {
            shorter = shorter[..^1];
        }

        return $"{shorter.TrimEnd()}…";
    }

    public static List<List<PrintPart>> Wrap(IEnumerable<PrintPart> parts, float width)
    {
        var lines = new List<List<PrintPart>>();
        var line = new List<PrintPart>();
        var used = 0f;
        foreach (var word in parts.SelectMany(WordsOf))
        {
            var rest = word;
            while (rest is not null)
            {
                var size = Measure(rest.Text.TrimEnd(), rest.Style);
                if (used + size <= width)
                {
                    line.Add(rest);
                    used += Measure(rest.Text, rest.Style);
                    rest = null;
                }
                else if (line.Count > 0)
                {
                    lines.Add(line);
                    line = [];
                    used = 0;
                }
                else
                {
                    var length = Math.Max(1, FittingLength(rest, width));
                    lines.Add([rest with { Text = rest.Text[..length] }]);
                    rest = length < rest.Text.Length ? rest with { Text = rest.Text[length..] } : null;
                }
            }
        }

        if (line.Count > 0)
        {
            lines.Add(line);
        }

        return lines;
    }

    private static int FittingLength(PrintPart part, float width)
    {
        var length = part.Text.Length;
        while (length > 1 && Measure(part.Text[..length], part.Style) > width)
        {
            length--;
        }

        return char.IsHighSurrogate(part.Text[length - 1]) ? length - 1 : length;
    }

    private static IEnumerable<PrintPart> WordsOf(PrintPart part)
    {
        var start = 0;
        for (var i = 0; i < part.Text.Length; i++)
        {
            if (part.Text[i] == ' ' || i == part.Text.Length - 1)
            {
                yield return part with { Text = part.Text[start..(i + 1)] };
                start = i + 1;
            }
        }
    }

    // Names may contain letters the font does not have.
    private static List<(string Text, SKTypeface Face)> Runs(string text, PrintStyle style)
    {
        var face = Faces.GetOrAdd(style.IsBold, Load);
        using var font = new SKFont(face);
        if (font.ContainsGlyphs(text))
        {
            return [(text, face)];
        }

        var runs = new List<(string Text, SKTypeface Face)>();
        var run = new StringBuilder();
        var current = face;
        foreach (var letter in text.EnumerateRunes())
        {
            var next = font.ContainsGlyph(letter.Value) ? face : Others.GetOrAdd(letter.Value, l => SKFontManager.Default.MatchCharacter(l)) ?? face;
            if (!ReferenceEquals(next, current) && run.Length > 0)
            {
                runs.Add((run.ToString(), current));
                run.Clear();
            }

            current = next;
            run.Append(letter);
        }

        runs.Add((run.ToString(), current));
        return runs;
    }

    private static SKTypeface Load(bool isBold)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Uno.Fonts.Inter", "Fonts", isBold ? "Inter-Bold.ttf" : "Inter-Regular.ttf");
        return (File.Exists(path) ? SKTypeface.FromFile(path) : null) ?? Fonts.Face(Fonts.Reading, isBold);
    }
}
