using Circuit;
using Godot;

namespace Works;

// Pre-render every voice once. Playback never schedules simulation work.
public sealed partial class Synth
{
    readonly Sequencer sequencer = new();
    readonly AudioStreamPlayer[][] voices = new AudioStreamPlayer[Mix.Length][];
    readonly int[] cursor = new int[Mix.Length];
    readonly Dictionary<(Tone Sound, int Pan), AudioStreamWav> samples = [];
    internal Preferences Levels { get; set; } = new() { Master = 100 };
    bool muted;
    public bool Muted
    {
        get => muted;
        set
        {
            muted = value;
            if (value) Stop();
        }
    }

    public Synth(Node owner)
    {
        for (int i = 0; i < Mix.Length; i++)
        {
            voices[i] = new AudioStreamPlayer[Mix[i].Count];
            for (int j = 0; j < voices[i].Length; j++)
                owner.AddChild(voices[i][j] = new AudioStreamPlayer());
        }
        foreach (var tone in Enum.GetValues<Tone>())
        {
            var pcm = Render(tone);
            for (int pan = -1; pan <= 1; pan++)
                samples[(tone, pan)] = new AudioStreamWav
                {
                    Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate,
                    Stereo = true, Data = Stereo(pcm, pan)
                };
        }
    }

    public void Stop()
    {
        foreach (var layer in voices)
            foreach (var player in layer) player.Stop();
        sequencer.Reset();
    }

    public void Play(Tone tone, float pitch = 1f, float db = 0)
    {
        if (tone == Tone.Fire) sequencer.Reset();
        if (!Muted) Play(new Cue(tone, Layer.Control, 0, pitch, Mathf.DbToLinear(db)));
    }

    internal void Pulse(ShotCue cue, Layout original, float seconds)
    {
        if (Muted) return;
        if (sequencer.Pulse(cue, original, seconds) is Cue sound) Play(sound);
    }

    void Play(Cue cue)
    {
        float gain = Levels.Gain(cue.Sound is Tone.Click or Tone.Switch or Tone.Seat or Tone.Cash);
        if (gain <= 0) return;
        int layer = (int)cue.Layer;
        var group = voices[layer];
        var player = group[cursor[layer]];
        cursor[layer] = (cursor[layer] + 1) % group.Length;
        player.Stream = samples[(cue.Sound, cue.Pan)];
        player.PitchScale = Math.Clamp(cue.Pitch, .5f, 1.65f);
        player.VolumeDb = Mathf.LinearToDb(gain * Mix[layer].Gain * Math.Clamp(cue.Level, .001f, 1f));
        player.Play();
    }
}
