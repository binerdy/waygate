namespace Waygate.App.Sounds;

// Every sound is computed, so there are no recordings to license or ship.
public static class SoundSynth
{
    public static byte[] Create(SoundKind kind, string themeId) => Wave.ToFile(Compose(kind, themeId, Instrument.For(themeId)));

    private static double[] Compose(SoundKind kind, string themeId, Instrument with) => kind switch
    {
        SoundKind.Dice => Clatter(themeId),
        SoundKind.Slash => Followed(with, 0.6, (0, Swish(0.16, 0.5, 0.9)), (0.05, Clang(1900, 0.35))),
        SoundKind.Pierce => Followed(with, 0.5, (0, Swish(0.09, 0.7, 0.8)), (0.06, Wave.Knock(4, 240, 0.05, 0.9))),
        SoundKind.Blunt => Followed(with, 0.6, (0, with.Drum(1.1)), (0, Wave.Knock(6, 70, 0.2, 0.8))),
        SoundKind.Critical => Followed(with, 1, (0, Swish(0.12, 0.6, 1)), (0.06, with.Drum(1.4)), (0.07, Clang(1500, 0.6)), (0.12, with.Chord(0.9, 0, 4, 7))),
        SoundKind.Shot => Wave.Mix((0, Wave.Knock(2, themeId == "pirate" ? 90 : 420, 0.05, 1)), (0.01, Swish(0.24, 0.35, 0.7))),
        SoundKind.Miss => Swish(0.3, 0.3, 0.8),
        SoundKind.Fire => Followed(with, 0.5, (0, Wave.Noise(0.9, 11, t => 0.06 + (0.16 * Math.Exp(-t * 3)), t => 2.4 * Math.Min(1, t * 14) * Math.Exp(-t * 3.2))), (0.05, Wave.Crackle(0.9, 12, 90, 0.8))),
        SoundKind.Cold => Followed(with, 0.4, (0, Wave.Noise(0.5, 13, _ => 0.8, t => 0.3 * Math.Min(1, t * 9) * Math.Exp(-t * 6))), (0.04, Splinters(9, 2600)), (0.1, Splinters(7, 3600))),
        SoundKind.Lightning => Followed(with, 0.5, (0, Wave.Crackle(0.5, 14, 500, 1.6)), (0.02, Wave.Render(0.4, t => 0.5 * Math.Exp(-t * 9) * Math.Sign(Math.Sin(Math.Tau * (55 + (900 * Math.Exp(-t * 26))) * t)))), (0.08, Rumble(0.8, 0.7))),
        SoundKind.Thunder => Followed(with, 0.4, (0, Rumble(1.4, 1.5)), (0, with.Drum(1.3))),
        SoundKind.Acid => Followed(with, 0.3, (0, Wave.Noise(0.9, 15, _ => 0.9, t => 0.3 * Math.Min(1, t * 8) * Math.Exp(-t * 2.8))), (0.1, Bubbles(6, 420))),
        SoundKind.Poison => Followed(with, 0.3, (0, Bubbles(9, 230)), (0, Glide(0.8, 180, 120, 0.3))),
        SoundKind.Necrotic => Followed(with, 0.3, (0, Glide(1.1, 170, 62, 0.8)), (0, Wave.Noise(1.1, 16, _ => 0.05, t => 1.1 * Math.Sin(Math.PI * t / 1.1)))),
        SoundKind.Radiant => Wave.Mix((0, with.Chord(1.2, 7, 9, 11, 14)), (0.05, Splinters(6, 2200)), (0, with.Trail(0.4))),
        SoundKind.Psychic => Followed(with, 0.4, (0, Wave.Tone(0.9, t => 520 + (130 * Math.Sin(Math.Tau * 8 * t)), t => 0.45 * Math.Sin(Math.PI * t / 0.9))), (0.05, Glide(0.8, 900, 300, 0.25))),
        SoundKind.Force => Followed(with, 0.5, (0, Glide(0.35, 700, 90, 0.8)), (0.08, with.Drum(1))),
        SoundKind.Triumph => Wave.Mix((0, with.Melody(0.09, 0.8, 0, 2, 4, 7)), (0.36, with.Chord(1.3, 7, 9, 11, 14)), (0.36, with.Trail(1))),
        SoundKind.Disaster => Wave.Mix((0, with.Melody(0.17, 0.8, 4, 2, 0, -3)), (0.5, with.Drum(1)), (0.52, Glide(0.8, 130, 55, 0.6))),
        SoundKind.Heal => Followed(with, 0.4, (0, with.Melody(0.1, 0.8, 4, 7, 9, 11))),
        SoundKind.Cast => Followed(with, 0.9, (0, Glide(0.55, 220, 660, 0.3)), (0.05, with.Melody(0.07, 0.6, 0, 4, 8, 11))),
        SoundKind.Shield => Followed(with, 0.4, (0, Clang(720, 0.5)), (0.03, with.Chord(0.6, 0, 4))),
        SoundKind.Resisted => Wave.Mix((0, Clang(460, 0.45)), (0, Wave.Knock(8, 160, 0.06, 0.8))),
        SoundKind.Saved => with.Melody(0.09, 0.6, 4, 7),
        SoundKind.NotSaved => with.Melody(0.13, 0.6, 3, 0),
        SoundKind.Condition => Followed(with, 0.4, (0, with.Melody(0.1, 0.6, 5, 3, 1)), (0, Glide(0.6, 300, 180, 0.25))),
        SoundKind.ConditionEnded => with.Melody(0.08, 0.6, 1, 3, 5, 7),
        SoundKind.Focus => Wave.Mix((0, with.Chord(1.1, 0, 4)), (0, Wave.Tone(1, _ => with.Pitch(-7), t => 0.25 * Math.Sin(Math.PI * t)))),
        SoundKind.FocusLost => Wave.Mix((0, Splinters(8, 1800)), (0.05, with.Melody(0.08, 0.5, 4, 1))),
        SoundKind.Reaction => Wave.Mix((0, Swish(0.1, 0.6, 0.8)), (0.04, with.Melody(0.05, 0.4, 7, 9))),
        SoundKind.Steps => Wave.Mix((0, Step(1)), (0.17, Step(2)), (0.34, Step(3))),
        SoundKind.Dash => Wave.Mix((0, Step(1)), (0.09, Step(2)), (0.18, Step(3)), (0.27, Step(4)), (0, Swish(0.4, 0.25, 0.7))),
        SoundKind.Dodge => Wave.Mix((0, Swish(0.14, 0.4, 0.7)), (0.13, Swish(0.18, 0.3, 0.6))),
        SoundKind.Hide => Wave.Mix((0, Swish(0.6, 0.08, 1.1)), (0.1, with.Melody(0.16, 0.5, 2, 1))),
        SoundKind.Help => with.Melody(0.08, 0.6, 0, 2, 4),
        SoundKind.StandUp => Wave.Mix((0, Step(5)), (0.1, with.Melody(0.08, 0.5, 0, 4))),
        SoundKind.Down => Wave.Mix((0, with.Drum(1.2)), (0.05, Glide(0.7, 200, 60, 0.6)), (0.1, with.Melody(0.16, 0.7, 2, 0, -3))),
        SoundKind.HeartHolds => Wave.Mix((0, Heartbeat(1)), (0.55, with.Melody(0.1, 0.6, 2, 4))),
        SoundKind.HeartFails => Wave.Mix((0, Heartbeat(1.1)), (0.55, with.Melody(0.14, 0.7, 1, -2))),
        SoundKind.Stable => Wave.Mix((0, Heartbeat(0.8)), (0.5, Heartbeat(0.8)), (0.6, with.Chord(1.2, 0, 2, 4))),
        SoundKind.Revived => Followed(with, 1, (0, Glide(0.4, 180, 720, 0.35)), (0.15, with.Melody(0.08, 0.7, 0, 4, 7, 11)), (0.5, with.Chord(1.2, 7, 9, 11))),
        SoundKind.Death => Wave.Mix((0, Heartbeat(0.9)), (0.7, with.Chord(1.8, -7, -5, -3)), (0.7, Glide(1.6, 110, 50, 0.5))),
        SoundKind.Turn => with.Melody(0.13, 0.8, 0, 4),
        SoundKind.Round => Wave.Mix((0, with.Drum(0.9)), (0.05, with.Chord(0.7, 0, 4))),
        SoundKind.BattleStart => Wave.Mix((0, with.Drum(1.2)), (0.22, with.Drum(1)), (0.44, with.Drum(1.3)), (0.44, with.Chord(1.3, -7, 0, 4, 7)), (0.5, Clang(1500, 0.5))),
        SoundKind.Victory => Wave.Mix((0, with.Melody(0.13, 0.7, 0, 2, 4, 4, 7)), (0.68, with.Chord(1.7, 0, 4, 7, 9)), (0.68, with.Drum(1)), (0.7, with.Trail(1.1))),
        SoundKind.Defeat => Wave.Mix((0, with.Melody(0.24, 1, 4, 3, 1, 0)), (0.9, with.Chord(1.7, -7, -5, -3)), (0.9, with.Drum(1.1))),
        SoundKind.BattleOver => Wave.Mix((0, with.Melody(0.16, 0.8, 4, 2)), (0.32, with.Chord(1.2, 0, 4))),
        SoundKind.LevelUp => Wave.Mix((0, with.Melody(0.08, 0.6, 0, 2, 4, 7, 9, 11)), (0.5, with.Chord(1.8, 7, 11, 14)), (0.5, with.Trail(1.2)), (0.5, with.Drum(0.7))),
        SoundKind.ShortRest => Wave.Mix((0, Wave.Crackle(2, 31, 30, 0.35)), (0.1, with.Melody(0.24, 1, 4, 2, 0))),
        _ => Wave.Mix((0, Wave.Noise(2.6, 32, _ => 0.03, t => 0.9 * Math.Sin(Math.PI * t / 2.6))), (0.1, with.Melody(0.34, 1.2, 7, 4, 2, 0))),
    };

