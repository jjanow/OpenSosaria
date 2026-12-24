using System.Buffers.Binary;
using System.Text;
using OpenSosaria.Data;
using static OpenSosaria.Importer.RetailModuleFiles;
using static OpenSosaria.Importer.Ultima5TownsPack;

namespace OpenSosaria.Importer;

/// <summary>Reads the graphics of the FM Towns edition. See docs/re/ultima5/fmtowns-formats.md.</summary>
internal static class Ultima5TownsGraphics
{
    /// <summary>The files start with a header of this length, which the program skips without a look at it.</summary>
    private const int PictureHeader = 512;
    /// <summary>The load image starts here in the program's file. Its addresses count from it.</summary>
    private const int LoadImage = 0x200;
    private const int AcknowledgementsAddress = 0x47FCC, AcknowledgementsEnd = 0x482FA, QuestionsAddress = 0x602D8, QuestionStride = 32,
        NamePromptAddress = 0x4F65C, EndingOffsetsAddress = 0x558F4;
    private const string CreationFile = Folder + "U5NEW_E.TXT", StoryFile = Folder + "U5INTR_E.TXT", EndingFile = Folder + "END.DAT", LetterFile = Folder + "TOWNS.FNT", RuneFile = Folder + "U5.FNT",
        SmallLetterFile = Folder + "IBM.CH", LastPicture = "ENDSC";
    private static readonly string[] tileFiles = [.. Enumerable.Range(0, 4).Select(number => $"{Folder}EGA{number}.TIL")];

    /// <summary>Those that have no size in their files, or none that the program goes by.</summary>
    private static readonly Dictionary<string, (string File, int Width, int Height)> plain = new()
    {
        ["A"] = ("A.GRA", 32, 29), ["PRODUCTI"] = ("PRODUCTI.GRA", 224, 66)
    };

    internal static string[] FileNames { get; } = [.. tileFiles, LetterFile, RuneFile, SmallLetterFile, CreationFile, StoryFile, EndingFile,
        .. Ultima5TownsArt.SheetNames.Select(SheetFile), .. Ultima5TownsArt.PictureNames.Select(PictureFile)];

    private static string PictureFile(string name) => Folder + (name == LastPicture ? name + ".L" : plain.TryGetValue(name, out var entry) ? entry.File : name + ".TIF");
    private static string SheetFile(string name) => Folder + (name.StartsWith("DNG", StringComparison.Ordinal) ? Path.ChangeExtension(name, ".PNL") : name);

    internal static IEnumerable<Ultima5TownsResource> Decode(IReadOnlyDictionary<string, byte[]> inputs)
    {
        Ultima5TownsArt art;
        try
        {
            var program = inputs[Program].AsMemory(LoadImage);
            art = new([.. tileFiles.SelectMany(name => inputs[name])],
                Exactly(inputs[LetterFile], Ultima5TownsArt.LetterCount * Ultima5TownsArt.LetterBytes, LetterFile), inputs[RuneFile], inputs[SmallLetterFile],
                Ultima5TownsArt.SheetNames.ToDictionary(name => name, name => ReadSheet(inputs[SheetFile(name)], hasMasks: !name.StartsWith("DNG", StringComparison.Ordinal))),
                ReadAcknowledgements(program.Span), Text(program.Span, NamePromptAddress).TrimEnd('\n'), ReadQuestions(program.Span), Lines(inputs[CreationFile]),
                [.. Lines(inputs[StoryFile]).Take(Ultima5TownsArt.StoryPages * Ultima5TownsArt.StoryLines)],
                [.. Ultima5TownsArt.EndingPictures.Select((_, page) => Text(inputs[EndingFile],
                    BinaryPrimitives.ReadInt32LittleEndian(program.Span[(EndingOffsetsAddress + page * sizeof(int))..])))]);
            art.Validate();
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or IndexOutOfRangeException)
        {
            throw new InvalidDataException("The graphics on the FM Towns disc are damaged.", exception);
        }
        yield return new(Ultima5TownsPresentation.ArtKey, "art.json", Json(art));
        foreach (var name in Ultima5TownsArt.PictureNames)
        {
            var content = inputs[PictureFile(name)];
            var picture = name == LastPicture ? ReadLastPicture(content) : plain.TryGetValue(name, out var entry)
                ? new(entry.Width, entry.Height, false, Exactly(content.AsSpan(PictureHeader), entry.Width * entry.Height / 2, name)) : ReadPicture(content, name);
            picture.Validate(name);
            yield return new(Ultima5TownsPresentation.PictureKey(name), $"pictures/{name.ToLowerInvariant()}.json", Json(picture));
        }
    }

    /// <summary>A TIFF file with its pixels unpacked in one piece behind the header, in the order of the machine's memory.</summary>
    internal static Ultima5TownsPicture ReadPicture(ReadOnlySpan<byte> file, string name)
    {
        const int entrySize = 12, widthTag = 256, heightTag = 257, bitsTag = 258, packingTag = 259, shortType = 3, plainPacking = 1;
        if (file.Length <= PictureHeader || !file.StartsWith("II*\0"u8))
            throw new InvalidDataException($"The picture {name} on the FM Towns disc is damaged.");
        var directory = file[BinaryPrimitives.ReadInt32LittleEndian(file[4..])..PictureHeader];
        int width = 0, height = 0, bits = 0, packing = plainPacking;
        for (var i = 0; i < BinaryPrimitives.ReadUInt16LittleEndian(directory); i++)
        {
            var entry = directory[(2 + i * entrySize)..];
            var value = BinaryPrimitives.ReadUInt16LittleEndian(entry[2..]) == shortType ? BinaryPrimitives.ReadUInt16LittleEndian(entry[8..]) :
                BinaryPrimitives.ReadInt32LittleEndian(entry[8..]);
            switch (BinaryPrimitives.ReadUInt16LittleEndian(entry))
            {
                case widthTag: width = value; break;
                case heightTag: height = value; break;
                case bitsTag: bits = value; break;
                case packingTag: packing = value; break;
            }
        }
        if (packing != plainPacking || bits is not (4 or 16) || width is <= 0 or > 640 || height is <= 0 or > 480)
            throw new InvalidDataException($"The picture {name} on the FM Towns disc has an unknown form.");
        return new(width, height, bits == 16, Exactly(file[PictureHeader..], width * height * bits / 8, name));
    }

