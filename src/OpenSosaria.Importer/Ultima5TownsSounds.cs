using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using OpenSosaria.Data;
using static OpenSosaria.Importer.RetailModuleFiles;

namespace OpenSosaria.Importer;

/// <summary>
/// Music, effects and disc audio of Ultima V for the FM Towns. The tables of notes and tempos come from the sound driver on the
/// disc and from the program. See docs/re/ultima5/fmtowns-audio.md.
/// </summary>
internal static class Ultima5TownsSounds
{
    private const string Folder = Ultima5TownsPack.Folder, SongList = Folder + "U5_BGM.TBL", EffectList = Folder + "U5_SE.TBL",
        InstrumentFile = Folder + "FM_BANK.FMB", DriverFile = "TBIOS.BIN";

    // Places in the program and in the driver, and the terms of the files.
    private const int ProgramImage = 0x200, TempoTable = ProgramImage + 0x35CD8, HarpsichordTable = ProgramImage + 0x478C8,
        TuneTable = ProgramImage + 0x60060, PitchTable = 0x13B24, MiddleC = 0x3C;
    private const int SongSizeAt = 0x800, SongTempoAt = 0x804, SongMeasureAt = 0x805, SongEventsAt = 0x806;
    private const int InstrumentsAt = 8, InstrumentRecord = 48, InstrumentNameLength = 8;
    private const int EffectHeader = 32, EffectSizeAt = 12, EffectLoopAt = 16, EffectLoopLengthAt = 20, EffectRateAt = 24, EffectAdjustmentAt = 26, EffectNoteAt = 28;

    private static readonly string[] songs =
        ["M1", "M2", "M3", "M4", "M5", "M6", "M7", "M8", "M92", "M10", "M11", "M12", "M13", "M14", "M152"];
    private static readonly string[] effects = ["WALK", "WALKSLOW", "HORSE", "BLOCK", "ATTACK1", "ATTACK2", "NIGE", "DAME1", "DAME2", "MAHOU1", "MOON2",
        "YOGAN", "WHAT", "DOKU", "FIRE", "CLOCK2", "MIRROR2", "FUNSUI2", "SUITEKI3", "TAKI2", "T_OCHI1", "DEATH1", "ALARM3"];

    /// <summary>The files it needs, by their paths on the disc, such as "U5_E/M1.EUP".</summary>
    internal static IReadOnlyList<string> FileNames { get; } = [Ultima5TownsPack.Program, DriverFile, SongList, EffectList, InstrumentFile,
        .. songs.Select(SongFile), .. effects.Select(EffectFile)];

    /// <summary>The audio tracks it needs, by number.</summary>
    internal static IReadOnlyList<int> AudioTracks { get; } = [Ultima5TownsAudio.TitleTrack];

    /// <summary>
    /// Makes the pack's resources of sound. A resource is JSON to be read with ModuleResources.Read, or plain bytes for
    /// ModuleResources.Open.
    /// </summary>
    /// <param name="inputs">The files by their paths, the program among them, and the tracks that the image has as "track-02" and so on.</param>
    internal static IEnumerable<Ultima5TownsResource> Decode(IReadOnlyDictionary<string, byte[]> inputs)
    {
        yield return new(Ultima5TownsAudio.Key, Ultima5TownsAudio.FileName, Json(DecodeAudio(inputs)));
        if (inputs.TryGetValue($"track-{Ultima5TownsAudio.TitleTrack:00}", out var track))
            yield return new(Ultima5TownsAudio.TrackKey, Ultima5TownsAudio.TrackFileName, track);
    }

    internal static Ultima5TownsAudio DecodeAudio(IReadOnlyDictionary<string, byte[]> inputs)
    {
        try
        {
            var program = inputs[Ultima5TownsPack.Program];
            var audio = new Ultima5TownsAudio(
                [.. ReadList(inputs[SongList], songs, "EUP", Ultima5TownsAudio.Voices).Select((volumes, i) => DecodeSong(inputs[SongFile(songs[i])], volumes))],
                [.. Enumerable.Range(0, Ultima5TownsAudio.InstrumentCount).Select(i => inputs[InstrumentFile].AsSpan(
                    InstrumentsAt + i * InstrumentRecord + InstrumentNameLength, Ultima5TownsAudio.InstrumentSize).ToArray())],
                [.. ReadList(inputs[EffectList], effects, "SND", 2).Select((numbers, i) => DecodeEffect(inputs[EffectFile(effects[i])], numbers[0]))],
                Words(inputs[DriverFile], PitchTable, Ultima5TownsAudio.NotesPerOctave),
                Words(program, TempoTable, Ultima5TownsAudio.TempoCount),
                [.. program.AsSpan(HarpsichordTable, Ultima5TownsAudio.KeyCount).ToArray().Select(note => note + MiddleC)],
                [.. program.AsSpan(TuneTable, Ultima5TownsAudio.TuneNoteCount)]);
            audio.Validate();
            return audio;
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or IndexOutOfRangeException or FormatException)
        {
            throw new InvalidDataException("The sound files of the FM Towns disc cannot be read.", exception);
        }
    }

    private static string SongFile(string name) => Folder + name + ".EUP";
    private static string EffectFile(string name) => Folder + name + ".SND";

    /// <summary>The numbers behind the names in one of the program's lists, whose names must be those expected.</summary>
    private static int[][] ReadList(byte[] file, string[] names, string extension, int count)
    {
        const char endOfFile = '\u001a';
        var lines = Encoding.Latin1.GetString(file).TrimEnd(endOfFile).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToArray();
        if (lines.Length != names.Length || lines.Where((line, i) => line.Length != count + 1 ||
            !line[0].Equals($"{names[i]}.{extension}", StringComparison.OrdinalIgnoreCase)).Any())
            throw new InvalidDataException("The FM Towns disc has another list of songs or effects than expected.");
        return [.. lines.Select(line => line[1..].Select(number => int.Parse(number, NumberStyles.None, CultureInfo.InvariantCulture)).ToArray())];
    }

    private static Ultima5TownsSong DecodeSong(byte[] file, int[] volumes) => new(file[SongTempoAt], file[SongMeasureAt],
        file.AsSpan(SongEventsAt, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(SongSizeAt))).ToArray(), volumes);

    private static Ultima5TownsEffect DecodeEffect(byte[] file, int volume)
    {
        // One effect's header is of another version, but the driver reads it like the others.
        var header = file.AsSpan(0, EffectHeader);
        return new(volume, BinaryPrimitives.ReadUInt16LittleEndian(header[EffectRateAt..]) + BinaryPrimitives.ReadUInt16LittleEndian(header[EffectAdjustmentAt..]),
            header[EffectNoteAt], BinaryPrimitives.ReadInt32LittleEndian(header[EffectLoopAt..]), BinaryPrimitives.ReadInt32LittleEndian(header[EffectLoopLengthAt..]),
            file.AsSpan(EffectHeader, BinaryPrimitives.ReadInt32LittleEndian(header[EffectSizeAt..])).ToArray());
    }

    private static int[] Words(byte[] file, int at, int count) =>
        [.. Enumerable.Range(0, count).Select(i => (int)BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(at + i * sizeof(ushort))))];
}