    private static double[] Followed(Instrument with, double trail, params (double At, double[] Sound)[] parts) => Wave.Mix([.. parts, (0.08, with.Trail(trail))]);

    private static double[] Swish(double seconds, double brightness, double strength) => Wave.Noise(seconds, 1, t => 0.03 + (brightness * Math.Sin(Math.PI * t / seconds)), t => strength * Math.Pow(Math.Sin(Math.PI * t / seconds), 2));

    private static double[] Clang(double pitch, double strength) => Wave.Render(0.7, t =>
        strength * 0.4 * ((Math.Exp(-t * 7) * Math.Sin(Math.Tau * pitch * t)) + (0.7 * Math.Exp(-t * 9) * Math.Sin(Math.Tau * pitch * 1.483 * t)) + (0.5 * Math.Exp(-t * 14) * Math.Sin(Math.Tau * pitch * 2.17 * t))));

    private static double[] Glide(double seconds, double from, double to, double strength) => Wave.Tone(seconds, t => from * Math.Pow(to / from, t / seconds), t => strength * Math.Min(1, t * 30) * (1 - (t / seconds)));

    private static double[] Rumble(double seconds, double strength) => Wave.Noise(seconds, 17, t => 0.035 + (0.1 * Math.Exp(-t * 9)), t => 3 * strength * Math.Min(1, t * 30) * Math.Exp(-t * 3 / seconds));

