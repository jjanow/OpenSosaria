using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima4AmigaPresentation;
using static OpenSosaria.Importer.RetailModuleFiles;
using Index = OpenSosaria.Importer.RetailModuleFiles.Index;

namespace OpenSosaria.Importer;

/// <summary>
/// Decodes the art of Origin's 1988 Amiga edition from an image of the player's disk. The addresses are those of
/// <see cref="AmigaProgram"/>. See docs/re/ultima4/amiga-formats.md.
/// </summary>
internal static class Ultima4AmigaPack
{
    private const string Release = "origin-1988";
    private const string Adapter = "ultima4-amiga-disk-v1";
    private const string Version = "1.1.0";
    private const string ProgramName = "AVATAR", Folder = "ULTMAPP/";
    private const string ProgramHash = "5c34398872e71cf0996b45c57626c818040ff3b35a5c06e915804a42e1215140";
    private const string BootFile = "BOOT.LWZ", TileFile = "U4SH.LWZ", CodexFile = "CODX.BIN";
    private static readonly string[] pictureFiles =
        ["TREE.BIN", "WAGN.BIN", "PRTL.LWZ", "LOOK.LWZ", "FAIR.LWZ", "GYPS.LWZ", "BGND.LWZ", "ANIM.LWZ", "DNGP.LWZ", "RUNI.LWZ", "CRDS.LWZ"];
    private static readonly string[] names =
        [ProgramName, .. new[] { BootFile, TileFile, CodexFile }.Concat(pictureFiles).Concat(Ultima4AmigaSounds.FileNames).Select(name => Folder + name)];

    // Where the program keeps what is not in a file of its own.
    private const int PaletteAddress = 0x10B00, DungeonPaletteAddress = 0x42616, EndingPaletteAddress = 0x550AC, FontAddress = 0x57000;
    private const int CodexSizesAddress = 0x55078, CodexPlacesAddress = 0x55092, RunesAddress = 0x51400, DungeonLinesAddress = 0x4A59E;
    private const int GemKindsAddress = 0x543FA, GemPatternsAddress = 0x5447A, LevelSignsAddress = 0x51DF8, EndingAddress = 0x553F9,
        MemberTitleAddress = 0x4364B;
    private static readonly Dictionary<string, int> layoutAddresses = new()
    {
        ["door-left"] = 0x49736, ["door-right"] = 0x49766, ["wall-left"] = 0x49796, ["wall-right"] = 0x497BE,
        ["opening-left"] = 0x497E6, ["opening-right"] = 0x4980E, ["wall-ahead"] = 0x49836, ["door-ahead-left"] = 0x49854,
        ["door-ahead-right"] = 0x49878
    };
    /// <summary>The title's program is loaded here and has no hunks.</summary>
    private const int BootBase = 0x38066, SignatureAddress = 0x390BA, DissolveAddress = 0x38C12;
    private static readonly int[] menuAddresses = [0x38120, 0x38152, 0x38168, 0x38188, 0x381A4, 0x381C2];

    private const int TileHeader = 32, StoryBytes = 320 * 152 / 2, CardsPalette = 4, CardsHeader = 128, Planes = 4;

    internal static readonly Index PackIndex = new(PackId, PackPath);
    internal static readonly Index SourceIndex = new(PackId, Ultima4AmigaPresentation.SourcePath);

    internal static void Export(string disk, Dictionary<string, byte[]> output)
    {
        foreach (var (path, content) in Build(ReadInputs(disk)))
            output.Add(path, content);
    }

