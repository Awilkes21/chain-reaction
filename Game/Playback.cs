using Circuit;
using Godot;
using ActionKind = Circuit.ActionKind;
using Tone = Works.Synth.Tone;

namespace Works;

public partial class Machine
{
    ShotReel reel = new();
    List<RoundStat> history => reel.History;
    Result? best => reel.Peak?.Result.Score == S.Best ? reel.Peak.Result : null;
    int bestRound => reel.Peak?.Round ?? 0;
    Clip clip = null!;
    ShotTimeline film = null!;
    bool reviewing, paused, looping, cleanView;
    int clipIndex, cursor, reviewSpeed;
    static readonly float[] ReviewRates = [1, 2, .5f, .25f];
    float Rate => reviewing ? ReviewRates[reviewSpeed] : speed switch { 1 => 2, 2 => 5, _ => 1 };
    bool Paid => playTime >= film.Settled;
    int HitCount => cursor == 0 ? 0 : film.Cues[cursor - 1].Hits;
    long Displayed => film.Counter(playTime).Value;
    int? ActivePartner => playingBack ? clip.Record.Partner : partner;

    void StartShot()
    {
        string snapshot = Saves.Encode(live);
        last = live.Fire(selected, partner);
        reel.Capture(snapshot, selected, partner, last);
        if (!Practicing)
        {
            playtest?.Shot(live, reel.Clips[^1].Source, selected, partner, last);
            uploads?.Log?.Shot(live, reel.Clips[^1].Source, selected, partner, last);
        }
        if (live.Shopping) PrepareAdvice();
        picked = false;
        Save();
        held = -1;
        deckIndex = 0;
        reviewing = false;
        BeginClip(reel.Clips.Count - 1);
        if (speed == 3 || settings.Reduced) FinishShot(true);
    }

    void Replay(Cmd action, int round)
    {
        Clip? choice = action switch
        {
            Cmd.Highlight => best == null ? null : reel.Peak,
            Cmd.ReplayRound => reel.Clips.Where(c => c.Round == round).MaxBy(c => c.Result.Score),
            _ => reel.Clips.LastOrDefault()
        };
        if (choice == null) { Notify("No recording available for this shot."); return; }
        reviewing = true;
        sheet = Sheet.None;
        held = -1;
        BeginClip(choice.Source.S.Fired - reel.Clips[0].Source.S.Fired);
    }

    void BeginClip(int index)
    {
        dragging = false;
        pressed = default;
        clipIndex = index;
        clip = reel.Clips[index];
        film = new(clip.Result, clip.Source.Energy);
        playingBack = true;
        paused = false;
        playTime = shake = cursor = 0;
        synth.Stop();
        if (reviewing || speed != 3 && !settings.Reduced) synth.Play(Tone.Fire);
    }

    void FinishShot(bool skipped = false)
    {
        playingBack = false;
        pressed = default;
        shake = 0;
        if (skipped && !Paid || reviewing) synth.Stop();
        if (reviewing)
        {
            reviewing = paused = cleanView = false;
            return;
        }
        finishedAt = time;
        if (skipped && !Paid || speed == 3) PlayOutcome();
        ResetHand();
    }

    void PlayOutcome() => synth.Play(clip.Cleared ? Tone.Clear :
        clip.Shots == Run.Shots ? Tone.Fail : Tone.Score);

    void Animate(float dt)
    {
        if (paused)
        {
            if (capture) AdvanceCapture(dt);
            return;
        }
        bool paidBefore = Paid;
        playTime = Math.Min(film.Duration, playTime + dt * Rate);
        while (cursor < film.Cues.Length && film.Cues[cursor].At <= playTime)
        {
            var cue = film.Cues[cursor++];
            var e = cue.Event;
            synth.Pulse(cue, Rack, playTime);
            if (e.Kind == ActionKind.Burn || e.Kind == ActionKind.Hit && Math.Abs(e.After) >= 50)
                shake = Math.Max(shake, 1.6f);
            if (e.Points != 0)
                shake = Math.Max(shake, Math.Clamp(MathF.Log10(Math.Abs(e.Points) + 1) * 1.3f, 1, 5));
        }
        if (Paid && !paidBefore)
        {
            PlayOutcome();
            if (clip.Cleared) shake = 4;
        }
        if (playTime < film.Duration) return;
        if (!reviewing) FinishShot();
        else if (looping) BeginClip(clipIndex);
        else paused = true;
    }

    bool capture, captureDemo;
    float tail;

    // Godot movie writer only. Both captures are read-only and exit automatically.
    void AdvanceCapture(float dt)
    {
        tail += dt;
        if (tail < .42f) return;
        if (!captureDemo) { GetTree().Quit(); return; }
        if (clipIndex + 1 < reel.Clips.Count)
        {
            tail = 0;
            BeginClip(reel.Clips.Count - 1);
            return;
        }
        FinishShot();
        finishedAt = time;
    }

    void PlaybackKey(Key key)
    {
        if (key == Key.M) PlaybackCommand(Cmd.Sound);
        if (key is Key.Escape or Key.Enter || key == Key.Space && !reviewing) FinishShot(true);
        else if (reviewing)
        {
            switch (key)
            {
                case Key.C: cleanView = !cleanView; break;
                case Key.Space: PlaybackCommand(Cmd.Pause); break;
                case Key.S: PlaybackCommand(Cmd.Rate); break;
                case Key.L: PlaybackCommand(Cmd.Loop); break;
                case Key.Home: PlaybackCommand(Cmd.Rewind); break;
                case Key.Left: Seek(playTime - .1f); break;
                case Key.Right: Seek(playTime + .1f); break;
                case Key.Up: PlaybackCommand(Cmd.Cycle, -1); break;
                case Key.Down: PlaybackCommand(Cmd.Cycle, 1); break;
            }
        }
    }

    void Scrub(float x) => Seek((x - TapeX) / TapeWidth * film.Duration);

    void Seek(float seconds)
    {
        paused = true;
        shake = 0;
        synth.Stop();
        playTime = Math.Clamp(seconds, 0, film.Duration);
        cursor = film.Cursor(playTime);
    }

    void PlaybackCommand(Cmd command, int id = 0)
    {
        if (command == Cmd.Skip) { FinishShot(true); return; }
        if (command == Cmd.Sound && !audit) ToggleMute();
        if (!reviewing) return;
        switch (command)
        {
            case Cmd.Rate: reviewSpeed = (reviewSpeed + 1) % ReviewRates.Length; break;
            case Cmd.Cycle:
                int target = clipIndex + id;
                if ((uint)target < reel.Clips.Count) BeginClip(target);
                break;
            case Cmd.Pause:
                if (playTime == film.Duration) BeginClip(clipIndex);
                else if (paused) paused = false;
                else Seek(playTime);
                break;
            case Cmd.Loop:
                looping = !looping;
                if (looping && playTime == film.Duration) BeginClip(clipIndex);
                break;
            case Cmd.Rewind: BeginClip(clipIndex); break;
        }
    }
}
