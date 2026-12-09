using static System.Buffers.Binary.BinaryPrimitives;

namespace OpenSosaria.Importer;

/// <summary>Decodes the Vitesse title song and the MIDI Synth instruments it loads (iigs-audio.md, title music).</summary>
internal static class Ultima1IigsMusic
{
    private const ushort ArtType = 1;

    // Song 0 in the program's song table (data fork offset b7f6) pairs sequence 2a with instrument list b81a.
    private const uint TitleSequence = 0x2a;
    private static readonly (uint Resource, int Number)[] TitleInstruments = [(0x27, 2), (0x2d, 3), (0x2c, 6)];

    private const int DocRamLength = 0x10000;
    private const int InstrumentRecordLength = 0x120;
    private const int GeneratorHeaderLength = 0x10;
    private const int GeneratorLength = 0x90;
    private const int KeyEntryLength = 16;
    private const int KeyHeaderLength = 4;
    private const int WaveDescriptorLength = 6;
    private const int WavesPerKey = 2;
    private const int HighestTopKey = 0x7f;
    private const int WaveRecordLength = 6;
    private const int BaseTableBytes = 256;
    private const int MaximumSizeCode = 7;

    internal sealed record Wave(int Address, int Size, int Volume, int Mode, int Semitones, int Sixtieths);
    internal sealed record Key(int TopKey, Wave[] Waves);
    internal sealed record Instrument(int Number, Key[] Keys);
    internal sealed record Song(byte[] Sequence, byte[] DocRam, Instrument[] Instruments);

    internal static Song DecodeTitle(Apple2GsResourceFork fork)
    {
        var sequence = Ultima1IigsGraphics.Unpack(fork.Read(ArtType, TitleSequence).Span);
        var ram = new byte[DocRamLength];
        var instruments = TitleInstruments.Select(entry =>
            ReadInstrument(Ultima1IigsGraphics.Unpack(fork.Read(ArtType, entry.Resource).Span), entry.Number, ram))
            .ToArray();
        return new(sequence, ram, instruments);
    }

    internal static Instrument ReadInstrument(byte[] resource, int number, byte[] ram)
    {
        if (resource.Length < InstrumentRecordLength + 2)
            throw new InvalidDataException("Truncated Vitesse instrument.");

        // The first generator's key list; the second generator is not yet used [?].
        var keys = new List<Key>();
        for (var offset = GeneratorHeaderLength; offset + KeyEntryLength <= GeneratorLength; offset += KeyEntryLength)
        {
            var topKey = resource[offset];
            var waves = new Wave[WavesPerKey];
            for (var w = 0; w < WavesPerKey; w++)
            {
                var d = resource.AsSpan(offset + KeyHeaderLength + w * WaveDescriptorLength, WaveDescriptorLength);
                if (d[1] > MaximumSizeCode)
                    throw new InvalidDataException("Invalid Vitesse wave size.");
                waves[w] = new(d[0] << 8, BaseTableBytes << d[1], d[2], d[3], d[4], d[5]);
            }
            keys.Add(new(topKey, waves));
            if (topKey >= HighestTopKey)
                break;
        }
        if (keys.Count == 0 || keys[^1].TopKey < HighestTopKey)
            throw new InvalidDataException("Vitesse instrument key list has no final entry.");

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
        return new(number, keys.ToArray());
    }
}
