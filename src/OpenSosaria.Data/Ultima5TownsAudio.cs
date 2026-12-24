namespace OpenSosaria.Data;

/// <summary>A song in the form of the Euphony driver.</summary>
/// <param name="Tempo">The tempo it begins with, beats in a minute less 30.</param>
/// <param name="Measure">The measure it begins with: the length of a note in the high four bits, and how many less one.</param>
/// <param name="Events">Its events, six bytes each.</param>
/// <param name="Volumes">The volumes of the six FM voices, from 0 to 127.</param>
public sealed record Ultima5TownsSong(int Tempo, int Measure, byte[] Events, int[] Volumes);

/// <summary>A recorded effect.</summary>
/// <param name="Volume">From 0 to 127.</param>
/// <param name="Rate">Its step on the PCM chip, 2048 for the chip's own rate, when it is played at <paramref name="Note"/>.</param>
/// <param name="LoopStart">Where it goes on when it has ended.</param>
/// <param name="LoopLength">How much of it goes round, or 0 for an effect that ends.</param>
/// <param name="Samples">The top bit is the sign, set for plus, and the others the size.</param>
public sealed record Ultima5TownsEffect(int Volume, int Rate, int Note, int LoopStart, int LoopLength, byte[] Samples);

/// <summary>Music and effects of the English edition for the FM Towns. See docs/re/ultima5/fmtowns-audio.md.</summary>
/// <param name="Songs">The songs by the numbers of <see cref="Ultima5TownsSongs"/>.</param>
/// <param name="Instruments">The FM chip's registers 30 to B4 for each instrument, an operator at a time.</param>
/// <param name="Effects">The effects by their numbers in the program's list.</param>
/// <param name="NotePitches">The FM chip's frequency numbers of twelve notes from C sharp to C.</param>
/// <param name="TempoPeriods">Samples of the FM chip from one step of a song to the next and two more, by tempo.</param>
/// <param name="HarpsichordNotes">The notes of the harpsichord's ten keys.</param>
/// <param name="TuneNotes">The notes of the tune that others play, by the numbers of the game's own tune from 1.</param>
public sealed record Ultima5TownsAudio(Ultima5TownsSong[] Songs, byte[][] Instruments, Ultima5TownsEffect[] Effects, int[] NotePitches,
    int[] TempoPeriods, int[] HarpsichordNotes, int[] TuneNotes)
{
    public const int SongCount = 15, EffectCount = 23, Voices = 6, InstrumentCount = 128, InstrumentSize = 26, NotesPerOctave = 12,
        TempoCount = 256, KeyCount = 10, TuneNoteCount = 9, EventSize = 6, LastVolume = 127, HighestNote = 0x6B;
    /// <summary>The disc's track that the title plays, and its rate. It has two channels of 16 bits.</summary>
    public const int TitleTrack = 3, TrackRate = 44_100;
    internal const string Key = "audio/fmtowns/music-and-effects", FileName = "audio.json", TrackKey = "audio/fmtowns/title-track", TrackFileName = "title-track.pcm";

    internal void Validate()
    {
        const int longestPeriod = 0xFFFF;
        if (Songs.Length != SongCount || Songs.Any(song => song is not { Events: { Length: >= EventSize } events, Volumes: { Length: Voices } volumes } ||
                events.Length % EventSize != 0 || volumes.Any(IsNoVolume) || song.Tempo is < 0 or >= TempoCount || song.Measure is < 0 or > 0xFF) ||
            Instruments.Length != InstrumentCount || Instruments.Any(instrument => instrument is not { Length: InstrumentSize }) ||
            Effects.Length != EffectCount || Effects.Any(effect => effect is not { Samples.Length: > 0 } || IsNoVolume(effect.Volume) ||
                effect.Rate is < 1 or > 0xFFFF || effect.Note is < 0 or > LastVolume || effect.LoopStart < 0 || effect.LoopLength < 0 ||
                effect.LoopStart > effect.Samples.Length - effect.LoopLength) ||
            NotePitches.Length != NotesPerOctave || NotePitches.Any(pitch => pitch is < 1 or > 0x7FF) ||
            TempoPeriods.Length != TempoCount || TempoPeriods.Any(period => period is < 4 or > longestPeriod) ||
            HarpsichordNotes.Length != KeyCount || HarpsichordNotes.Any(IsNoNote) || TuneNotes.Length != TuneNoteCount || TuneNotes.Any(IsNoNote))
            throw new InvalidDataException("Invalid Ultima V FM Towns audio.");

        static bool IsNoVolume(int volume) => volume is < 0 or > LastVolume;
        static bool IsNoNote(int note) => note is < NotesPerOctave or > HighestNote;
    }

    /// <summary>Loads the music and effects of a module's FM Towns pack, or null when it has none.</summary>
    public static Ultima5TownsAudio? Load(string moduleDirectory)
    {
        if (Ultima5TownsPresentation.OpenPack(moduleDirectory) is not { } pack || !pack.Contains(Key))
            return null;
        return pack.Read(Key, resource =>
        {
            var audio = Ultima5TownsPresentation.Deserialize<Ultima5TownsAudio>(resource);
            audio.Validate();
            return audio;
        });
    }

    /// <summary>Opens the title's disc track, or null when there is none. The caller closes it.</summary>
    public static Stream? OpenTrack(string moduleDirectory) =>
        Ultima5TownsPresentation.OpenPack(moduleDirectory) is { } pack && pack.Contains(TrackKey) ? pack.Open(TrackKey) : null;
}