    private static double[] Splinters(int count, double pitch) => Wave.Mix([.. Enumerable.Range(0, count).Select(i => (i * 0.035, Wave.Render(0.18, t => 0.22 * Math.Exp(-t * 26) * Math.Sin(Math.Tau * pitch * (1 + (0.13 * Wave.Scatter(i, 5, 7))) * t))))]);

    private static double[] Bubbles(int count, double pitch) => Wave.Mix([.. Enumerable.Range(0, count).Select(i => (i * 0.085, Wave.Tone(0.11, t => pitch * (1 + (0.25 * Wave.Scatter(i, 3, 5))) * (1 + (t * 9)), t => 0.5 * Math.Sin(Math.PI * t / 0.11))))]);

    private static double[] Heartbeat(double strength) => Wave.Mix((0, Wave.Knock(1, 58, 0.07, strength)), (0.2, Wave.Knock(2, 48, 0.09, strength * 0.8)));

    private static double[] Step(int seed) => Wave.Mix((0, Wave.Knock(seed, 120 + (seed * 9), 0.03, 0.5)), (0, Wave.Noise(0.1, seed, _ => 0.2, t => 0.5 * Math.Exp(-t * 40))));

    // Knocks come closer together and get quieter, like a die that runs out of speed.
    private static double[] Clatter(string themeId)
    {
        var (pitch, body, decay) = themeId switch
        {
            "pirate" => (560, 150, 0.06),
            "wizard" => (1650, 420, 0.09),
            _ => (780, 210, 0.05),
        };
        var knocks = new List<(double At, double[] Sound)>();
        var gap = 0.2;
        var strength = 0.85;
        var at = 0.12;
        while (at < 1.25)
        {
            var seed = knocks.Count;
            knocks.Add((at, Wave.Knock(seed, pitch * (1 + (0.11 * (seed % 6))), decay, strength)));
            knocks.Add((at + 0.004, Wave.Knock(seed + 50, body, 0.08, strength * 0.7)));
            at += gap;
            gap = Math.Max(0.045, gap * 0.8);
            strength *= 0.82;
        }

        return Wave.Mix([.. knocks]);
    }
}
