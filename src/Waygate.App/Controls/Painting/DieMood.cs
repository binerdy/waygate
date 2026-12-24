namespace Waygate.App.Controls.Painting;

internal readonly record struct DieMood(double Dim, double Glow, double Opacity)
{
    public static DieMood Plain => new(0, 0, 1);
}
