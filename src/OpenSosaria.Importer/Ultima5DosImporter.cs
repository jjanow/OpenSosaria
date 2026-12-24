using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima5DosModule;
using static OpenSosaria.Importer.RetailModuleFiles;
using Index = OpenSosaria.Importer.RetailModuleFiles.Index;

namespace OpenSosaria.Importer;

/// <summary>
/// Imports version 1.16 of Origin's 1988 IBM DOS edition of Ultima V: from an installed copy with all files in one folder, or
/// from two folders for its program and its player's disk. A saved game is left where it is.
/// </summary>
public static class Ultima5DosImporter
{
    private const string Release = "origin-1988-retail-1.16";
    private const string Adapter = "ultima5-dos-retail-files-v1";
    private const string Version = "1.1.0";
    private const string CgaSourcePath = "sources/" + Ultima5DosFile.CgaPackId + "/source.json";
    /// <summary>The program and its data segment, by SHA-256. Other versions have other addresses.</summary>
    private const string Program = "ULTIMA.EXE", ProgramHash = "15cb5666becd9c5171da441a20170c3465d8aef83348a03a678023aef9f64b24";
    private const string Segment = "DATA.OVL", SegmentHash = "da7d10decb8864754d13910e8694c0cb7301b5224f25156730857827f07168c3";
    private const string DriverHash = "93f9c50d836d7abfb62ea14c51bbf9d86b9e4173ae31dd0ea585a742f4802604";
    /// <summary>Where the data segment starts in DATA.OVL, after the list of what the loader relocates.</summary>
    private const int SegmentStart = 16;

    /// <param name="playerDirectory">The folder with the files of the player's disk, when they are not with the program.</param>
    /// <param name="townsDisc">An image of the FM Towns disc, for its graphics and sound.</param>
    public static void Import(string programDirectory, string moduleDirectory, string? playerDirectory = null, string? townsDisc = null)
    {
        var output = Build(ReadInputs(programDirectory, playerDirectory), townsDisc is not null);
        if (townsDisc is not null)
            Ultima5TownsPack.Export(townsDisc, output);
        new RetailModuleFiles(moduleDirectory).Write(output);
    }

    /// <summary>Makes everything again from the player's files and compares it with the module.</summary>
    public static IReadOnlyList<(string Name, int Length)> Verify(string programDirectory, string moduleDirectory, string? playerDirectory = null,
        string? townsDisc = null)
    {
        var inputs = ReadInputs(programDirectory, playerDirectory);
        var files = new RetailModuleFiles(moduleDirectory);
        var hasTowns = Ultima5TownsPresentation.OpenPack(moduleDirectory) is not null;
        if (hasTowns != townsDisc is not null)
            throw new InvalidDataException(hasTowns ? "The module has an FM Towns pack. Give the disc image as well." : "The module has no FM Towns pack.");
        foreach (var (path, expected) in Build(inputs, hasTowns))
        {
            using var actual = files.Open(path);
            var bytes = new byte[actual.Length];
            actual.ReadExactly(bytes);
            if (!bytes.AsSpan().SequenceEqual(expected))
                throw new InvalidDataException($"'{path}' differs from the player's files. Import the module again.");
        }
        // What the game reads must be what the files hold, not only what this importer writes.
        var module = Load(moduleDirectory);
        foreach (var file in Files(inputs))
            if (file.IsArt)
                module.Pictures(file);
            else if (!inputs[file.Name].AsSpan().SequenceEqual(module.OriginalFile(file.Name)))
                throw new InvalidDataException($"{file.Name}: the module differs.");
        return [.. Files(inputs).Select(file => (file.Name, inputs[file.Name].Length)),
            .. townsDisc is null ? [] : Ultima5TownsPack.Verify(townsDisc, moduleDirectory)];
    }

    /// <summary>Refuses a folder that does not hold this version with its player's files.</summary>
    internal static void Check(string directory, string? playerDirectory = null) => ReadInputs(directory, playerDirectory);

