using System.Globalization;
using SkiaSharp;

namespace Waygate.App.Controls.Painting;

internal readonly record struct Tone(double R, double G, double B)
{
    public static Tone White => new(1, 1, 1);

    public static Tone Black => default;

    public double Brightness => (this.R * 0.3) + (this.G * 0.59) + (this.B * 0.11);

    public static Tone operator +(Tone a, Tone b) => new(a.R + b.R, a.G + b.G, a.B + b.B);

    public static Tone operator *(Tone a, Tone b) => new(a.R * b.R, a.G * b.G, a.B * b.B);

    public static Tone operator *(Tone a, double factor) => new(a.R * factor, a.G * factor, a.B * factor);

    public static Tone Add(Tone a, Tone b) => a + b;

    public static Tone Multiply(Tone a, Tone b) => a * b;

    public static Tone Multiply(Tone a, double factor) => a * factor;

    public static Tone Of(string hex)
    {
        var value = uint.TryParse(hex.AsSpan().TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0x808080;
        return new Tone(((value >> 16) & 255) / 255.0, ((value >> 8) & 255) / 255.0, (value & 255) / 255.0);
    }

    public static Tone Mix(Tone a, Tone b, double share) => (a * (1 - share)) + (b * share);

    public Tone Grey(double share) => Mix(this, White * this.Brightness, share);

    public SKColor ToColor(double alpha = 1) => new(Channel(this.R), Channel(this.G), Channel(this.B), Channel(alpha));

    private static byte Channel(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
}
