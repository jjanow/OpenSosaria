using System.Buffers.Binary;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima4AmigaAudio;

namespace OpenSosaria.Importer;

/// <summary>
/// Decodes the music and effects of Origin's 1988 Amiga edition. The addresses are those of <see cref="AmigaProgram"/>.
/// See docs/re/ultima4/amiga-audio.md.
/// </summary>
internal static class Ultima4AmigaSounds
{
    private const string SoundFile = "SNDS.BIN";
    /// <summary>The files on the disk that <see cref="Decode"/> needs, without their folder.</summary>
    internal static readonly string[] FileNames = [SoundFile, .. SetLetters.Select(ScoreFile)];

    // Where the program keeps its tables.
    private const int PeriodsAddress = 0x5812E, EffectsAddress = 0x5860A;
    private static readonly Dictionary<char, int> restAddresses = new()
    {
        [Castle] = 0x5810E, [Dungeon] = 0x58113, [Towne] = 0x58118, [Britannia] = 0x5811D, [Audience] = 0x58122
    };
    /// <summary>The title's program has these in its code.</summary>
    private static readonly Ultima4AmigaSong[] titleSongs =
    [
        new(Britannia, 1), new(Britannia, 2), new(Britannia, 2), new(Britannia, 3), new(Britannia, 4),
        new(Towne, 1), new(Towne, 4), new(Towne, 4), new(Castle, 1), new(Castle, 2)
    ];

    // An effect's sample is its length, a rate that the program does not use, and that many signed bytes.
    private const int SampleHeader = 6, UsualPeriod = 358;
    private static readonly Dictionary<int, int> otherPeriods = new() { [10] = 150, [15] = 124, [24] = 716 };

    /// <summary>
    /// The place in the sound file of the wave for each octave, and how many of its first bytes are not lost under the
    /// header of the next one. The last is whole.
    /// </summary>
    private static readonly (int Offset, int Intact)[] waves =
        [(0xAAE4, 208), (0xABE4, 80), (0xAC64, 16), (0xACA4, 0), (0xACC4, 0), (0xACD4, 8)];

    private static string ScoreFile(char letter) => $"MUS{letter}.BIN";

    /// <param name="program">AVATAR.</param>
    /// <param name="files">The files of <see cref="FileNames"/> by name.</param>
    internal static Ultima4AmigaAudio Decode(AmigaProgram program, IReadOnlyDictionary<string, byte[]> files)
    {
        var sounds = files[SoundFile];
        var offsets = program.Words(EffectsAddress, EffectCount);
        int[] distinct = [.. offsets.Distinct().Order()];
        var audio = new Ultima4AmigaAudio(SetLetters.ToDictionary(letter => letter, DecodeSet),
            program.Words(PeriodsAddress, NotesPerOctave), RestoreWaves(sounds), [.. distinct.Select(offset => DecodeSample(sounds, offset))],
            [.. offsets.Select((offset, number) => new Ultima4AmigaEffect(Array.IndexOf(distinct, offset),
                otherPeriods.GetValueOrDefault(number, UsualPeriod)))], titleSongs);
        audio.Validate();
        return audio;

        Ultima4AmigaSongSet DecodeSet(char letter) => files[ScoreFile(letter)] is { Length: > 0 } score
            ? new(score, program.At(restAddresses[letter], score[0]).ToArray())
            : throw new InvalidDataException($"The Amiga file {ScoreFile(letter)} is empty.");
    }

    private static byte[] DecodeSample(byte[] sounds, int offset)
    {
        var length = offset + SampleHeader <= sounds.Length ? BinaryPrimitives.ReadInt32BigEndian(sounds.AsSpan(offset)) & ~1 : 0;
        if (length <= 0 || length > sounds.Length - offset - SampleHeader)
            throw new InvalidDataException("An Amiga sample has an invalid length.");
        return sounds[(offset + SampleHeader)..(offset + SampleHeader + length)];
    }

    /// <summary>
    /// The waves, whose ends were overwritten when the file was made. Each is the longest one thinned out, so the shortest,
    /// which is whole, still has two of its lost bytes. Straight lines join those.
    /// </summary>
    internal static byte[][] RestoreWaves(byte[] sounds)
    {
        var (shortest, shortestLength) = (waves[^1].Offset, LongestWave >> WaveCount - 1);
        if (sounds.Length < shortest + shortestLength)
            throw new InvalidDataException($"The Amiga file {SoundFile} is too short.");
        const int thinning = 1 << WaveCount - 1;
        var longest = new byte[LongestWave];
        var known = waves[0].Intact;
        sounds.AsSpan(waves[0].Offset, known).CopyTo(longest);
        for (var place = known - 1; place < LongestWave - 1;)
        {
            var next = (place / thinning + 1) * thinning - 1;
            if (next <= place)
                next += thinning;
            var (from, to) = ((sbyte)longest[place], (sbyte)sounds[shortest + next / thinning]);
            for (var at = place + 1; at <= next; at++)
                longest[at] = (byte)(sbyte)Math.Round(from + (double)(to - from) * (at - place) / (next - place));
            place = next;
        }
        byte[][] restored = [.. Enumerable.Range(0, WaveCount).Select(octave =>
            Enumerable.Range(1, LongestWave >> octave).Select(index => longest[(index << octave) - 1]).ToArray())];
        for (var octave = 0; octave < WaveCount; octave++)
            if (!restored[octave].AsSpan(0, waves[octave].Intact).SequenceEqual(sounds.AsSpan(waves[octave].Offset, waves[octave].Intact)))
                throw new InvalidDataException("The waves of the Amiga music are not those of Origin's 1988 edition.");
        return restored;
    }
}