    private static Dictionary<string, byte[]> Build(Dictionary<string, byte[]> inputs, bool hasTowns)
    {
        var output = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var file in Files(inputs))
            output.Add(file.ResourcePath, Encode(file, inputs[file.Name]));
        var segment = inputs[Segment].AsSpan(SegmentStart);
        output.Add(DataPath(TextKey), Json(ReadTexts(segment)));
        var tables = ReadTables(segment);
        tables.Add(LogoTurnsTable, ReadLogoTurns(inputs[Ultima5DosFiles.LogoTurnsFile]));
        output.Add(DataPath(TablesKey), Json(tables));
        output.Add(SourcePath, Json(Sources(inputs, Ultima5DosFiles.All)));
        output.Add(PackPath, Json(Pack("rules", Ultima5DosFiles.All)));
        if (HasCga(inputs))
        {
            output.Add(CgaSourcePath, Json(Sources(inputs, Ultima5DosFiles.Cga)));
            output.Add(CgaPackPath, Json(Pack(Ultima5DosFile.CgaPackId, Ultima5DosFiles.Cga)));
        }
        output.Add(ManifestPath, Json(Manifest(HasCga(inputs), hasTowns)));
        return output;
    }

    private static byte[] Encode(Ultima5DosFile file, byte[] content)
    {
        const int fontCharacters = 128;
        // Only the logo of the publisher is not packed.
        byte[] Unpacked() => file.Name == "WD.BIT" ? content : Ultima5DosPictures.Unpack(content);
        try
        {
            return file.Kind switch
            {
                Ultima5DosFileKind.Data => Json(new Dictionary<string, byte[]> { [Ultima5DosFile.ContentField] = content }),
                Ultima5DosFileKind.Pictures => Json(Ultima5DosPictures.Read(Unpacked(), file.IsCga)),
                Ultima5DosFileKind.Letters => Json(Ultima5DosPictures.ReadBits(Unpacked())),
                Ultima5DosFileKind.Tiles => Json(One(Ultima5DosPictures.ReadTiles(Unpacked(), file.IsCga), Ultima5DosPictures.TileSize)),
                Ultima5DosFileKind.Font => Json(One(content, content.Length / fontCharacters)),
                _ => throw new ArgumentOutOfRangeException(nameof(file))
            };
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or IndexOutOfRangeException or InvalidDataException)
        {
            throw new InvalidDataException($"{file.Name} is damaged.", exception);
        }

        static Ultima5Picture[] One(byte[] pixels, int width) => [new(width, width, pixels.Length / width, pixels, null)];
    }

    private static Dictionary<string, string> ReadTexts(ReadOnlySpan<byte> segment)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, address) in Ultima5DosData.Texts)
            Add(name, address, segment);
        foreach (var (name, address, count) in Ultima5DosData.TextLists)
            for (var i = 0; i < count; i++)
            {
                var pointer = BinaryPrimitives.ReadUInt16LittleEndian(segment[(address + i * sizeof(ushort))..]);
                Add(name.Replace("*", i.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal), pointer == 0 ? null : pointer, segment);
            }
        return result;

        // An entry without a text is empty.
        void Add(string name, int? place, ReadOnlySpan<byte> segment)
        {
            if (place is not { } address)
            {
                result.Add(name, "");
                return;
            }
            var length = address < 0 || address >= segment.Length ? -1 : segment[address..].IndexOf((byte)0);
            if (length < 0)
                throw new InvalidDataException($"No text '{name}' at {address:X4}.");
            if (!result.TryAdd(name, Encoding.Latin1.GetString(segment.Slice(address, length))))
                throw new InvalidDataException($"The text name '{name}' is used twice.");
        }
    }

    private static Dictionary<string, byte[]> ReadTables(ReadOnlySpan<byte> segment)
    {
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (name, address, length) in Ultima5DosData.Tables)
        {
            if (address < 0 || length <= 0 || address + length > segment.Length)
                throw new InvalidDataException($"No table '{name}' at {address:X4}.");
            if (!result.TryAdd(name, segment.Slice(address, length).ToArray()))
                throw new InvalidDataException($"The table name '{name}' is used twice.");
        }
        foreach (var (name, _, place) in Ultima5DosData.FilePlaces)
            result.Add("place-" + name, [(byte)place, (byte)(place >> 8)]);
        return result;
    }

    private static string DataPath(string key) => $"data/{key}.json";
    private static bool HasCga(Dictionary<string, byte[]> inputs) => inputs.ContainsKey(Ultima5DosFiles.Cga[0].Name);
    private static IEnumerable<Ultima5DosFile> Files(Dictionary<string, byte[]> inputs) =>
        HasCga(inputs) ? Ultima5DosFiles.All.Concat(Ultima5DosFiles.Cga) : Ultima5DosFiles.All;

    private static IEnumerable<ResourceIndex> Resources(IEnumerable<Ultima5DosFile> files, bool art) =>
        files.Where(file => file.IsArt == art).Select(file => new ResourceIndex(file.Key, file.ResourcePath));

    private static PackManifest Pack(string sources, Ultima5DosFile[] files) => new(sources, [.. Resources(files, art: true)], []);

    private static ModuleManifest Manifest(bool hasCga, bool hasTowns) => new(1, Profile, "ultima5", Profile, "en",
        [.. Resources(Ultima5DosFiles.All, art: false), .. new[] { TextKey, TablesKey }.Select(key => new ResourceIndex(key, DataPath(key)))],
        [new Index(Ultima5DosFile.PackId, PackPath), .. hasCga ? [new Index(Ultima5DosFile.CgaPackId, CgaPackPath)] : (Index[])[],
            .. hasTowns ? [Ultima5TownsPack.PackIndex] : (Index[])[]],
        [new Index("rules", SourcePath), .. hasCga ? [new Index(Ultima5DosFile.CgaPackId, CgaSourcePath)] : (Index[])[],
            .. hasTowns ? [Ultima5TownsPack.SourceIndex] : (Index[])[]],
        Ultima5DosFile.PackId);

    private static SourceManifest Sources(Dictionary<string, byte[]> inputs, Ultima5DosFile[] files) => new("dos", Release, Adapter, Version,
        [.. files.Select(file => new Input(file.Name, file.Id))],
        [.. files.Select(file => new Block(file.Id, inputs[file.Name].Length, Hash(inputs[file.Name]),
            [new Part("encode", inputs[file.Name].Length, Codec: $"ultima5-{file.Kind.ToString().ToLowerInvariant()}-v1", Scope: file.Scope,
                Resources: [file.Key], Blocks: [])]))]);

    private static Dictionary<string, byte[]> ReadInputs(string programDirectory, string? playerDirectory)
    {
        var folders = new[] { programDirectory, playerDirectory }.OfType<string>().Select(folder =>
            Directory.EnumerateFiles(folder).ToLookup(Path.GetFileName, StringComparer.OrdinalIgnoreCase)).ToArray();
        var inputs = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (name, hash) in new[] { (Program, ProgramHash), (Segment, SegmentHash), (Ultima5DosFiles.LogoTurnsFile, DriverHash) })
        {
            inputs.Add(name, Find(name) ?? throw new InvalidDataException($"No {name} in '{programDirectory}'."));
            if (Hash(inputs[name]) != hash)
                throw new InvalidDataException($"{name} does not match version 1.16 of Origin's 1988 IBM DOS edition.");
        }
        // A copy that was set up for one adapter may have none of the CGA's files.
        var hasCga = Ultima5DosFiles.Cga.Any(file => Find(file.Name) is not null);
        foreach (var file in hasCga ? Ultima5DosFiles.All.Concat(Ultima5DosFiles.Cga) : Ultima5DosFiles.All)
        {
            var content = Find(file.Name) ??
                throw new InvalidDataException($"No {file.Name}. The files of the Player disk are needed too.");
            if (file.Length is { } length && content.Length != length)
                throw new InvalidDataException($"{file.Name} must contain {length} bytes; found {content.Length}.");
            inputs.Add(file.Name, content);
        }
        return inputs;

        byte[]? Find(string name) => folders.Select(folder => folder[name].ToArray()).FirstOrDefault(paths => paths.Length > 0) switch
        {
            null => null,
            [var path] => File.ReadAllBytes(path),
            var paths => throw new InvalidDataException($"Expected one {name}; found {paths.Length}.")
        };
    }

    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
}
