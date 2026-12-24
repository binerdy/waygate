namespace Waygate.App.Sounds;

// Every sound is computed, so there are no recordings to license or ship.
public static class SoundSynth
{
    private const int Rate = 44100;

    public static byte[] Create(SoundKind kind) => ToWave(kind switch
    {
        SoundKind.Dice => Clatter(),
        SoundKind.Triumph => Chime([523.25, 659.25, 783.99, 1046.5], 0.09, 0.9),
        SoundKind.Disaster => Chime([311.13, 233.08, 155.56], 0.16, 0.8),
        SoundKind.Hit => Mix(0.35, (0, Knock(0, 95, 0.3, 0.9)), (0, Knock(1, 420, 0.06, 0.5))),
        SoundKind.Miss => Whoosh(),
        SoundKind.Heal => Chime([659.25, 880], 0.12, 0.7),
        _ => Chime([392, 587.33], 0.14, 0.9),
    });

    // Knocks come closer together and get quieter, like a die that runs out of speed.
    private static double[] Clatter()
    {
        var knocks = new List<(double At, double[] Sound)>();
        var gap = 0.2;
        var strength = 0.85;
        var at = 0.12;
        while (at < 1.25)
        {
            var seed = knocks.Count;
            knocks.Add((at, Knock(seed, 780 + (85 * (seed % 6)), 0.05, strength)));
            knocks.Add((at + 0.004, Knock(seed + 50, 210, 0.08, strength * 0.7)));
            at += gap;
            gap = Math.Max(0.045, gap * 0.8);
            strength *= 0.82;
        }

        return Mix(1.5, [.. knocks]);
    }

    private static double[] Knock(int seed, double pitch, double decay, double strength)
    {
        var noise = new uint[1] { (uint)(seed * 7919) + 1 };
        return Render(decay * 6, t =>
        {
            noise[0] = unchecked((noise[0] * 1664525) + 1013904223);
            var grain = (noise[0] / (double)uint.MaxValue * 2) - 1;
            var tone = Math.Sin(Math.Tau * pitch * t) + (0.5 * Math.Sin(Math.Tau * pitch * 2.76 * t));
            return strength * ((0.6 * tone * Math.Exp(-t / decay)) + (0.5 * grain * Math.Exp(-t / (decay * 0.2))));
        });
    }

    private static double[] Chime(double[] notes, double gap, double ring) => Mix(
        (notes.Length * gap) + ring,
        [.. notes.Select((note, i) => (i * gap, Render(ring, t => 0.32 * Math.Min(1, t * 200) * Math.Exp(-t * 4.5 / ring) * (Math.Sin(Math.Tau * note * t) + (0.35 * Math.Sin(Math.Tau * note * 2 * t)) + (0.12 * Math.Sin(Math.Tau * note * 3.01 * t))))))]);

    private static double[] Whoosh()
    {
        uint noise = 1;
        var smooth = 0d;
        return Render(0.3, t =>
        {
            noise = unchecked((noise * 1664525) + 1013904223);
            var grain = (noise / (double)uint.MaxValue * 2) - 1;
            var swell = Math.Sin(Math.PI * t / 0.3);
            smooth += (0.05 + (0.25 * swell)) * (grain - smooth);
            return 0.8 * swell * swell * smooth;
        });
    }

    private static double[] Render(double seconds, Func<double, double> sample) => [.. Enumerable.Range(0, (int)(seconds * Rate)).Select(i => sample(i / (double)Rate))];

    private static double[] Mix(double seconds, params (double At, double[] Sound)[] parts)
    {
        var mixed = new double[(int)(seconds * Rate)];
        foreach (var (at, sound) in parts)
        {
            var start = (int)(at * Rate);
            for (var i = 0; i < sound.Length && start + i < mixed.Length; i++)
            {
                mixed[start + i] += sound[i];
            }
        }

        return mixed;
    }

    private static byte[] ToWave(double[] samples)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var size = samples.Length * 2;
        writer.Write("RIFF"u8);
        writer.Write(36 + size);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(Rate);
        writer.Write(Rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(size);
        foreach (var sample in samples)
        {
            writer.Write((short)(Math.Tanh(sample) * 0.7 * short.MaxValue));
        }

        writer.Flush();
        return stream.ToArray();
    }
}
