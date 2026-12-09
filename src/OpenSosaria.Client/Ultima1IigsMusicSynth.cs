using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// A simple software rendering of a Vitesse song: each note loops its key range's first wave from the imported
/// sound RAM at the note's pitch. See iigs-audio.md (title music) for what is simplified.
/// </summary>
internal static class Ultima1IigsMusicSynth
{
    internal const int SampleRate = 22050;

    // Sample rate that plays a wave with no relative pitch at A4. [?] Calibrated so the title song's
    // tables sound in tune, as they do in the emulator capture; the original's formula is not decoded.
    private const double ReferenceRate = 440 * 127.81;
    private const int ReferenceNote = 69;
    private const double ReleaseSeconds = 0.05;
    private const double MixGain = 0.35;
    private const int SilentSample = 128;

    private sealed class Voice(int channel, int note, Ultima1IigsWave wave, double gain, double step)
    {
        internal int Channel { get; } = channel;
        internal int Note { get; } = note;
        internal Ultima1IigsWave Wave { get; } = wave;
        internal double Gain { get; } = gain;
        internal double Step { get; } = step;
        internal double Position { get; set; }
        internal int Release { get; set; } = -1;
    }

    /// <summary>Renders one pass of the song as signed 16-bit mono PCM at <see cref="SampleRate"/>.</summary>
    internal static byte[] Render(Ultima1IigsMusic music)
    {
        var instruments = music.Instruments.ToDictionary(instrument => instrument.Number);
        var waves = music.Waves.Span;
        var total = (int)(music.Length * SampleRate / Ultima1IigsMusic.TicksPerSecond);
        var pcm = new byte[total * sizeof(short)];
        var releaseSamples = (int)(ReleaseSeconds * SampleRate);
        var voices = new List<Voice>();
        var next = 0;
        for (var sample = 0; sample < total; sample++)
        {
            var tick = (long)sample * Ultima1IigsMusic.TicksPerSecond / SampleRate;
            while (next < music.Events.Count && music.Events[next].Tick <= tick)
            {
                var e = music.Events[next++];
                if (e.Kind == Ultima1IigsMusicEventKind.NoteOff ||
                    e.Kind == Ultima1IigsMusicEventKind.NoteOn && e.Value == 0)
                {
                    foreach (var voice in voices.Where(v => v.Channel == e.Channel && v.Note == e.Note && v.Release < 0))
                        voice.Release = 0;
                }
                else if (e.Kind == Ultima1IigsMusicEventKind.NoteOn && instruments.TryGetValue(e.Channel, out var instrument))
                {
                    var wave = instrument.KeyFor(e.Note).Waves[0];
                    var rate = ReferenceRate * Math.Pow(2, (e.Note - ReferenceNote + wave.RelativePitch) / 12);
                    voices.Add(new(e.Channel, e.Note, wave, wave.Volume / 127.0 * e.Value / 127.0, rate / SampleRate));
                }
            }

            double mix = 0;
            foreach (var voice in voices)
            {
                var index = (int)voice.Position;
                var fraction = voice.Position - index;
                var first = waves[voice.Wave.Address + index % voice.Wave.Size] - SilentSample;
                var second = waves[voice.Wave.Address + (index + 1) % voice.Wave.Size] - SilentSample;
                var envelope = voice.Release < 0 ? 1 : 1 - (double)voice.Release / releaseSamples;
                mix += (first + (second - first) * fraction) * voice.Gain * envelope;
                voice.Position = (voice.Position + voice.Step) % voice.Wave.Size;
                if (voice.Release >= 0)
                    voice.Release++;
            }
            voices.RemoveAll(voice => voice.Release >= releaseSamples);
            var value = Math.Clamp(mix * 256 * MixGain, short.MinValue, short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(sample * sizeof(short)), (short)value);
        }
        return pcm;
    }
}
