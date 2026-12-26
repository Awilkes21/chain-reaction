using Circuit;
using System.Buffers.Binary;

namespace Works;

// Pure signal design and cue selection. This file also compiles in the offline tests.
public sealed partial class Synth
{
    public enum Tone
    {
        Click, Seat, Switch, Fire, Step, Add, Multiply, Split, Coil, Supply, Burn, Dry, Score, Clear, Fail, Cash,
        Bus, Vault, Release, Gate, Invert, Delay, Dice, Turbine, Relay, Lens, Tap, Discharge, Output, Tally, Copy
    }

    internal enum Layer { Control, Impact, Detail }
    internal const int Rate = 32_000;
    // Reserve separate channels for controls, the main chain and quieter accents.
    // Even simultaneous full-scale peaks have headroom after mixing.
    internal static readonly (int Count, float Gain)[] Mix = [(2, .21f), (4, .12f), (2, .07f)];
    internal readonly record struct Cue(Tone Sound, Layer Layer, int Pan, float Pitch, float Level);

    internal sealed class Sequencer
    {
        readonly float[] nextHit = new float[2];
        float nextDetail, nextOutput;
        int payments;

        public void Reset()
        {
            nextHit[0] = nextHit[1] = nextOutput = nextDetail = 0;
            payments = 0;
        }

        public Cue? Pulse(ShotCue cue, Layout original, float seconds)
        {
            var e = cue.Event;
            int lane = e.Slot & 1;
            int pan = e.Slot >= Engine.Slots + 2 ? 0 : lane * 2 - 1;
            float rise = Math.Clamp((cue.Hits - 1) / 11f, 0, 1);
            float pitch = .92f + .41f * rise;
            switch (e.Kind)
            {
                case ActionKind.Hit:
                    // A simultaneous pair should sound like two mechanisms. Multiple
                    // copies striking the same mechanism share one attack.
                    if (seconds < nextHit[lane]) return null;
                    nextHit[lane] = seconds + .032f;
                    return new(PartSound(cue, original), Layer.Impact, pan, pitch, .66f + .34f * rise);
                case ActionKind.Output or ActionKind.Focus or ActionKind.Bonus or ActionKind.Boss when e.Points != 0:
                    if (seconds < nextOutput) return null;
                    nextOutput = seconds + .035f;
                    Tone payout = e.Points < 0 ? Tone.Dry : e.Kind == ActionKind.Output ? Tone.Output : Tone.Tally;
                    return new(payout, Layer.Impact, pan, pitch + .042f * Math.Min(payments++, 6), 1);
            }

            if (seconds < nextDetail) return null;
            Tone? sound = e.Kind switch
            {
                ActionKind.Bypass or ActionKind.Limit => Tone.Dry,
                ActionKind.Link or ActionKind.Fusion => Tone.Seat,
                ActionKind.Travel when e.Slot < Engine.Slots => Tone.Step,
                ActionKind.Copy when e.Part != Part.Fork => Tone.Copy,
                ActionKind.Keep => Tone.Cash,
                ActionKind.Merge => Tone.Switch,
                ActionKind.Core or ActionKind.Mod or ActionKind.Etch => Tone.Click,
                _ => null
            };
            if (sound == null) return null;
            nextDetail = seconds + (sound == Tone.Step ? .024f : .055f);
            return new(sound.Value, Layer.Detail, pan, pitch, sound == Tone.Step ? .42f : .88f);
        }

        static Tone PartSound(ShotCue cue, Layout original) => cue.Event.Part switch
        {
            Part.Bias => Tone.Add,
            Part.Gain => Tone.Multiply,
            Part.Fork => Tone.Split,
            Part.Bus => Tone.Bus,
            Part.Dynamo => Tone.Supply,
            Part.Coil => Tone.Coil,
            // An energy bonus can change the value even on a storage hit.
            Part.Vault => ((original.Board[cue.Event.Slot]?.Hits ?? 0) + cue.LocalHits) % 2 == 1
                ? Tone.Vault : Tone.Release,
            Part.Gate => Tone.Gate,
            Part.Rectifier => Tone.Invert,
            Part.Delay => Tone.Delay,
            Part.Dice => Tone.Dice,
            Part.Turbine => Tone.Turbine,
            Part.Fuse => cue.Event.IncomingLive > 0 ? Tone.Discharge : Tone.Burn,
            Part.Relay => Tone.Relay,
            Part.Lens => Tone.Lens,
            Part.Tap => Tone.Tap,
            _ => Tone.Step
        };
    }

    // Body frequency sweeps from Start to End. Metal is a fixed, inharmonic
    // resonance. Return is a second mechanical contact, measured in seconds.
    readonly record struct Strike(double Duration, double Start, double End, double Metal, double Noise, double Return = 0);

