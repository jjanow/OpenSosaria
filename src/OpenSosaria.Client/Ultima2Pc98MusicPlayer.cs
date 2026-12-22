using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Plays the PC-9801 songs as a stream of signed 16-bit mono samples at <see cref="SampleRate"/>. Song time only
/// passes while samples are rendered. Not safe for use from two threads at once.
/// </summary>
internal sealed class Ultima2Pc98MusicPlayer
{
    internal const int SampleRate = Ym2203.SampleRate;

    private readonly Ym2203 chip;
    private readonly Ultima2Pc98SoundBios bios;
    private readonly Queue<OpnWrite> pending = new();
    private long rendered;

    /// <param name="chip">A chip to share with sound effects, or null for one of the player's own.</param>
    /// <param name="log">Receives every register write as it is scheduled, for tests and comparisons.</param>
    internal Ultima2Pc98MusicPlayer(Ultima2Pc98Music music, Ym2203? chip = null, Action<OpnWrite>? log = null)
    {
        this.chip = chip ?? new();
        bios = new(music, write =>
        {
            pending.Enqueue(write);
            log?.Invoke(write);
        });
    }

    /// <summary>The song that is playing, 1 to 10, or 0 for none.</summary>
    internal int CurrentSong => bios.CurrentSong;

    /// <summary>
    /// Starts a song, after the original's third of a second of silence. It repeats until another call. Asking for
    /// the song that is already playing does nothing, so a caller may name the wanted song every frame.
    /// </summary>
    internal void Start(int songId)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(songId, 1);
        bios.Select(songId, Clock(rendered));
    }

    /// <summary>Silences the music. The FM and SSG channels go quiet within about 45 ms of rendered sound.</summary>
    internal void Stop() => bios.Select(0, Clock(rendered));

    /// <summary>Fills the buffer with the next samples, silence included.</summary>
    internal void Render(Span<short> samples)
    {
        while (!samples.IsEmpty)
        {
            // Let the BIOS model run ahead to the end of this stretch, then stop short at its next write.
            var count = Math.Min(samples.Length, SampleRate / 1000);
            bios.RunUntil(Clock(rendered + count));
            while (pending.TryPeek(out var write) && write.Clock <= Clock(rendered))
                chip.Write(pending.Dequeue().Register, write.Value);
            if (pending.TryPeek(out var next))
                count = (int)Math.Clamp(FirstSampleAt(next.Clock) - rendered, 1, count);
            chip.Render(samples[..count]);
            rendered += count;
            samples = samples[count..];
        }
    }

    private static long Clock(long sample) => sample * Ym2203.ClockRate / SampleRate;

    private static long FirstSampleAt(long clock) => (clock * SampleRate + Ym2203.ClockRate - 1) / Ym2203.ClockRate;
}
