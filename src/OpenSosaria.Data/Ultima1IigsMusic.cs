namespace OpenSosaria.Data;

public enum Ultima1IigsMusicEventKind { NoteOff, NoteOn, Control, Restart }

/// <summary>One sequence event at its heartbeat tick (60 per second) from the start of the song.</summary>
public readonly record struct Ultima1IigsMusicEvent(long Tick, Ultima1IigsMusicEventKind Kind, int Channel, int Note,
    int Value);

/// <summary>One of a key range's two oscillators: a looped table in sound RAM and its tuning.</summary>
public sealed record Ultima1IigsWave(int Address, int Size, int Volume, int Mode, int Semitones, int Sixtieths)
{
    /// <summary>The pitch offset in semitones. [?] The sixtieths unit is inferred from the waves' tuning.</summary>
    public double RelativePitch => Semitones + Sixtieths / 60.0;
}

public sealed record Ultima1IigsKey(int TopKey, IReadOnlyList<Ultima1IigsWave> Waves);

public sealed record Ultima1IigsInstrument(int Number, IReadOnlyList<Ultima1IigsKey> Keys)
{
    /// <summary>The key range that plays a MIDI note: the first whose top key is at or above it.</summary>
    public Ultima1IigsKey KeyFor(int note) => Keys.FirstOrDefault(key => note <= key.TopKey) ?? Keys[^1];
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