    static Strike Profile(Tone tone) => tone switch
    {
        Tone.Click => new(.065, 710, 380, 1810, .60),
        Tone.Seat => new(.16, 194, 81, 780, .58, .029),
        Tone.Switch => new(.10, 481, 370, 1490, .65, .022),
        Tone.Fire => new(.37, 88, 358, 336, .28, .056),
        Tone.Step => new(.06, 210, 172, 612, .14),
        Tone.Add => new(.15, 315, 284, 1142, .29),
        Tone.Multiply => new(.27, 312, 672, 905, .08),
        Tone.Split => new(.24, 436, 684, 1630, .11, .048),
        Tone.Bus => new(.23, 316, 106, 438, .30, .018),
        Tone.Supply => new(.28, 114, 730, 538, .16),
        Tone.Coil => new(.28, 187, 238, 824, .16, .066),
        Tone.Vault => new(.22, 146, 88, 677, .45, .064),
        Tone.Release => new(.31, 183, 524, 1060, .28, .035),
        Tone.Gate => new(.14, 278, 162, 1502, .49, .026),
        Tone.Invert => new(.23, 669, 185, 948, .16),
        Tone.Delay => new(.34, 364, 330, 915, .08, .108),
        Tone.Dice => new(.21, 390, 245, 1292, .65, .038),
        Tone.Turbine => new(.32, 79, 533, 486, .11),
        Tone.Burn => new(.40, 178, 51, 437, .91),
        Tone.Discharge => new(.24, 561, 129, 1316, .29),
        Tone.Relay => new(.17, 420, 504, 1086, .40, .025),
        Tone.Lens => new(.29, 658, 703, 1313, .06),
        Tone.Tap => new(.19, 245, 530, 1013, .14),
        Tone.Copy => new(.12, 745, 965, 1762, .04),
        Tone.Dry => new(.14, 117, 85, 333, .51, .034),
        Tone.Output => new(.21, 409, 474, 1226, .16),
        Tone.Tally => new(.19, 669, 720, 1347, .24, .032),
        Tone.Score => new(.44, 395, 396, 993, .12),
        Tone.Clear => new(.87, 444, 444, 1334, .16, .092),
        Tone.Fail => new(.72, 176, 48, 289, .36, .137),
        Tone.Cash => new(.28, 832, 837, 1946, .32, .06),
        _ => throw new ArgumentOutOfRangeException(nameof(tone))
    };

    internal static short[] Render(Tone tone)
    {
        var p = Profile(tone);
        var random = new Random(902 + (int)tone);
        short[] samples = new short[(int)(Rate * p.Duration)];
        double previousNoise = 0;
        for (int i = 0; i < samples.Length; ++i)
        {
            double t = (double)i / Rate;
            double noise = 2 * random.NextDouble() - 1;
            double grain = (noise + previousNoise) * .5;
            previousNoise = noise;
            double wave = StrikeAt(t);
            if (p.Return > 0) wave += .61 * StrikeAt((t - p.Return) * (tone == Tone.Split ? 1.42 : 1.055));
            if (tone == Tone.Dice) wave += .48 * StrikeAt((t - .093) * 1.3);
            if (tone is Tone.Fire or Tone.Burn or Tone.Multiply or Tone.Release or Tone.Clear or Tone.Fail)
                wave += .85 * Math.Sin(Math.Tau * t * (103 - 53 * t)) * Math.Exp(-12 * t);
            if (tone == Tone.Burn) wave += grain * .95 * Math.Exp(-9 * t);
            if (tone is Tone.Supply or Tone.Turbine) wave *= .72 + .28 * Math.Cos(Math.Tau * t * (15 + 67 * t));
            if (tone == Tone.Coil) wave *= .75 + .25 * Math.Cos(144 * t);
            double edge = Math.Min(1, Math.Min(t * 1600, (samples.Length - 1 - i) * 150.0 / Rate));
            samples[i] = (short)(Math.Tanh(wave) * edge * 27_000);

            double StrikeAt(double age)
            {
                if (age <= 0) return 0;
                double x = age / p.Duration;
                double a = Math.Tau * age * (p.Start + (p.End - p.Start) * x * .5);
                double b = Math.Tau * age * p.Metal;
                double body = (.90 * Math.Sin(a) + .21 * Math.Sin(2.013 * a)) * Math.Exp(-4 * x);
                double ring = (.32 * Math.Sin(b) + .14 * Math.Sin(b * 1.67)) * Math.Exp(-7 * x);
                return (body + ring + grain * p.Noise * Math.Exp(-155 * age)) * Math.Min(1, 1600 * age);
            }
        }
        return samples;
    }

    internal static byte[] Stereo(short[] samples, int pan)
    {
        // A and B sit slightly left and right. The same waveform reaches both
        // speakers so mono playback cannot cancel a component.
        byte[] bytes = new byte[4 * samples.Length];
        for (int i = 0; i < samples.Length; i++)
        {
            short full = samples[i], far = (short)(full * .73);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(4 * i), pan > 0 ? far : full);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(4 * i + 2), pan < 0 ? far : full);
        }
        return bytes;
    }
}