    /// <summary>Decodes the disk again and compares the result with the module's pack.</summary>
    internal static IReadOnlyList<(string Name, int Length)> Verify(string disk, string moduleDirectory)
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
        return [.. names.Select(name => ("Amiga " + name, inputs[name].Length))];
    }

    private static Dictionary<string, byte[]> Build(Dictionary<string, byte[]> inputs) => new(StringComparer.Ordinal)
    {
        [ArtPath] = Json(DecodeArt(inputs)),
        [PackDirectory + Ultima4AmigaAudio.FileName] = Json(Ultima4AmigaSounds.Decode(new(inputs[ProgramName]),
            Ultima4AmigaSounds.FileNames.ToDictionary(name => name, name => inputs[Folder + name]))),
        [PackPath] = Json(new PackManifest(PackId, [new(ArtKey, ArtPath), new(Ultima4AmigaAudio.Key, PackDirectory + Ultima4AmigaAudio.FileName)], [])),
        [SourceIndex.Path] = Json(new SourceManifest("amiga", Release, Adapter, Version,
            [.. names.Select(name => new Input(name, name.ToLowerInvariant()))],
            [.. names.Select(name => new Block(name.ToLowerInvariant(), inputs[name].Length, Hash(inputs[name]), []))]))
    };

    private static Dictionary<string, byte[]> ReadInputs(string path)
    {
        ModulePaths.RejectLink(Path.GetFullPath(path));
        const int largestImage = 16 * 1024 * 1024;
        if (new FileInfo(path).Length > largestImage)
            throw new InvalidDataException("The Amiga disk image is too large.");
        var disk = AmigaDisk.Open(File.ReadAllBytes(path));
        var inputs = names.ToDictionary(name => name, disk.ReadFile);
        if (Hash(inputs[ProgramName]) != ProgramHash)
            throw new InvalidDataException("The disk does not hold Origin's 1988 Amiga edition of Ultima IV.");
        return inputs;
    }

    private static Ultima4AmigaArt DecodeArt(Dictionary<string, byte[]> inputs)
    {
        var program = new AmigaProgram(inputs[ProgramName]);
        var boot = Read(BootFile);
        var signature = boot.AsSpan(SignatureAddress - BootBase);
        var art = new Ultima4AmigaArt(program.Words(PaletteAddress, Ultima4AmigaArt.Colours),
            program.Words(DungeonPaletteAddress, Ultima4AmigaArt.Colours), program.Words(EndingPaletteAddress, Ultima4AmigaArt.Colours),
            Deinterleave(Part(Read(TileFile), TileHeader, Ultima4AmigaArt.TileCount * Ultima4AmigaArt.TilePixels / 2, TileFile), 1),
            program.At(FontAddress, Ultima4AmigaArt.CharacterCount * Ultima4AmigaArt.CharacterRows).ToArray(),
            pictureFiles.ToDictionary(name => name[..4], name => DecodePicture(name, Read(name))), DecodeCodex(),
            signature[..(signature.IndexOf((byte)0) + 1)].ToArray(),
            Part(boot, DissolveAddress - BootBase, Ultima4AmigaArt.DissolveBytes, BootFile),
            [.. menuAddresses.Select(address => Text(boot, address - BootBase))],
            program.Words(RunesAddress, 2 * Ultima4AmigaArt.Virtues),
            Ultima4AmigaArt.LayoutNames.ToDictionary(layout => layout.Key,
                layout => program.Words(layoutAddresses[layout.Key], layout.Value.Lines * layout.Value.Words)),
            program.At(DungeonLinesAddress, Ultima4AmigaArt.DungeonLineBytes).ToArray(),
            program.At(GemKindsAddress, Ultima4AmigaArt.GemKindCount).ToArray(),
            program.At(GemPatternsAddress, Ultima4AmigaArt.GemPatternBytes).ToArray(),
            program.At(LevelSignsAddress, Ultima4AmigaArt.LevelSignBytes).ToArray(), EndingPages(),
            program.Text(MemberTitleAddress));
        art.Validate();
        return art;

        // The lines end with a return, which has its high bit set here.
        string[] EndingPages()
        {
            var pages = new string[Ultima4AmigaArt.EndingPageCount];
            var at = EndingAddress;
            for (var page = 0; page < pages.Length; page++)
            {
                var text = program.Text(at);
                at += text.Length + 1;
                pages[page] = string.Concat(text.Select(letter => letter == 0x8D ? '\n' : letter));
            }
            return pages;
        }

        byte[] Read(string name) => name.EndsWith(".LWZ", StringComparison.Ordinal)
            ? Ultima4DosPictures.Unpack(inputs[Folder + name]) : inputs[Folder + name];

        byte[][] DecodeCodex() => [.. Enumerable.Range(0, Ultima4AmigaArt.CodexCount).Select(index =>
        {
            var packed = Part(inputs[Folder + CodexFile], program.Word(CodexPlacesAddress + index * 2),
                program.Word(CodexSizesAddress + index * 2), CodexFile);
            const int length = Ultima4AmigaArt.CodexSize * Ultima4AmigaArt.CodexSize / 2;
            return Deinterleave(Part(Ultima4DosPictures.Unpack(packed), 0, length, CodexFile), 1);
        })];
    }

    private static Ultima4AmigaPicture DecodePicture(string name, byte[] content) => content.Length switch
    {
        // Colours of three bits each, which the program doubles.
        StoryBytes + 32 => new(Deinterleave(content.AsSpan(0, StoryBytes), 2), Palette(content.AsSpan(StoryBytes))),
        CardsHeader + 32000 => new(Deinterleave(content.AsSpan(CardsHeader), 2), Palette(content.AsSpan(CardsPalette))),
        32000 => new(Deinterleave(content, 2)),
        _ => throw new InvalidDataException($"The Amiga picture {name} has an unknown length of {content.Length} bytes.")
    };

    private static int[] Palette(ReadOnlySpan<byte> words)
    {
        var colours = new int[Ultima4AmigaArt.Colours];
        for (var i = 0; i < colours.Length; i++)
            colours[i] = BinaryPrimitives.ReadUInt16BigEndian(words[(i * 2)..]) << 1 & 0xFFF;
        return colours;
    }

    /// <summary>Puts four planes together that take turns after every byte or word, the lowest bit of the colour first.</summary>
    internal static byte[] Deinterleave(ReadOnlySpan<byte> content, int unit)
    {
        var pixels = new byte[content.Length * 2];
        for (var at = 0; at < content.Length; at++)
        {
            var group = at / (unit * Planes);
            var plane = at / unit % Planes;
            var left = (group * unit + at % unit) * 8;
            for (var bit = 0; bit < 8; bit++)
                pixels[left + bit] |= (byte)((content[at] >> 7 - bit & 1) << plane);
        }
        return pixels;
    }

    private static string Text(ReadOnlySpan<byte> program, int at)
    {
        var text = program[at..];
        return Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)]);
    }

    private static byte[] Part(byte[] content, int offset, int length, string name) => content.Length >= offset + length
        ? content[offset..(offset + length)] : throw new InvalidDataException($"The Amiga file {name} is too short.");

    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
}
