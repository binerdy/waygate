using System.Globalization;
using SkiaSharp;

namespace Waygate.App.Printing;

internal sealed class Paper : IDisposable
{
    public const float Margin = 34;
    private const float Foot = 20;

    private readonly MemoryStream stream = new();
    private readonly SKDocument document;
    private string title = string.Empty;
    private SKCanvas? current;
    private int page;

    public Paper(string name)
    {
        (this.Width, this.Height) = UsesLetter() ? (612f, 792f) : (595f, 842f);
        this.document = SKDocument.CreatePdf(this.stream, new SKDocumentPdfMetadata(300, 90) { Title = name, Creator = "Waygate" });
    }

    public float Width { get; }

    public float Height { get; }

    public float Right => this.Width - Margin;

    public float Bottom => this.Height - Margin - Foot;

    public SKCanvas Canvas => this.current ?? throw new InvalidOperationException("There is no page yet.");

    public void Start(string name)
    {
        this.title = name;
        this.page = 0;
        this.NextPage();
    }

    public void NextPage()
    {
        this.document.EndPage();
        this.current = this.document.BeginPage(this.Width, this.Height);
        this.page++;
        var baseline = this.Height - Margin + 4;
        this.Rule(Margin, this.Right, baseline - 14);
        PrintText.Draw(this.current, this.title, Margin, baseline, PrintStyle.Small);
        var number = this.page.ToString(CultureInfo.InvariantCulture);
        PrintText.Draw(this.current, number, this.Right - PrintText.Measure(number, PrintStyle.Small), baseline, PrintStyle.Small);
    }

    public byte[] Finish()
    {
        this.document.EndPage();
        this.document.Close();
        return this.stream.ToArray();
    }

    public void Rule(float left, float right, float y, float width = 0.6f, SKColor? color = null)
    {
        using var paint = new SKPaint { Color = color ?? PrintText.Line, StrokeWidth = width, IsStroke = true };
        this.Canvas.DrawLine(left, y, right, y, paint);
    }

    public void Box(SKRect area, float radius = 5)
    {
        using var paint = new SKPaint { Color = PrintText.Line, StrokeWidth = 0.8f, IsStroke = true, IsAntialias = true };
        this.Canvas.DrawRoundRect(area, radius, radius, paint);
    }

    public void Dot(float x, float y, float radius, bool isFilled)
    {
        using var paint = new SKPaint { Color = PrintText.Ink, StrokeWidth = 0.8f, Style = isFilled ? SKPaintStyle.StrokeAndFill : SKPaintStyle.Stroke, IsAntialias = true };
        this.Canvas.DrawCircle(x, y, radius, paint);
    }

    public void Centered(string text, float middle, float baseline, PrintStyle style, SKColor? color = null) =>
        PrintText.Draw(this.Canvas, text, middle - (PrintText.Measure(text, style) / 2), baseline, style, color);

    public void Dispose()
    {
        this.current?.Dispose();
        this.document.Dispose();
        this.stream.Dispose();
    }

    // Many computers outside of America are set to American English, so the clock has to agree.
    private static bool UsesLetter() => !RegionInfo.CurrentRegion.IsMetric && TimeZoneInfo.Local.BaseUtcOffset <= TimeSpan.FromHours(-4);
}
