using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Audio;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The PC-9801 edition's sound: songs from the synthesizer, and buzzer effects over them. A worker thread renders the
/// songs ahead of time, so the game thread only hands finished buffers to the audio device. Effects have a voice of
/// their own because the original's buzzer never touches the music. Without an audio device everything is silent.
/// </summary>
internal sealed class Ultima2Pc98Audio : IDisposable
{
    internal const int SampleRate = Ultima2Pc98MusicPlayer.SampleRate;
    /// <summary>One music buffer. The queue rides out a slow frame, such as the one that draws a new map.</summary>
    private const int MusicBufferSamples = SampleRate / 50;
    private const int QueuedMusicBuffers = 8;
    private const int SpareMusicBuffers = 6;
    // The channels fall silent within 45 ms of a stop. After this much nothing needs rendering.
    private const int StopTailSamples = SampleRate / 5;
    // The first piece of a run of effects waits this long, so that later pieces arrive before it has been played.
    private static readonly TimeSpan StreamLead = TimeSpan.FromMilliseconds(25);
    private const int StreamBufferLimit = 24;

    private static readonly ConcurrentDictionary<Ultima2Pc98Effect, byte[]> EffectPcm = new();

    private readonly object gate = new();
    private readonly ConcurrentQueue<(byte[] Data, int Request)> ready = new();
    private readonly ConcurrentBag<byte[]> free = [];
    private readonly AutoResetEvent work = new(false);
    private readonly SoundShortener shortener = new();
    private readonly Ultima2Pc98MusicPlayer? player;
    private readonly Thread? worker;
    private readonly Queue<int> songs = new();
    private int request;
    private volatile bool disposed;
    private bool unavailable;
    private DynamicSoundEffectInstance? music;
    private DynamicSoundEffectInstance? effects;

    internal Ultima2Pc98Audio(Ultima2Pc98Music? score)
    {
        if (score is null)
            return;
        player = new(score);
        for (var index = 0; index < QueuedMusicBuffers + SpareMusicBuffers; index++)
            free.Add(new byte[MusicBufferSamples * sizeof(short)]);
        worker = new Thread(RenderMusic) { IsBackground = true, Name = "PC-9801 music" };
        worker.Start();
    }

    /// <summary>The song last asked for, or 0.</summary>
    internal int Song { get; private set; }

    /// <summary>Starts a song from its beginning, after the original's third of a second of silence.</summary>
    internal void StartSong(int song) => Request(song);

    internal void StopSong()
    {
        if (Song != 0)
            Request(0);
    }

    private void Request(int song)
    {
        Song = song;
        if (player is null || unavailable)
            return;
        lock (gate)
        {
            songs.Enqueue(0);
            if (song != 0)
                songs.Enqueue(song);
            request++;
        }
        // What was rendered ahead belongs to the old song.
        music?.Stop();
        work.Set();
    }

    /// <summary>Hands rendered music to the device. Call once per frame.</summary>
    internal void Update()
    {
        if (unavailable || player is null)
            return;
        try
        {
            var current = Volatile.Read(ref request);
            var submitted = false;
            while ((music?.PendingBufferCount ?? 0) < QueuedMusicBuffers && ready.TryDequeue(out var buffer))
            {
                if (buffer.Request == current)
                {
                    music ??= new(SampleRate, AudioChannels.Mono);
                    music.SubmitBuffer(buffer.Data);
                    submitted = true;
                }
                free.Add(buffer.Data); // The device has copied it.
                work.Set();
            }
            if (submitted && music!.State != SoundState.Playing)
                music.Play();
        }
        catch (NoAudioHardwareException)
        {
            GoSilent();
        }
    }

    private void RenderMusic()
    {
        foreach (var effect in Enum.GetValues<Ultima2Pc98Effect>())
            Pcm(effect);
        var tail = 0;
        while (!disposed)
        {
            if (player!.CurrentSong == 0 && tail <= 0 && !Pending() || free.IsEmpty)
            {
                work.WaitOne();
                continue;
            }
            int serial;
            lock (gate)
            {
                while (songs.TryDequeue(out var song))
                {
                    if (song == 0)
                        player.Stop();
                    else
                        player.Start(song);
                    tail = StopTailSamples;
                }
                serial = request;
            }
            if (!free.TryTake(out var data))
                continue;
            player.Render(MemoryMarshal.Cast<byte, short>(data.AsSpan()));
            tail -= MusicBufferSamples;
            ready.Enqueue((data, serial));
        }

        bool Pending()
        {
            lock (gate)
                return songs.Count != 0;
        }
    }

