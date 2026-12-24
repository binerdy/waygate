namespace Waygate.App.Controls.Shaping;

internal static class Ease
{
    public static double Clamp(double value) => Math.Clamp(value, 0, 1);

    public static double Share(double time, double start, double length) => length <= 0 ? Step(time, start) : Clamp((time - start) / length);

    public static double Step(double time, double start) => time >= start ? 1 : 0;

    public static double Lerp(double from, double to, double share) => from + ((to - from) * share);

    public static double Fraction(double value) => value - Math.Floor(value);

    public static double Smooth(double share)
    {
        var t = Clamp(share);
        return t * t * (3 - (2 * t));
    }

    public static double Out(double share)
    {
        var rest = 1 - Clamp(share);
        return 1 - (rest * rest * rest);
    }

    public static double In(double share)
    {
        var t = Clamp(share);
        return t * t * t;
    }

    public static double Overshoot(double share)
    {
        var t = Clamp(share) - 1;
        return 1 + (2.70158 * t * t * t) + (1.70158 * t * t);
    }

    public static double Bump(double time, double start, double length) => Math.Sin(Math.PI * Share(time, start, length));
}
