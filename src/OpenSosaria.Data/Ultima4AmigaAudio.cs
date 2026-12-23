namespace OpenSosaria.Data;

/// <summary>An effect: the number of its sample and the period it plays with.</summary>
public sealed record Ultima4AmigaEffect(int Sample, int Period);

/// <summary>A set of songs.</summary>
/// <param name="Score">The songs in the form the program's player reads. See docs/re/ultima4/amiga-audio.md.</param>
/// <param name="Rests">Frames between two steps of the player, by the song's number from 0.</param>
public sealed record Ultima4AmigaSongSet(byte[] Score, byte[] Rests);

/// <summary>A song by the letter of its set and its number from 1.</summary>
public sealed record Ultima4AmigaSong(char Set, int Number);

/// <summary>Music and effects of the 1988 Amiga edition.</summary>
/// <param name="Sets">The song sets by letter.</param>
/// <param name="Periods">The periods of the twelve notes.</param>
/// <param name="Waves">A wave for each octave, from the lowest: 256 signed bytes down to 8. Higher octaves use the last.</param>
/// <param name="Samples">Signed eight-bit sounds.</param>
/// <param name="Effects">The program's 25 effects by number.</param>
/// <param name="TitleSongs">What the title plays, one after another.</param>
public sealed record Ultima4AmigaAudio(Dictionary<char, Ultima4AmigaSongSet> Sets, int[] Periods, byte[][] Waves,
    byte[][] Samples, Ultima4AmigaEffect[] Effects, Ultima4AmigaSong[] TitleSongs)
{
    public const char Britannia = 'O', Towne = 'T', Dungeon = 'D', Castle = 'C', Audience = 'B';
    public const string SetLetters = "OTDCB";
    public const int NotesPerOctave = 12, WaveCount = 6, LongestWave = 256, EffectCount = 25;
    /// <summary>The key and the file of the pack that hold the audio.</summary>
    internal const string Key = "audio/amiga/music-and-effects", FileName = "audio.json";

    internal void Validate()
    {
        const int shortestPeriod = 113;
        if (Sets.Count != SetLetters.Length || SetLetters.Any(letter => !Sets.TryGetValue(letter, out var set) || !IsValid(set)) ||
            Periods.Length != NotesPerOctave || Periods.Any(period => period < shortestPeriod) || Waves.Length != WaveCount ||
            Waves.Where((wave, octave) => wave is null || wave.Length != LongestWave >> octave).Any() ||
            Samples.Any(sample => sample is not { Length: > 1 }) || Effects.Length != EffectCount ||
            Effects.Any(effect => effect is null || effect.Period < shortestPeriod || (uint)effect.Sample >= Samples.Length) ||
            TitleSongs.Length == 0 || TitleSongs.Any(song => song is null || !Sets.TryGetValue(song.Set, out var set) ||
                song.Number < 1 || song.Number >= set.Score[0]))
            throw new InvalidDataException("Invalid Ultima IV Amiga audio.");
    }

    private static bool IsValid(Ultima4AmigaSongSet? set) =>
        set is { Score: { Length: > 2 } score, Rests: { } rests } && score[0] > 0 && rests.Length >= score[0];
}