    internal static byte[] Pcm(Ultima2Pc98Effect effect) => EffectPcm.GetOrAdd(effect, static effect =>
    {
        var pcm = Ultima2Pc98Effects.Render(effect);
        EndAtRest(pcm);
        return pcm;
    });

    /// <summary>The device holds the last sample of a voice that runs dry, so every buffer must end at rest.</summary>
    private static void EndAtRest(byte[] pcm) => pcm.AsSpan(Math.Max(0, pcm.Length - sizeof(short))).Clear();

    /// <summary>Plays a turn's effects, each step padded to its full length.</summary>
    internal void Play(IReadOnlyList<Ultima2Pc98TurnStep> steps, int pace = 1)
    {
        if (steps.Any(step => step.Sounds.Count != 0))
            Submit(Mix(steps), stream: false, pace);
    }

    internal void Play(Ultima2Pc98Effect effect, int pace = 1) => Submit(Pcm(effect), stream: false, pace);

    /// <summary>The engine sounds of one move of the stars: one for each star that left, then the poll's own.</summary>
    internal void PlayStars(IReadOnlyList<double> departures, TimeSpan length, bool stream, int pace = 1) =>
        Submit(MixStars(departures, length), stream, pace);

    /// <param name="pace">How many times as fast the game goes on meanwhile. What it stands still for is as much shorter.</param>
    private void Submit(byte[] pcm, bool stream, int pace)
    {
        if (unavailable || pcm.Length == 0)
            return;
        try
        {
            effects ??= new(SampleRate, AudioChannels.Mono);
            if (stream && effects.PendingBufferCount >= StreamBufferLimit)
                return;
            if (stream && effects.PendingBufferCount == 0)
                effects.SubmitBuffer(new byte[Samples(StreamLead) * sizeof(short)]);
            pcm = shortener.Shorten(pcm, pace, effects.PendingBufferCount > 0);
            if (pcm.Length == 0)
                return;
            effects.SubmitBuffer(pcm);
            if (effects.State != SoundState.Playing)
                effects.Play();
        }
        catch (NoAudioHardwareException)
        {
            GoSilent();
        }
    }

    internal static byte[] Mix(IReadOnlyList<Ultima2Pc98TurnStep> steps)
    {
        // Positions come from the running total, so rounding never adds up.
        var pcm = new byte[Samples(steps.Aggregate(TimeSpan.Zero, (sum, step) => sum + step.Duration)) * sizeof(short)];
        var start = TimeSpan.Zero;
        foreach (var step in steps)
        {
            var at = start;
            foreach (var sound in step.Sounds)
            for (var repeat = 0; repeat < sound.Repeats; repeat++)
            {
                Copy(Pcm(sound.Effect), pcm, at);
                at += Ultima2Pc98Effects.Duration(sound.Effect) + sound.Wait * Ultima2Pc98Effects.WaitCount;
            }
            start += step.Duration;
        }
        EndAtRest(pcm);
        return pcm;
    }

    internal static byte[] MixStars(IReadOnlyList<double> departures, TimeSpan length)
    {
        var pcm = new byte[Samples(length) * sizeof(short)];
        var engine = Pcm(Ultima2Pc98Effect.Engine);
        var span = length - Ultima2Pc98Effects.Duration(Ultima2Pc98Effect.Engine);
        if (span < TimeSpan.Zero)
            span = TimeSpan.Zero;
        foreach (var departure in departures)
            Copy(engine, pcm, span * departure);
        Copy(engine, pcm, span);
        EndAtRest(pcm);
        return pcm;
    }

    private static void Copy(byte[] source, byte[] target, TimeSpan at)
    {
        var offset = Math.Min(target.Length, Samples(at) * sizeof(short));
        source.AsSpan(0, Math.Min(source.Length, target.Length - offset)).CopyTo(target.AsSpan(offset));
    }

    private static int Samples(TimeSpan time) => (int)Math.Round(time.TotalSeconds * SampleRate);

    internal void StopEffects() => effects?.Stop();

    private void GoSilent()
    {
        unavailable = true;
        StopWorker();
    }

    private void StopWorker()
    {
        disposed = true;
        work.Set();
        worker?.Join();
    }

    public void Dispose()
    {
        StopWorker();
        music?.Dispose();
        effects?.Dispose();
        work.Dispose();
    }
}
