using System.Text.Json.Serialization;

namespace OpenSosaria.Data;

public enum Ultima1IigsMusicEventKind { NoteOff, NoteOn, Control, Restart }

/// <summary>The nine Vitesse songs, numbered as in the program's song table (iigs-audio.md, songs).</summary>
public enum Ultima1IigsSong { Title, Ending, Outdoors, Castles, Towns, Dungeons, Space, SpaceBattle, Chamber }

/// <summary>One sequence event at its heartbeat tick (60 per second) from the start of the song.</summary>
public readonly record struct Ultima1IigsMusicEvent(long Tick, Ultima1IigsMusicEventKind Kind, int Channel, int Note,
    int Value);

/// <summary>One oscillator of a wavelist: a wave in sound RAM, its volume and its tuning (MIDI Synth wavelist).</summary>
public sealed record Ultima1IigsWave(int Address, int SizeCode, int Volume, int Octave, int Semitone, int Fine)
{
    public const int NormalOctave = 3;

    [JsonIgnore]
    public int Size => 256 << SizeCode;

    /// <summary>The tuning offset in 1/64 semitones. Only the even part of the fine value counts.</summary>
    [JsonIgnore]
    public int PitchOffset => (Octave - NormalOctave) * 12 * 64 + Semitone * 64 + (Fine & 0x3e);
}

/// <summary>A wavelist: the note range's top key, the oscillator configuration, channel bits, detune and two oscillators.</summary>
public sealed record Ultima1IigsKey(int TopKey, int Config, int Channel, int Detune, Ultima1IigsWave A, Ultima1IigsWave B);

/// <summary>
/// A generator's envelope record: levels 0–127 and rates 0–31 for attack, decay 1, decay 2, sustain (with the decay 3
/// rate), release 1 and release 2, the release 3 rate, and the decay gain, velocity gain and pitch bend range.
/// </summary>
public sealed record Ultima1IigsEnvelope(int AttackLevel, int AttackRate, int Decay1Level, int Decay1Rate,
    int Decay2Level, int Decay2Rate, int SustainLevel, int Decay3Rate, int Release1Level, int Release1Rate,
    int Release2Level, int Release2Rate, int Release3Rate, int DecayGain, int VelocityGain, int PitchBendRange);

public sealed record Ultima1IigsGenerator(Ultima1IigsEnvelope Envelope, IReadOnlyList<Ultima1IigsKey> Keys);

public sealed record Ultima1IigsInstrument(int Number, Ultima1IigsGenerator First, Ultima1IigsGenerator Second)
{
    public const int WavelistCount = 8;

    /// <summary>
    /// The wavelist that plays a note: the first of generator 1's first seven whose top key is at or above it, else
    /// the eighth. Generator 2 uses the same wavelist number.
    /// </summary>
    public int KeyIndexFor(int note)
    {
        for (var i = 0; i < WavelistCount - 1; i++)
            if (First.Keys[i].TopKey >= note)
                return i;
        return WavelistCount - 1;
    }
}

public sealed record Ultima1IigsMusic(IReadOnlyList<Ultima1IigsMusicEvent> Events, ReadOnlyMemory<byte> Waves,
    IReadOnlyList<Ultima1IigsInstrument> Instruments)
{
    public const int TicksPerSecond = 60;
    private const int StatusMask = 0xf0;
    private const int ChannelMask = 0x0f;
    private const int RestartStatus = 0x00;
    private const int NoteOffStatus = 0x80;
    private const int NoteOnStatus = 0x90;
    private const int ControlStatus = 0xb0;

    /// <summary>The length of one pass in ticks, up to and including the restart event.</summary>
    public long Length => Events.Count == 0 ? 0 : Events[^1].Tick;

    /// <summary>
    /// Parses the Vitesse sequence: a status byte and its data, then a delay byte. A zero delay runs the next
    /// event in the same tick. Status 0 restarts the song. Other statuses carry no data and are skipped.
    /// </summary>
    public static IReadOnlyList<Ultima1IigsMusicEvent> ParseSequence(ReadOnlySpan<byte> sequence)
    {
        var events = new List<Ultima1IigsMusicEvent>();
        long tick = 0;
        var i = 0;
        while (i < sequence.Length)
        {
            var status = sequence[i];
            var channel = status & ChannelMask;
            switch (status & StatusMask)
            {
                case RestartStatus:
                    events.Add(new(tick, Ultima1IigsMusicEventKind.Restart, 0, 0, 0));
                    return events;
                case NoteOffStatus:
                    Require(sequence, i, 2);
                    events.Add(new(tick, Ultima1IigsMusicEventKind.NoteOff, channel, sequence[i + 1], 0));
                    i += 2;
                    break;
                case NoteOnStatus:
                    Require(sequence, i, 3);
                    events.Add(new(tick, Ultima1IigsMusicEventKind.NoteOn, channel, sequence[i + 1], sequence[i + 2]));
                    i += 3;
                    break;
                case ControlStatus:
                    Require(sequence, i, 3);
                    events.Add(new(tick, Ultima1IigsMusicEventKind.Control, channel, sequence[i + 1], sequence[i + 2]));
                    i += 3;
                    break;
                default:
                    i++;
                    break;
            }
            if (i >= sequence.Length)
                throw new InvalidDataException("Vitesse sequence ends without a delay.");
            tick += sequence[i++];
        }
        throw new InvalidDataException("Vitesse sequence has no restart.");

        static void Require(ReadOnlySpan<byte> sequence, int i, int length)
        {
            if (sequence.Length - i < length)
                throw new InvalidDataException("Truncated Vitesse sequence event.");
        }
    }
}
