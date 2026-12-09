using Microsoft.Xna.Framework.Audio;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Streams the Vitesse song for the current screen (iigs-audio.md, OpenSosaria playback).</summary>
internal sealed partial class Ultima1Game
{
    private const int IigsMusicBufferSamples = Ultima1IigsMusicSynth.SampleRate / 10;
    private const int IigsMusicQueuedBuffers = 3;
    private readonly Ultima1IigsMusicSelector iigsMusicSelector = new();
    private readonly Dictionary<Ultima1IigsSong, Ultima1IigsMusic?> iigsSongs = [];
    private readonly short[] iigsMusicSamples = new short[IigsMusicBufferSamples];
    private DynamicSoundEffectInstance? iigsMusicPlayback;
    private Ultima1IigsMusicSynth? iigsMusicSynth;
    private Ultima1IigsSong? iigsMusicSong;
    private bool iigsMusicUnavailable;

    /// <summary>Reads a Vitesse song from the presentation pack, or null when the pack lacks it.</summary>
    internal Func<Ultima1IigsSong, Ultima1IigsMusic?>? IigsMusic { get; init; }

    private void UpdateIigsMusic()
    {
        if (IigsMusic is null || iigsMusicUnavailable)
            return;
        try
        {
            var song = iigsMusicSelector.Select(surface?.Session, startup.Stage < Ultima1StartupStage.Menu);
            if (song != iigsMusicSong)
                StartIigsSong(song);
            if (iigsMusicPlayback is null || iigsMusicSynth is null)
                return;
            while (iigsMusicPlayback.PendingBufferCount < IigsMusicQueuedBuffers)
            {
                iigsMusicSynth.Render(iigsMusicSamples);
                var bytes = new byte[iigsMusicSamples.Length * sizeof(short)];
                Buffer.BlockCopy(iigsMusicSamples, 0, bytes, 0, bytes.Length);
                iigsMusicPlayback.SubmitBuffer(bytes);
            }
            if (iigsMusicPlayback.State != SoundState.Playing)
                iigsMusicPlayback.Play();
        }
        catch (NoAudioHardwareException)
        {
            iigsMusicUnavailable = true;
        }
    }

    // A new song stops the old one's notes and starts the new sequence from its beginning.
    private void StartIigsSong(Ultima1IigsSong? song)
    {
        iigsMusicSong = song;
        iigsMusicPlayback?.Stop();
        iigsMusicPlayback?.Dispose();
        iigsMusicPlayback = null;
        iigsMusicSynth = null;
        if (song is not { } id)
            return;
        if (!iigsSongs.TryGetValue(id, out var music))
        {
            music = IigsMusic!(id);
            iigsSongs.Add(id, music);
        }
        if (music is null)
            return;
        iigsMusicSynth = new Ultima1IigsMusicSynth(music);
        iigsMusicPlayback = new DynamicSoundEffectInstance(Ultima1IigsMusicSynth.SampleRate, AudioChannels.Mono);
    }

    private void DisposeIigsMusic()
    {
        iigsMusicPlayback?.Stop();
        iigsMusicPlayback?.Dispose();
    }
}
