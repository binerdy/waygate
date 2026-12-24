namespace Waygate.App.Sounds;

internal static class Wave
{
    public const int Rate = 44100;

    public static int Scatter(int index, int step, int count) => Math.DivRem(index * step, count).Remainder;

    public static double[] Render(double seconds, Func<double, double> sample) => [.. Enumerable.Range(0, (int)(seconds * Rate)).Select(i => sample(i / (double)Rate))];

    public static double[] Mix(params (double At, double[] Sound)[] parts)
    {
        var mixed = new double[parts.Max(p => (int)(p.At * Rate) + p.Sound.Length)];
        foreach (var (at, sound) in parts)
        {
            var start = (int)(at * Rate);
            for (var i = 0; i < sound.Length; i++)
            {
                mixed[start + i] += sound[i];
            }
        }

        return mixed;
    }

    public static double[] Louder(double[] sound, double factor) => [.. sound.Select(s => s * factor)];

    public static double[] Tone(double seconds, Func<double, double> pitch, Func<double, double> strength, double overtone = 0.3)
    {
        var phase = 0d;
        return Render(seconds, t =>
        {
            phase += Math.Tau * pitch(t) / Rate;
            return strength(t) * (Math.Sin(phase) + (overtone * Math.Sin(2 * phase)));
        });
    }

    // Brightness from 0 to 1 decides how much of the hiss gets through.
    public static double[] Noise(double seconds, int seed, Func<double, double> brightness, Func<double, double> strength)
    {
        var grain = new Grain(seed);
        var smooth = 0d;
        return Render(seconds, t =>
        {
            smooth += Math.Clamp(brightness(t), 0.002, 1) * (grain.Next() - smooth);
            return strength(t) * smooth;
        });
    }

    public static double[] Crackle(double seconds, int seed, double density, double strength)
    {
        var grain = new Grain(seed);
        var level = 0d;
        return Render(seconds, t =>
        {
            if ((grain.Next() + 1) / 2 < density / Rate)
            {
                level = strength * (0.4 + (0.6 * Math.Abs(grain.Next())));
            }

            level *= 0.993;
            return level * grain.Next() * (1 - (t / seconds));
        });
    }

    // A plucked string: noise that keeps running around a loop and loses its edge on the way.
    public static double[] Pluck(double pitch, double seconds, double strength, double softness = 0.5)
    {
        var grain = new Grain((int)pitch + 7);
        var loop = Enumerable.Range(0, Math.Max(2, (int)(Rate / pitch))).Select(_ => grain.Next()).ToArray();
        for (var i = 1; i < loop.Length; i++)
        {
            loop[i] = (loop[i] * (1 - softness)) + (loop[i - 1] * softness);
        }

        var at = 0;
        return Render(seconds, t =>
        {
            var now = loop[at];
            var next = (at + 1) % loop.Length;
            loop[at] = 0.4985 * (now + loop[next]);
            at = next;
            return strength * now * Math.Min(1, (seconds - t) * 20);
        });
    }

    public static double[] Knock(int seed, double pitch, double decay, double strength)
    {
        var grain = new Grain(seed);
        return Render(decay * 6, t =>
        {
            var tone = Math.Sin(Math.Tau * pitch * t) + (0.5 * Math.Sin(Math.Tau * pitch * 2.76 * t));
            return strength * ((0.6 * tone * Math.Exp(-t / decay)) + (0.5 * grain.Next() * Math.Exp(-t / (decay * 0.2))));
        });
    }

    public static byte[] ToFile(double[] samples)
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
