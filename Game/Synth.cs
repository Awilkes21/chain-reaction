using Godot;

namespace Works;

// One-shot voices are rendered to PCM once. The audio clock never drives the machine.
public sealed class Synth
{
    public enum Tone { Click, Seat, Switch, Fire, Step, Add, Multiply, Split, Coil, Supply, Burn, Dry, Score, Clear, Fail, Cash }
    private readonly AudioStreamPlayer[] voices = new AudioStreamPlayer[12];
    private readonly Dictionary<Tone, AudioStreamWav> samples = [];
    private int voice;
    public bool Muted;

    public Synth(Node owner)
    {
        for (int i = 0; i < voices.Length; i++) owner.AddChild(voices[i] = new AudioStreamPlayer());
        foreach (var tone in Enum.GetValues<Tone>()) samples[tone] = Render(tone);
    }

    public void Play(Tone tone, float pitch = 1f, float db = 0)
    {
        if (Muted) return;
        var v = voices[voice++ % voices.Length];
        v.Stream = samples[tone];
        v.PitchScale = pitch;
        v.VolumeDb = -8 + db;
        v.Play();
    }

    private static AudioStreamWav Render(Tone tone)
    {
        const int rate = 24000;
        var (length, hz, slide, grit) = tone switch
        {
            Tone.Click => (.055, 920, -480, .4),
            Tone.Seat => (.14, 215, -140, .5),
            Tone.Switch => (.09, 730, 130, .35),
            Tone.Fire => (.38, 114, 280, .32),
            Tone.Step => (.08, 220, -20, .08),
            Tone.Add => (.21, 330, 2, .03),
            Tone.Multiply => (.31, 440, 110, .01),
            Tone.Split => (.26, 494, 246, .03),
            Tone.Coil => (.28, 262, 60, .09),
            Tone.Supply => (.27, 165, 500, .08),
            Tone.Burn => (.4, 182, -130, .85),
            Tone.Dry => (.15, 110, -42, .33),
            Tone.Score => (.46, 660, 0, .01),
            Tone.Clear => (.91, 440, 0, .02),
            Tone.Fail => (.84, 180, -105, .04),
            _ => (.28, 880, 0, .15)
        };
        var noise = new Random(42);
        byte[] data = new byte[(int)(rate * length) * 2];
        for (int i = 0; i < data.Length / 2; i++)
        {
            double t = (double)i / rate, x = t / length;
            double a = Math.Tau * t * (hz + slide * x * .5);
            double wave = Math.Sin(a) * .6 + Math.Sin(a * 2.003) * .18;
            if (tone is Tone.Clear or Tone.Score or Tone.Split or Tone.Cash)
                wave += .3 * Math.Sin(a * 1.5) + (x > .12 ? .22 * Math.Sin(a * 2.5) : 0);
            if (tone is Tone.Fire or Tone.Seat or Tone.Multiply)
                wave += .62 * Math.Sin(Math.Tau * t * (100 - 38 * x));
            wave += (2 * noise.NextDouble() - 1) * grit * Math.Exp(-18 * x);
            double env = Math.Min(t * 750, 1) * Math.Pow(1 - x, 2.5);
            short value = (short)(Math.Tanh(wave * env) * 24000);
            data[2 * i] = (byte)value;
            data[2 * i + 1] = (byte)(value >> 8);
        }
        return new() { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data };
    }
}
