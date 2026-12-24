namespace Waygate.App.Sounds;

// What a theme plays with: its scale, its voice, its drum and what follows every blow.
internal sealed record Instrument(double Root, IReadOnlyList<int> Scale, Func<double, double, double[]> Play, Func<double, double[]> Drum, Func<double, double[]> Trail)
{
    private static readonly Instrument Tavern = new(293.66, [0, 2, 3, 5, 7, 9, 10], Lute, s => Wave.Knock(3, 110, 0.12, s), s => Wave.Crackle(0.7, 5, 60, 0.5 * s));

    private static readonly Instrument Pirate = new(220, [0, 2, 3, 5, 7, 8, 10], Concertina, Cannon, Splash);

    private static readonly Instrument Wizard = new(329.63, [0, 2, 4, 6, 7, 9, 11], Glass, Gong, Shimmer);

    public static Instrument For(string themeId) => themeId switch
    {
        "pirate" => Pirate,
        "wizard" => Wizard,
        _ => Tavern,
    };

    public double Pitch(int degree)
    {
        var octave = (int)Math.Floor(degree / (double)this.Scale.Count);
        return this.Root * Math.Pow(2, octave + (this.Scale[degree - (octave * this.Scale.Count)] / 12.0));
    }

    public double[] Melody(double gap, double ring, params int[] degrees) => Wave.Mix([.. degrees.Select((d, i) => (i * gap, this.Play(this.Pitch(d), ring)))]);

    public double[] Chord(double ring, params int[] degrees) => Wave.Mix([.. degrees.Select((d, i) => (i * 0.012, Wave.Louder(this.Play(this.Pitch(d), ring), 0.6)))]);

    private static double[] Lute(double pitch, double ring) => Wave.Mix((0, Wave.Pluck(pitch, ring, 0.75)), (0, Wave.Pluck(pitch * 1.003, ring, 0.35, 0.7)));

    private static double[] Concertina(double pitch, double ring) => Wave.Render(ring, t =>
    {
        var breath = Math.Min(1, t * 25) * Math.Min(1, (ring - t) * 9) * (1 + (0.12 * Math.Sin(Math.Tau * 6 * t)));
        var reed = 0d;
        for (var n = 1; n <= 7; n++)
        {
            reed += (Math.Sin(Math.Tau * pitch * n * t) + (0.7 * Math.Sin(Math.Tau * pitch * 1.008 * n * t))) / (n * 1.3);
        }

        return 0.14 * breath * reed;
    });

    private static double[] Glass(double pitch, double ring) => Wave.Render(ring * 1.4, t =>
        0.26 * Math.Min(1, t * 300) * ((Math.Exp(-t * 3.6 / ring) * Math.Sin(Math.Tau * pitch * 2 * t)) + (0.5 * Math.Exp(-t * 6 / ring) * Math.Sin(Math.Tau * pitch * 5.52 * t)) + (0.22 * Math.Exp(-t * 11 / ring) * Math.Sin(Math.Tau * pitch * 10.8 * t))));

    private static double[] Cannon(double strength) => Wave.Mix(
        (0, Wave.Tone(0.7, t => 40 + (90 * Math.Exp(-t * 16)), t => strength * Math.Exp(-t * 6))),
        (0, Wave.Noise(0.4, 9, t => 0.25 * Math.Exp(-t * 7), t => strength * 1.4 * Math.Exp(-t * 9))));

    private static double[] Splash(double strength) => Wave.Noise(0.8, 21, t => 0.12 + (0.5 * Math.Exp(-t * 5)), t => 0.7 * strength * Math.Min(1, t * 18) * Math.Exp(-t * 4.5));

    private static double[] Gong(double strength) => Wave.Render(1.1, t => 0.5 * strength * Math.Min(1, t * 60) * Math.Exp(-t * 3.4) * (Math.Sin(Math.Tau * 82 * t) + (0.6 * Math.Sin(Math.Tau * 121 * t)) + (0.35 * Math.Sin(Math.Tau * 203 * t))));

    private static double[] Shimmer(double strength) => Wave.Mix([.. Enumerable.Range(0, 7).Select(i => (0.05 + (i * 0.055), Wave.Louder(Glass(1100 + (260 * Wave.Scatter(i, 5, 7)), 0.35), 0.3 * strength)))]);
}
