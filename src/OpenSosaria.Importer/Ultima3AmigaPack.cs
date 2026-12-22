using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima3AmigaPresentation;
using static OpenSosaria.Importer.RetailModuleFiles;
using Index = OpenSosaria.Importer.RetailModuleFiles.Index;

namespace OpenSosaria.Importer;

/// <summary>
/// Decodes the art, music and effects of Origin's 1986 Amiga edition from an image of the player's disk. The addresses
/// are those of <see cref="AmigaProgram"/>. See docs/re/ultima3/amiga-formats.md.
/// </summary>
internal static class Ultima3AmigaPack
{
    private const string Release = "origin-1986";
    private const string Adapter = "ultima3-amiga-disk-v1";
    private const string Version = "1.0.0";
    private const string ProgramName = "EXODUS", Folder = "ultmaps/";
    private const string ProgramHash = "d0caae89a763b52cc27034c0652957003abd4a1b509d56afd8e5d788bab0d305";
    private const string TileFile = "ULTS.BIN", PictureFile = "EXP0.BIN", SignatureFile = "NAME.BIN", ScoreFile = "MDTA.BIN",
        DemoMapFile = "DEMO.BIN", DemoMovesFile = "DEM1.BIN";
    /// <summary>The player's waves, the lowest octave first.</summary>
    private static readonly string[] waveFiles = ["ACC6.BIN", "ACC5.BIN", "ACC4.BIN", "ACC3.BIN", "ACC2.BIN", "ACC1.BIN"];
    private static readonly string[] sampleNames =
        ["WHAT", "GREM", "FIRE", "ALRM", "MOON", "SWSH", "HRSE", "BUMP", "HITS", "SQEK", BlastSample];
    private static readonly string[] names =
        [ProgramName, .. new[] { TileFile, PictureFile, SignatureFile, ScoreFile, DemoMapFile, DemoMovesFile }
            .Concat(waveFiles).Concat(sampleNames.Select(name => name + ".BIN")).Select(name => Folder + name)];

    // Where the program keeps what is not in a file of its own.
    private const int PaletteAddress = 0x10900, FontAddress = 0x46E00, CapsAddress = 0x37C0A, WallsAddress = 0x384AE;
    private const int DemoTitleAddress = 0x39662, DemoPromptAddress = 0x3966D, DemoSongsAddress = 0x3967B, DemoSongCount = 16;
    private const int VoicesAddress = 0x3A646, PeriodsAddress = 0x3A60A, EffectsAddress = 0x3A696, SampleListAddress = 0x3A6EE,
        ConflictAddress = 0x39F4E, VictoryAddress = 0x39F66, FanfareNotes = 4;
    /// <summary>The program loads one sample before the others, for the title. Its address stands in the code.</summary>
    private const int BlastPointer = 0x39FDE, ListedFiles = 16;
    private const string BlastSample = "FLAM";
    private const int PageAddress = 0x31BAE, PageRecords = 12, StringsAddress = 0x31616, LinesAddress = 0x31DB6;
    private const int BodyFieldsAddress = 0x31E1A, PossessionFieldsAddress = 0x2BA00, EndOfFields = 0xFFFF, FieldBytes = 6;
    /// <summary>The Amiga's records keep the hundredths of the food after it and not before.</summary>
    private const int AmigaFoodOffset = 0x20, FoodOffset = 0x21;
    /// <summary>The page names the first of each kind itself and takes the others from the game's list.</summary>
    private const int WeaponNamesAddress = 0x2FC5A, ArmourNamesAddress = 0x2FCBE, BareHandsAddress = 0x2BC36, BareSkinAddress = 0x2BC3C;
    private const int MarksAddress = 0x2BA42, MarkGroupBytes = 18, MarksPerGroup = 4, MarkNamesAddress = 0x2BAA4;
    private const int RaceLetters = 0x307D9, SexLetters = 0x307D6, ProfessionLetters = 0x37B40, StatusLetters = 0x2BA3E,
        StatusNamesAddress = 0x2BA86;
    private const int FirstRaceString = 12, FirstSexString = 17, FirstProfessionString = 20;
    private const int TextRecord = 2, LabelledBox = 0;
    // Three periods stand in the code of the routine that plays an effect.
    private const int UsualPeriod = 0x166, StepPeriod = 0x96, ShortPeriod = 0x7C, StepEffect = 10, ShortEffect = 15;

    private const int PlaneBytes = 8000, TileHeader = 32, SampleHeader = 6, WaveHeader = 48;

    internal static readonly Index PackIndex = new(PackId, PackPath);
    internal static readonly Index SourceIndex = new(PackId, Ultima3AmigaPresentation.SourcePath);

    internal static void Export(string disk, Dictionary<string, byte[]> output)
    {
        foreach (var (path, content) in Build(ReadInputs(disk)))
            output.Add(path, content);
    }

