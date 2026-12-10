using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Plays the DOS presentation pack's speaker routines for the Client's cues.</summary>
internal sealed class PcSpeaker(Ultima1DosAudio? audio)
{
    internal const int SampleRate = 48_000;
    private const short Amplitude = 4096;
    // Death sounds the damage cue three times before the death notice.
    private const int DeathRepeats = 3;
    // The space frame routine clicks as it starts and again as it ends.
    private const int FrameClicks = 2;
    // The front view's drawing time between those clicks, in 4.77 MHz clocks: the median time from the first click's
    // last write to the second click's first on the cycle-exact XT model with a CGA card and the IBM BIOS (MartyPC,
    // 28 frames; 177,856 to 202,906 depending on the stars drawn). See docs/re/ultima1/dos-speaker.md, "Frame clicks".
    internal const int FrameDrawClocks = 187_136;
    // The jump's star frames in modes 1 and 3 (2138, 215d) draw for 135,160 and 187,890 clocks between their clicks
    // (medians of 201 and 200 frames on the same model).
    internal const int StreakDrawClocks = 135_160;
    internal const int WarpDrawClocks = 187_890;

    /// <summary>The library routine each Client cue uses, after docs/re/ultima1/dos-speaker.md.</summary>
    internal static Ultima1DosSpeakerCue? Routine(Ultima1SoundCue cue) => cue switch
    {
        Ultima1SoundCue.BlockedMove or Ultima1SoundCue.DungeonBlocked or Ultima1SoundCue.Collision =>
            Ultima1DosSpeakerCue.Bump,
        Ultima1SoundCue.Allocation or Ultima1SoundCue.Rejection or Ultima1SoundCue.SettlementBlocked =>
            Ultima1DosSpeakerCue.Refusal,
        Ultima1SoundCue.Trap or Ultima1SoundCue.PlayerDamaged or Ultima1SoundCue.TargetHit or Ultima1SoundCue.Death =>
            Ultima1DosSpeakerCue.Hit,
        Ultima1SoundCue.CreatureAttack => Ultima1DosSpeakerCue.Attacked,
        Ultima1SoundCue.Step => Ultima1DosSpeakerCue.Step,
        Ultima1SoundCue.Donation or Ultima1SoundCue.ChamberKill or Ultima1SoundCue.SpellSucceeded or
            Ultima1SoundCue.Resurrection or Ultima1SoundCue.Reward or Ultima1SoundCue.DungeonQuest or
            Ultima1SoundCue.SignpostQuest => Ultima1DosSpeakerCue.Magic,
        Ultima1SoundCue.SpellFizzled => Ultima1DosSpeakerCue.Fizzle,
        Ultima1SoundCue.Swing => Ultima1DosSpeakerCue.Swing,
        Ultima1SoundCue.Gunfire or Ultima1SoundCue.AlienFired => Ultima1DosSpeakerCue.Gunfire,
        Ultima1SoundCue.SpaceFrame or Ultima1SoundCue.StreakFrame or Ultima1SoundCue.WarpFrame =>
            Ultima1DosSpeakerCue.Frame,
        _ => null
    };

    private static int? FrameDrawTime(Ultima1SoundCue cue) => cue switch
    {
        Ultima1SoundCue.SpaceFrame => FrameDrawClocks,
        Ultima1SoundCue.StreakFrame => StreakDrawClocks,
        Ultima1SoundCue.WarpFrame => WarpDrawClocks,
        _ => null
    };

    internal Ultima1SoundSample? GetSample(Ultima1SoundCue cue)
    {
        if (audio is null || Routine(cue) is not { } routine)
            return null;
        var periods = audio[routine];
        var repeats = cue switch
        {
            Ultima1SoundCue.Death => DeathRepeats,
            Ultima1SoundCue.SpaceFrame or Ultima1SoundCue.StreakFrame or Ultima1SoundCue.WarpFrame => FrameClicks,
            _ => 1
        };
        var click = periods.Length;
        if (repeats > 1)
            periods = [.. Enumerable.Repeat(periods, repeats).SelectMany(pattern => pattern)];
        // The line is low between routines, so the drawing time lengthens the second click's first (low) interval.
        if (FrameDrawTime(cue) is { } drawing)
            periods[click] += drawing;
        return new(Synthesize(periods), SampleRate) { Queued = true };
    }

    /// <summary>Renders alternating speaker levels, starting low, as the mean level over each output sample.</summary>
    internal static byte[] Synthesize(int[] periods)
    {
        var total = periods.Sum(period => (long)period);
        var sampleCount = (int)Math.Ceiling((double)total * SampleRate / Ultima1DosAudio.ClockRate);
        var high = new double[sampleCount];
        long start = 0;
        for (var interval = 0; interval < periods.Length; interval++)
        {
            var end = start + periods[interval];
            if (interval % 2 == 1)
                AddHigh(high, Position(start), Position(end));
            start = end;
        }

        var pcm = new byte[sampleCount * sizeof(short)];
        for (var sample = 0; sample < sampleCount; sample++)
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(sample * sizeof(short)),
                (short)Math.Round(Math.Clamp(high[sample], 0, 1) * Amplitude));
        return pcm;

        static double Position(long clocks) => (double)clocks * SampleRate / Ultima1DosAudio.ClockRate;
    }

    private static void AddHigh(double[] high, double from, double to)
    {
        var first = (int)Math.Floor(from);
        var last = Math.Min((int)Math.Ceiling(to), high.Length) - 1;
        for (var sample = first; sample <= last; sample++)
            high[sample] += Math.Min(to, sample + 1) - Math.Max(from, sample);
    }
}
