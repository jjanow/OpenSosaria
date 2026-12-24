using System.Buffers.Binary;
using System.Text;
using OpenSosaria.Data;

namespace OpenSosaria.Importer.Tests;

public sealed class Ultima5TownsSoundsTests
{
    private const int TempoTable = 0x35ED8, HarpsichordTable = 0x47AC8, TuneTable = 0x60260, PitchTable = 0x13B24;

    /// <summary>Files made up in the form of the disc's.</summary>
    private static Dictionary<string, byte[]> Files()
    {
        var files = Ultima5TownsSounds.FileNames.Distinct().ToDictionary(name => name, _ => Array.Empty<byte>());
        var program = files["U5_E/WORRIORS.EXP"] = new byte[TuneTable + 9];
        for (var tempo = 0; tempo < Ultima5TownsAudio.TempoCount; tempo++)
            BinaryPrimitives.WriteUInt16LittleEndian(program.AsSpan(TempoTable + tempo * 2), (ushort)(1000 - tempo));
        for (var key = 0; key < 10; key++)
            program[HarpsichordTable + key] = (byte)key;
        program.AsSpan(TuneTable, 9).Fill(60);
        var driver = files["TBIOS.BIN"] = new byte[PitchTable + 24];
        for (var note = 0; note < 12; note++)
            BinaryPrimitives.WriteUInt16LittleEndian(driver.AsSpan(PitchTable + note * 2), (ushort)(650 + note * 50));
        var bank = files["U5_E/FM_BANK.FMB"] = new byte[8 + 128 * 48];
        bank[8 + 48 + 8] = 0x71;
        var songs = files.Keys.Where(name => name.EndsWith(".EUP", StringComparison.Ordinal)).ToArray();
        foreach (var name in songs)
        {
            var song = files[name] = new byte[0x806 + 18];
            (song[0x800], song[0x804], song[0x805], song[0x806]) = (12, 90, 0x33, 0xFE);
        }
        var effects = files.Keys.Where(name => name.EndsWith(".SND", StringComparison.Ordinal)).ToArray();
        foreach (var name in effects)
        {
            var effect = files[name] = new byte[32 + 100];
            (effect[12], effect[16], effect[20], effect[25], effect[28], effect[32]) = (100, 40, 60, 7, 60, 0x85);
        }
        files["U5_E/U5_BGM.TBL"] = List(songs, "102 97 97 97 97 90");
        files["U5_E/U5_SE.TBL"] = List(effects, "80 132");
        return files;

        static byte[] List(string[] names, string numbers) => Encoding.ASCII.GetBytes(string.Concat(names.Select(name => $"{name[5..]} {numbers}\r\n")) + "\u001a");
    }

    [Fact]
    public void ReadsSongsInstrumentsEffectsAndTables()
    {
        var audio = Ultima5TownsSounds.DecodeAudio(Files());
        Assert.Equal((90, 0x33, 12), (audio.Songs[14].Tempo, audio.Songs[14].Measure, audio.Songs[14].Events.Length));
        Assert.Equal([102, 97, 97, 97, 97, 90], audio.Songs[0].Volumes);
        Assert.Equal(0x71, audio.Instruments[1][0]);
        var effect = audio.Effects[22];
        Assert.Equal((80, 0x700, 60, 40, 60, 100, (byte)0x85), (effect.Volume, effect.Rate, effect.Note, effect.LoopStart, effect.LoopLength, effect.Samples.Length, effect.Samples[0]));
        Assert.Equal((650, 1200, 745, 69), (audio.NotePitches[0], audio.NotePitches[11], audio.TempoPeriods[255], audio.HarpsichordNotes[9]));
    }

    [Fact]
    public void RefusesFilesThatAreCutShortOrOfAnotherList()
    {
        var files = Files();
        files["U5_E/M4.EUP"] = files["U5_E/M4.EUP"][..0x810];
        Assert.Throws<InvalidDataException>(() => Ultima5TownsSounds.DecodeAudio(files));
        files = Files();
        files["U5_E/U5_SE.TBL"] = Encoding.ASCII.GetBytes("WALK.SND 100 3032\r\n");
        Assert.Throws<InvalidDataException>(() => Ultima5TownsSounds.DecodeAudio(files));
    }

    /// <summary>The player's own disc, by the path of its image in OPENSOSARIA_U5_TOWNS_DISC.</summary>
    [Fact]
    public void ReadsThePlayersDisc()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_TOWNS_DISC") is not { } image)
            return;
        using var disc = CompactDisc.Open(image);
        var audio = Ultima5TownsSounds.DecodeAudio(Ultima5TownsSounds.FileNames.Distinct().ToDictionary(name => name, disc.ReadFile));
        // A song without an end would be silent, not go round.
        Assert.All(audio.Songs, song => Assert.Contains((byte)0xFE, song.Events.Where((_, at) => at % Ultima5TownsAudio.EventSize == 0)));
        Assert.Equal(1038, audio.NotePitches[8]);
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_TOWNS_AUDIO") is { Length: > 0 } path)
            File.WriteAllBytes(path, RetailModuleFiles.Json(audio));
    }
}