    /// <summary>Decodes the disk again and compares the result with the module's pack.</summary>
    internal static IReadOnlyList<Ultima3DosImporter.FileVerification> Verify(string disk, string moduleDirectory)
    {
        var inputs = ReadInputs(disk);
        var files = new RetailModuleFiles(moduleDirectory);
        foreach (var (path, expected) in Build(inputs))
        {
            using var actual = files.Open(path);
            var bytes = new byte[actual.Length];
            actual.ReadExactly(bytes);
            if (!bytes.AsSpan().SequenceEqual(expected))
                throw new InvalidDataException($"'{path}' does not match the player's Amiga disk. Import the module again.");
        }
        return [.. names.Select(name => new Ultima3DosImporter.FileVerification("Amiga " + name, inputs[name].Length,
            name == ProgramName))];
    }

    private static Dictionary<string, byte[]> Build(Dictionary<string, byte[]> inputs)
    {
        var program = new AmigaProgram(inputs[ProgramName]);
        return new(StringComparer.Ordinal)
        {
            [ArtPath] = Json(DecodeArt(inputs, program)),
            [AudioPath] = Json(DecodeAudio(inputs, program)),
            [PackPath] = Json(new PackManifest(PackId, [new(ArtKey, ArtPath), new(AudioKey, AudioPath)], [])),
            [SourceIndex.Path] = Json(new SourceManifest("amiga", Release, Adapter, Version,
                [.. names.Select(name => new Input(name, name.ToLowerInvariant()))],
                [.. names.Select(name => new Block(name.ToLowerInvariant(), inputs[name].Length, Hash(inputs[name]), []))]))
        };
    }

    private static Dictionary<string, byte[]> ReadInputs(string path)
    {
        ModulePaths.RejectLink(Path.GetFullPath(path));
        const int largestImage = 16 * 1024 * 1024;
        if (new FileInfo(path).Length > largestImage)
            throw new InvalidDataException("The Amiga disk image is too large.");
        var disk = AmigaDisk.Open(File.ReadAllBytes(path));
        var inputs = names.ToDictionary(name => name, disk.ReadFile);
        if (Hash(inputs[ProgramName]) != ProgramHash)
            throw new InvalidDataException("The disk does not hold Origin's 1986 Amiga edition of Ultima III.");
        return inputs;
    }

    private static Ultima3AmigaArt DecodeArt(Dictionary<string, byte[]> inputs, AmigaProgram program)
    {
        var art = new Ultima3AmigaArt(program.Words(PaletteAddress, 16),
            Slice(inputs, TileFile, TileHeader, Ultima3AmigaArt.TileCount * Ultima3AmigaArt.TileBytes),
            program.At(FontAddress, Ultima3AmigaArt.CharacterCount * Ultima3AmigaArt.CharacterRows).ToArray(),
            program.At(CapsAddress, 2 * Ultima3AmigaArt.CapBytes).ToArray(), DecodePicture(inputs[Folder + PictureFile]),
            inputs[Folder + SignatureFile],
            program.At(WallsAddress, Ultima3AmigaArt.WallCount * Ultima3AmigaArt.WallBytes).ToArray(),
            Slice(inputs, DemoMapFile, 0, Ultima3AmigaArt.DemoCells), inputs[Folder + DemoMovesFile],
            program.Text(DemoTitleAddress), program.Text(DemoPromptAddress), DecodePage(program));
        art.Validate();
        return art;
    }

    /// <summary>Puts four planes of 320 by 200 bits together, the lowest bit of the colour first.</summary>
    internal static byte[] DecodePicture(ReadOnlySpan<byte> planes)
    {
        if (planes.Length != 4 * PlaneBytes)
            throw new InvalidDataException("Invalid Amiga picture length.");
        var pixels = new byte[PlaneBytes * 8];
        for (var pixel = 0; pixel < pixels.Length; pixel++)
            for (var plane = 0; plane < 4; plane++)
                pixels[pixel] |= (byte)((planes[plane * PlaneBytes + pixel / 8] >> 7 - pixel % 8 & 1) << plane);
        return pixels;
    }

