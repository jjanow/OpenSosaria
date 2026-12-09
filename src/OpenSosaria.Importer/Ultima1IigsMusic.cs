using OpenSosaria.Data;
using static System.Buffers.Binary.BinaryPrimitives;

namespace OpenSosaria.Importer;

/// <summary>Decodes the Vitesse songs and the MIDI Synth instruments they load (iigs-audio.md, music).</summary>
internal static class Ultima1IigsMusic
{
    private const ushort ArtType = 1;

    // The program's song table (data fork offset b7f6) pairs each song's sequence with an instrument list. The table
    // lives in the data fork, which the importer does not read, so its contents are named here.
    private static readonly (uint Resource, int Number)[] FullBand = [(0x27, 2), (0x2d, 3), (0x2c, 6)];
    private static readonly (uint Resource, int Number)[] CastleBand = [(0x27, 0)];
    private static readonly (uint Resource, int Number)[] TownBand = [(0x27, 2), (0x27, 9)];
    private static readonly (uint Resource, int Number)[] DungeonBand = [(0x26, 2)];

    internal static readonly IReadOnlyList<(Ultima1IigsSong Song, uint Sequence, (uint Resource, int Number)[] Band)> Songs =
    [
        (Ultima1IigsSong.Title, 0x2a, FullBand),
        (Ultima1IigsSong.Ending, 0x31, FullBand),
        (Ultima1IigsSong.Outdoors, 0x29, FullBand),
        (Ultima1IigsSong.Castles, 0x28, CastleBand),
        (Ultima1IigsSong.Towns, 0x2b, TownBand),
        (Ultima1IigsSong.Dungeons, 0x25, DungeonBand),
        (Ultima1IigsSong.Space, 0x2f, FullBand),
        (Ultima1IigsSong.SpaceBattle, 0x2e, FullBand),
        (Ultima1IigsSong.Chamber, 0x30, FullBand)
    ];

    private const int DocRamLength = 0x10000;
    private const int InstrumentRecordLength = 0x120;
    private const int GeneratorLength = 0x90;
    private const int EnvelopeLength = 0x10;
    private const int WavelistLength = 0x10;
    private const int WavelistCount = 8;
    private const int OscillatorOffset = 4;
    private const int OscillatorLength = 6;
    private const int WaveRecordLength = 6;
    private const int MaximumSizeCode = 7;

    internal sealed record Song(Ultima1IigsSong Id, byte[] Sequence, string Band, byte[] DocRam,
        Ultima1IigsInstrument[] Instruments);

    internal static Song[] DecodeSongs(Apple2GsResourceFork fork) => Songs.Select(entry =>
    {
        var sequence = Ultima1IigsGraphics.Unpack(fork.Read(ArtType, entry.Sequence).Span);
        var ram = new byte[DocRamLength];
        var instruments = entry.Band.Select(item =>
            ReadInstrument(Ultima1IigsGraphics.Unpack(fork.Read(ArtType, item.Resource).Span), item.Number, ram))
            .ToArray();
        var band = string.Join('-', entry.Band.Select(item => $"{item.Resource:x2}{item.Number:x}"));
        return new Song(entry.Song, sequence, band, ram, instruments);
    }).ToArray();

    /// <summary>Reads a MIDI Synth instrument record and copies its wave blocks into sound RAM.</summary>
    internal static Ultima1IigsInstrument ReadInstrument(byte[] resource, int number, byte[] ram)
    {
        if (resource.Length < InstrumentRecordLength + 2)
            throw new InvalidDataException("Truncated Vitesse instrument.");

        var instrument = new Ultima1IigsInstrument(number, ReadGenerator(resource.AsSpan(0, GeneratorLength)),
            ReadGenerator(resource.AsSpan(GeneratorLength, GeneratorLength)));

        int count = ReadUInt16LittleEndian(resource.AsSpan(InstrumentRecordLength));
        var table = InstrumentRecordLength + 2;
        if (table + count * WaveRecordLength > resource.Length)
            throw new InvalidDataException("Truncated Vitesse wave table.");
        for (var i = 0; i < count; i++)
        {
            var record = resource.AsSpan(table + i * WaveRecordLength);
            int source = ReadUInt16LittleEndian(record), target = ReadUInt16LittleEndian(record[2..]),
                length = ReadUInt16LittleEndian(record[4..]);
            if (source + length > resource.Length || target + length > ram.Length)
                throw new InvalidDataException("Invalid Vitesse wave block.");
            resource.AsSpan(source, length).CopyTo(ram.AsSpan(target));
        }
        return instrument;
    }

    private static Ultima1IigsGenerator ReadGenerator(ReadOnlySpan<byte> g)
    {
        var envelope = new Ultima1IigsEnvelope(Level(g[0]), Rate(g[1]), Level(g[2]), Rate(g[3]), Level(g[4]),
            Rate(g[5]), Level(g[6]), Rate(g[7]), Level(g[8]), Rate(g[9]), Level(g[10]), Rate(g[11]), Rate(g[12]),
            Range(g[13], 9), Range(g[14], 10), Range(g[15], 12));
        var keys = new Ultima1IigsKey[WavelistCount];
        for (var i = 0; i < WavelistCount; i++)
        {
            var w = g.Slice(EnvelopeLength + i * WavelistLength, WavelistLength);
            keys[i] = new(Range(w[0], 127), Range(w[1], 5), Range(w[2], 7), Range(w[3], 63),
                Oscillator(w.Slice(OscillatorOffset, OscillatorLength)),
                Oscillator(w.Slice(OscillatorOffset + OscillatorLength, OscillatorLength)));
        }
        return new(envelope, keys);

        static Ultima1IigsWave Oscillator(ReadOnlySpan<byte> d) =>
            new(d[0] << 8, Range(d[1], MaximumSizeCode), Level(d[2]), Range(d[3], 6), Range(d[4], 11), Range(d[5], 63));
        static int Level(byte value) => Range(value, 127);
        static int Rate(byte value) => Range(value, 31);
        static int Range(byte value, int maximum) => value <= maximum ? value
            : throw new InvalidDataException("Vitesse instrument value out of range.");
    }
}