    /// <summary>
    /// A picture with its size before it. Its rows are filled up to eight pixels, and the high half of a byte is the left pixel: read so, it is
    /// the DOS edition's picture pixel by pixel. [?] Whether the machine shows it so was not seen.
    /// </summary>
    internal static Ultima5TownsPicture ReadLastPicture(ReadOnlySpan<byte> file)
    {
        const int header = 4;
        int width = BinaryPrimitives.ReadUInt16LittleEndian(file), height = BinaryPrimitives.ReadUInt16LittleEndian(file[2..]), row = (width + 7) / 8 * 4;
        var content = new byte[width / 2 * height];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width / 2; x++)
            {
                var pair = file[header + y * row + x];
                content[y * width / 2 + x] = (byte)(pair << 4 | pair >> 4);
            }
        return new(width, height, false, content);
    }

    /// <summary>Parts one after another, each with its width and height before it.</summary>
    internal static List<Ultima5TownsPicture> ReadParts(ReadOnlySpan<byte> file)
    {
        const int header = 4;
        var parts = new List<Ultima5TownsPicture>();
        while (file.Length >= header)
        {
            int width = BinaryPrimitives.ReadUInt16LittleEndian(file), height = BinaryPrimitives.ReadUInt16LittleEndian(file[2..]);
            parts.Add(new(width, height, false, file.Slice(header, width * height / 2).ToArray()));
            file = file[(header + width * height / 2)..];
        }
        return parts;
    }

    /// <summary>The parts as the DOS edition numbers them. Where there are masks, every second part is one, which has light where
    /// the ground stays.</summary>
    internal static Ultima5Picture?[] ReadSheet(ReadOnlySpan<byte> file, bool hasMasks)
    {
        var parts = ReadParts(file);
        return hasMasks ? [.. parts.Chunk(2).Select(pair => Picture(pair[0], pair[1]))] : [.. parts.Select(part => Picture(part, null))];

        static Ultima5Picture? Picture(Ultima5TownsPicture part, Ultima5TownsPicture? mask) => part.Width == 0 || part.Height == 0 ? null :
            new(part.Width, part.Width, part.Height, Pixels(part), mask is null ? null : [.. Pixels(mask).Select(pixel => pixel != 0 ? (byte)1 : (byte)0)]);
        // The program doubles these itself and takes the high half of a byte for the left pixel, unlike the machine.
        static byte[] Pixels(Ultima5TownsPicture part) =>
            [.. Enumerable.Range(0, part.Width * part.Height).Select(place => (byte)part.Colour((place ^ 1) % part.Width, place / part.Width))];
    }

    /// <summary>
    /// The strings that the acknowledgements print, some of them line ends alone. The pages are parted by a wait for a key, before which
    /// the last string with words stands.
    /// </summary>
    private static string[] ReadAcknowledgements(ReadOnlySpan<byte> program)
    {
        var pages = new List<string>();
        var page = new StringBuilder();
        var hasWords = false;
        foreach (var part in Encoding.Latin1.GetString(program[AcknowledgementsAddress..AcknowledgementsEnd]).Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            var isEmpty = part.Trim('\n').Length == 0;
            if (isEmpty && hasWords)
            {
                pages.Add(page.ToString());
                page.Clear();
                hasWords = false;
            }
            hasWords |= !isEmpty;
            page.Append(part);
        }
        // What is left only scrolls the last page away.
        return [.. pages];
    }

    /// <summary>A number for the two virtues, then the addresses of seven lines.</summary>
    private static Dictionary<int, string[]> ReadQuestions(ReadOnlySpan<byte> program)
    {
        var questions = new Dictionary<int, string[]>();
        for (var i = 0; i < Ultima5TownsArt.QuestionCount; i++)
        {
            var entry = program[(QuestionsAddress + i * QuestionStride)..];
            var lines = new string[Ultima5TownsArt.QuestionLines];
            for (var line = 0; line < lines.Length; line++)
                lines[line] = Text(program, BinaryPrimitives.ReadInt32LittleEndian(entry[((line + 1) * sizeof(int))..]));
            questions.Add(BinaryPrimitives.ReadInt32LittleEndian(entry), lines);
        }
        return questions;
    }

    private static string Text(ReadOnlySpan<byte> from, int at)
    {
        var text = from[at..];
        return Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)]);
    }

    private static string[] Lines(byte[] file) => [.. Encoding.Latin1.GetString(file).TrimEnd('\x1A').Split('\n').Select(line => line.TrimEnd('\r'))];

    private static byte[] Exactly(ReadOnlySpan<byte> content, int length, string name) => content.Length >= length ? content[..length].ToArray() :
        throw new InvalidDataException($"{name} on the FM Towns disc is too short.");
}