    private static Ultima3AmigaPage DecodePage(AmigaProgram program)
    {
        var strings = Strings(program, StringsAddress, 48);
        var labels = new List<Ultima3AmigaLabel>();
        (int[] Box, Ultima3AmigaLabel Label)? exit = null;
        for (var at = PageAddress + PageRecords; program.Pointer(at) != 0; at += 4)
        {
            var record = program.Pointer(at);
            if (record == -1)
                continue;
            switch (program.Word(record) & 0xFF)
            {
                case TextRecord: labels.Add(Label(record + 2)); break;
                case LabelledBox: exit = (program.Words(record + 4, 4), Label(record + 14)); break;
            }
        }
        var lines = new List<int[]>();
        var places = LinesAddress + 2;
        for (var count = program.Word(LinesAddress); count > 0; count--, places += 8)
            lines.Add(program.Words(places, 4));
        var fields = Fields(program, BodyFieldsAddress).Concat(Fields(program, PossessionFieldsAddress)).ToArray();
        var markNames = Strings(program, MarkNamesAddress, Ultima3AmigaArt.PageMarks);
        var marks = Enumerable.Range(0, Ultima3AmigaArt.PageMarks).Select(index =>
        {
            var group = MarksAddress + index / MarksPerGroup * MarkGroupBytes;
            var entry = group + 2 + index % MarksPerGroup * 4;
            return new Ultima3AmigaMark(program.Word(entry), program.Word(group) >> 8, markNames[program.Word(entry + 2)]);
        }).ToArray();
        var words = new Dictionary<string, string>();
        AddWords("race", RaceLetters, strings[FirstRaceString..FirstSexString]);
        AddWords("sex", SexLetters, strings[FirstSexString..FirstProfessionString]);
        AddWords("profession", ProfessionLetters, strings[FirstProfessionString..(FirstProfessionString + 11)]);
        AddWords("status", StatusLetters, Strings(program, StatusNamesAddress, 4));
        var (box, exitLabel) = exit ?? throw new InvalidDataException("The Amiga program has no Exit button.");
        return new([.. labels], fields, [.. lines], box, exitLabel, marks, program.Word(MarksAddress) & 0xFF, words,
            [program.Text(BareHandsAddress), .. Strings(program, WeaponNamesAddress, Ultima3AmigaArt.WeaponCount)[1..]],
            [program.Text(BareSkinAddress), .. Strings(program, ArmourNamesAddress, Ultima3AmigaArt.ArmourCount)[1..]]);

        Ultima3AmigaLabel Label(int at) => new(program.Word(at) >> 8, program.Word(at) & 0xFF, (uint)program.Pointer(at + 2),
            strings[program.Word(at + 6)]);

        void AddWords(string kind, int letters, string[] texts)
        {
            // The records keep letters with the high bit set, which the DOS edition's do not have.
            for (var index = 0; index < texts.Length; index++)
                words.Add($"{kind}-{(char)(program.At(letters + index, 1)[0] & 0x7F)}", texts[index]);
        }
    }

    private static IEnumerable<Ultima3AmigaField> Fields(AmigaProgram program, int address)
    {
        for (; program.Word(address) != EndOfFields; address += FieldBytes)
            yield return new(program.Word(address) is AmigaFoodOffset ? FoodOffset : program.Word(address), program.Word(address + 2), program.Word(address + 4) >> 8,
                program.Word(address + 4) & 0xFF);
    }

    private static string[] Strings(AmigaProgram program, int address, int count)
    {
        var strings = new string[count];
        for (var index = 0; index < count; index++)
        {
            strings[index] = program.Text(address);
            address += strings[index].Length + 1;
        }
        return strings;
    }

    private static Ultima3AmigaAudio DecodeAudio(Dictionary<string, byte[]> inputs, AmigaProgram program)
    {
        var periods = program.Words(PeriodsAddress, 12);
        var addresses = new Dictionary<int, string> { [program.Pointer(BlastPointer)] = BlastSample };
        for (var index = 0; index < ListedFiles; index++)
        {
            var name = System.Text.Encoding.Latin1.GetString(program.At(SampleListAddress + index * 8 + 4, 4));
            if (sampleNames.Contains(name))
                addresses.Add(program.Pointer(SampleListAddress + index * 8), name);
        }
        var effects = Enumerable.Range(0, Ultima3AmigaAudio.EffectCount).Select(number =>
            program.Pointer(EffectsAddress + number * 4) is not 0 and var address
                ? new Ultima3AmigaEffect(addresses[address], number switch
                {
                    StepEffect => StepPeriod,
                    ShortEffect => ShortPeriod,
                    _ => UsualPeriod
                }) : null).ToArray();
        var audio = new Ultima3AmigaAudio(inputs[Folder + ScoreFile],
            program.At(VoicesAddress, Ultima3AmigaAudio.VoiceBytes).ToArray(), periods,
            [.. waveFiles.Select((name, octave) => Slice(inputs, name, WaveHeader, Ultima3AmigaAudio.LongestWave >> octave))],
            sampleNames.ToDictionary(name => name, name => DecodeSample(name, inputs[Folder + name + ".BIN"])), effects,
            Fanfare(ConflictAddress), Fanfare(VictoryAddress), program.At(DemoSongsAddress, DemoSongCount).ToArray());
        audio.Validate();
        return audio;

        Ultima3AmigaNote[] Fanfare(int address) => [.. Enumerable.Range(0, FanfareNotes).Select(index =>
        {
            var note = program.Words(address + index * 6, 3);
            // The program counts each delay down past zero.
            return new Ultima3AmigaNote(periods[note[0] / 2], note[1] + 1, note[2] + 1);
        })];
    }

    /// <summary>A length in bytes, a rate the program does not use, and that many signed bytes.</summary>
    internal static byte[] DecodeSample(string name, byte[] file)
    {
        var length = file.Length >= SampleHeader ? BinaryPrimitives.ReadInt32BigEndian(file) & ~1 : 0;
        if (length <= 0 || length > file.Length - SampleHeader)
            throw new InvalidDataException($"The Amiga sample {name} has an invalid length.");
        return file[SampleHeader..(SampleHeader + length)];
    }

    private static byte[] Slice(Dictionary<string, byte[]> inputs, string name, int offset, int length)
    {
        var file = inputs[Folder + name];
        return file.Length >= offset + length ? file[offset..(offset + length)] :
            throw new InvalidDataException($"The Amiga file {name} is too short.");
    }

    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
}
