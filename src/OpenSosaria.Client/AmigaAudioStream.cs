using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Audio;

namespace OpenSosaria.Client;

/// <summary>Sends the Amiga's sound to the audio device, a sixtieth of a second at a time. Without a device there is silence.</summary>
/// <param name="render">Fills pairs of left and right samples.</param>
internal sealed class AmigaAudioStream(AmigaAudioStream.Renderer render) : IDisposable
{
    internal delegate void Renderer(Span<short> output);

    internal const int FramesPerSecond = 60;
    private const int QueuedBuffers = 4;
    private readonly byte[] buffer = new byte[Ultima3AmigaPaula.SampleRate / FramesPerSecond * 2 * sizeof(short)];
    private DynamicSoundEffectInstance? stream;
    private bool unavailable;

    internal bool Muted { get; set; }

    /// <summary>Keeps the audio device supplied. Call it once a frame.</summary>
    internal void Update()
    {
        try
        {
            if (!unavailable)
                stream ??= new(Ultima3AmigaPaula.SampleRate, AudioChannels.Stereo);
            while (!unavailable && stream!.PendingBufferCount < QueuedBuffers)
            {
                render(MemoryMarshal.Cast<byte, short>(buffer.AsSpan()));
                if (Muted)
                    buffer.AsSpan().Clear();
                stream.SubmitBuffer(buffer);
            }
            if (!unavailable && stream!.State != SoundState.Playing)
                stream.Play();
        }
        catch (NoAudioHardwareException)
        {
            unavailable = true;
        }
    }

    internal void Stop() => stream?.Stop();

    public void Dispose() => stream?.Dispose();
}
