using System.Buffers.Binary;
using Works;
using static Works.Synth;

namespace Circuit.Tests;

public class MechanicalAudioTests
{
    [Fact]
    public void EveryVoiceHasSilentEdgesUsefulLevelAndHeadroomEvenIfAllChannelsPeak()
    {
        double largest = 0;
        foreach (var tone in Enum.GetValues<Tone>())
        {
            var wave = Render(tone);
            Assert.Equal(wave, Render(tone));
            Assert.Equal(0, wave[0]);
            Assert.Equal(0, wave[^1]);
            double rms = Math.Sqrt(wave.Average(v => (double)v * v)) / 32768;
            Assert.True(rms is > .09 and < .35, $"{tone} RMS {rms}");
            double dc = wave.Average(v => (double)v) / 32768;
            Assert.True(Math.Abs(dc) < .015, $"{tone} DC {dc}");
            largest = Math.Max(largest, wave.Max(v => Math.Abs((double)v)) / 32768);
        }
        Assert.True(largest * Mix.Sum(group => group.Count * group.Gain) < .9);
    }

    [Fact]
    public void LanePanKeepsBothChannelsInPhase()
    {
        short[] samples = [-14000, 0, 23891];
        var left = Stereo(samples, -1);
        var right = Stereo(samples, 1);
        var center = Stereo(samples, 0);
        for (int i = 0; i < samples.Length; i++)
        {
            short full = samples[i], soft = (short)(full * .73);
            short Read(byte[] data, int ear) => BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(i * 4 + ear * 2));
            Assert.Equal((full, soft), (Read(left, 0), Read(left, 1)));
            Assert.Equal((soft, full), (Read(right, 0), Read(right, 1)));
            Assert.Equal((full, full), (Read(center, 0), Read(center, 1)));
        }
    }

    [Fact]
    public void EachComponentHasItsOwnImpactAndStoredAndLiveHitsSoundDifferent()
    {
        Tone Voice(Part part, int live = 0)
        {
            var rack = Layout.Starter();
            rack.Board[3] = new(part);
            var hit = new PulseEvent(ActionKind.Hit, 3, 5, 5, 6, Part: part, IncomingLive: live);
            return new Sequencer().Pulse(new(hit, 0, 0, 1, 1, 0, 0), rack, 0)!.Value.Sound;
        }
        var parts = Enum.GetValues<Part>();
        Assert.Equal(parts.Length, parts.Select(p => Voice(p)).Distinct().Count());
        Assert.NotEqual(Voice(Part.Fuse), Voice(Part.Fuse, live: 2));
    }

    [Fact]
    public void VaultUsesItsActualCycleEvenWithLiveBonusesAndEchoes()
    {
        var rack = Layout.Starter();
        rack.Board[0] = new(Part.Vault, Hits: 2);
        var result = Engine.Run(new Shot(rack.Board, new Cell(7, Trait.Live), Plans: [Plan.Echo]));
        var sequence = new Sequencer();
        var contacts = new ShotTimeline(result, 7).Cues.Where(c => c.Event.Part == Part.Vault).ToArray();
        Assert.NotEqual(contacts[0].Event.Before, contacts[0].Event.After);
        var tones = contacts.Select(c => sequence.Pulse(c, rack, c.At)!.Value.Sound);
        Assert.Equal([Tone.Vault, Tone.Release], tones);
    }

    [Fact]
    public void DenseEventsLeaveRoomForBothLanesAndScoringAndResetOnReplay()
    {
        var sequence = new Sequencer();
        var rack = Layout.Starter();
        ShotCue Hit(int hits, int slot = 0) => new(new(ActionKind.Hit, slot, 4, 8, 3, Part: Part.Gain),
            0, 0, hits, 1, 0, 0);
        ShotCue output = new(new(ActionKind.Output, Engine.Slots, 8, 8, 3, Points: 8), 0, 0, Engine.MaxHits, 0, 0, 8);
        var first = sequence.Pulse(Hit(1), rack, 0)!.Value;
        Assert.NotNull(sequence.Pulse(Hit(2, 1), rack, 0));
        for (int i = 3; i <= Engine.MaxHits; i++) Assert.Null(sequence.Pulse(Hit(i), rack, .02f));
        var last = sequence.Pulse(Hit(Engine.MaxHits), rack, .04f)!.Value;
        Assert.True(last.Level > first.Level && last.Pitch > first.Pitch);
        var payment = sequence.Pulse(output, rack, .04f);
        Assert.NotNull(payment);
        Assert.Null(sequence.Pulse(output, rack, .04f));
        sequence.Reset();
        Assert.Equal(first, sequence.Pulse(Hit(1), rack, 0));
        Assert.Equal(payment, sequence.Pulse(output, rack, .04f));
    }
}
