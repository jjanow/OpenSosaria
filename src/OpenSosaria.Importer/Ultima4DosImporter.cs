using System.Security.Cryptography;
using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima4DosModule;
using static OpenSosaria.Importer.RetailModuleFiles;
using Index = OpenSosaria.Importer.RetailModuleFiles.Index;

namespace OpenSosaria.Importer;

/// <summary>
/// Imports Origin's 1987 IBM DOS edition of Ultima IV: from the folder of the original disk, whose AVATAR.FLS holds the
/// player's files, or from an installed copy where they stand on their own.
/// </summary>
public static partial class Ultima4DosImporter
{
    private const string Release = "origin-1987-retail";
    private const string Adapter = "ultima4-dos-retail-files-v1";
    private const string Version = "1.1.0";
    private const string Archive = "AVATAR.FLS";
    private const string GameProgram = "AVATAR.EXE", TitleProgram = "TITLE.EXE";

    /// <summary>
    /// The programs with their packed data expanded, by SHA-256. This names the edition whatever stands around the
    /// packed data, which other releases of the same program changed.
    /// </summary>
    private static readonly Dictionary<string, string> Programs = new()
    {
        [GameProgram] = "3b0b08005575e5ecec1eec2f10f3d02c44b63bf627df1b56a9b179e2d87ecf41",
        [TitleProgram] = "b838f285ac0d44347e346f67ad8ac5b44145f70eef10ac812a2d6d1f6c7baa39"
    };

    /// <param name="playerDirectory">
    /// Where the player's files are when they are not with the program. They come before those of AVATAR.FLS, so that a saved
    /// game can be taken along.
    /// </param>
    /// <param name="amigaDisk">An IPF or ADF image of the 1988 Amiga edition, for its art.</param>
    public static void Import(string programDirectory, string moduleDirectory, string? playerDirectory = null, string? amigaDisk = null)
    {
        var inputs = ReadInputs(programDirectory, playerDirectory, out var programs);
        var output = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var file in Files(inputs))
            output.Add(file.ResourcePath, Json(Decode(file, inputs[file.Name])));
        foreach (var (key, value) in ProgramData(programs))
            output.Add(ProgramPath(key), value);
        output.Add(SourcePath, Json(Sources(inputs)));
        output.Add(PackPath, Json(Pack()));
        if (HasCga(inputs))
        {
            output.Add(CgaSourcePath, Json(CgaSources(inputs)));
            output.Add(CgaPackPath, Json(CgaPack()));
        }
        if (amigaDisk is not null)
            Ultima4AmigaPack.Export(amigaDisk, output);
        output.Add(ManifestPath, Json(Manifest(HasCga(inputs), amigaDisk is not null)));
        new RetailModuleFiles(moduleDirectory).Write(output);
    }

    /// <summary>
    /// Compares every resource with the player's files: files kept whole are put together again, art is decoded again.
    /// </summary>
    public static IReadOnlyList<(string Name, int Length)> Verify(string programDirectory, string moduleDirectory,
        string? playerDirectory = null, string? amigaDisk = null)
    {
        var inputs = ReadInputs(programDirectory, playerDirectory, out var programs);
        var files = new RetailModuleFiles(moduleDirectory);
        var module = Load(moduleDirectory);
        var hasAmiga = Ultima4AmigaPresentation.Load(moduleDirectory) is not null;
        if (hasAmiga != amigaDisk is not null)
            throw new InvalidDataException(hasAmiga ? "The module has an Amiga pack. Give the Amiga disk image as well." :
                "The module has no Amiga pack.");
        Require(files.ReadJson<ModuleManifest>(ManifestPath), Manifest(HasCga(inputs), hasAmiga), "module manifest");
        Require(files.ReadJson<PackManifest>(PackPath), Pack(), "DOS pack");
        Require(files.ReadJson<SourceManifest>(SourcePath), Sources(inputs), "source manifest");
        if (HasCga(inputs))
        {
            Require(files.ReadJson<PackManifest>(CgaPackPath), CgaPack(), "CGA pack");
            Require(files.ReadJson<SourceManifest>(CgaSourcePath), CgaSources(inputs), "CGA source manifest");
        }
        foreach (var file in Files(inputs))
        {
            var (actual, expected) = file.IsArt ? (module.Fields(file)[Ultima4DosFile.PixelsField],
                Ultima4DosPictures.Decode(file, inputs[file.Name])) : (module.OriginalFile(file.Name)!, inputs[file.Name]);
            if (!actual.AsSpan().SequenceEqual(expected))
                throw new InvalidDataException(
                    $"{file.Name}: the module differs at offset {expected.AsSpan().CommonPrefixLength(actual)}.");
        }
        foreach (var (key, expected) in ProgramData(programs))
        {
            using var actual = files.Open(ProgramPath(key));
            var bytes = new byte[actual.Length];
            actual.ReadExactly(bytes);
            if (!bytes.AsSpan().SequenceEqual(expected))
                throw new InvalidDataException($"'{key}' differs from the player's program. Import the module again.");
        }
        return [.. Files(inputs).Select(file => (file.Name, inputs[file.Name].Length)),
            .. amigaDisk is null ? [] : Ultima4AmigaPack.Verify(amigaDisk, moduleDirectory)];
    }

    private static Dictionary<string, byte[]> Decode(Ultima4DosFile file, byte[] content)
    {
        if (file.IsArt)
            return new() { [Ultima4DosFile.PixelsField] = Ultima4DosPictures.Decode(file, content) };
        var fields = file.Split(content);
        Validate(file, fields);
        return fields;
    }

    /// <summary>Refuses a file of the right length that cannot be what its name says.</summary>
    internal static void Validate(Ultima4DosFile file, IReadOnlyDictionary<string, byte[]> fields)
    {
        const int mapSize = 32, groundSize = 11, personLength = 288, personNumbers = 3, personTexts = 12;
        var valid = file.Kind switch
        {
            Ultima4DosFileKind.Place => fields["columns"].Concat(fields["rows"]).All(place => place < mapSize),
            Ultima4DosFileKind.Talk => fields["people"].Chunk(personLength)
                .All(person => person.Skip(personNumbers).Count(value => value == 0) >= personTexts),
            // Nobody is placed on the shrine: its first bytes are not places.
            Ultima4DosFileKind.Ground or Ultima4DosFileKind.DungeonCamp => file.Name == "SHRINE.CON" ||
                new[] { "creatureColumns", "creatureRows", "memberColumns", "memberRows" }
                    .All(name => fields[name].All(place => place < groundSize)),
            Ultima4DosFileKind.Party => new Ultima4Party(fields["party"]).Size <= Ultima4Party.MaximumMembers,
            _ => true
        };
        if (!valid)
            throw new InvalidDataException($"{file.Name} is damaged.");
    }

    private static Dictionary<string, byte[]> ProgramData(Dictionary<string, byte[]> programs)
    {
        var game = programs[GameProgram].AsSpan(Ultima4DosText.DataStart);
        var title = programs[TitleProgram].AsSpan(Ultima4DosTitleText.DataStart);
        return new()
        {
            [GameTextKey] = Json(Ultima4DosText.Read(game, Ultima4DosText.All)),
            [GameTablesKey] = Json(Ultima4DosTables.Read(game, Ultima4DosTables.All)),
            [TitleTextKey] = Json(Ultima4DosText.Read(title, Ultima4DosTitleText.Texts)),
            [TitleTablesKey] = Json(Ultima4DosTables.Read(title, Ultima4DosTitleText.Tables))
        };
    }

    private static string ProgramPath(string key) => $"data/{key}.json";

    private static ModuleManifest Manifest(bool hasCga, bool hasAmiga) => new(1, Profile, "ultima4", Profile, "en",
        [
            .. Resources(art: false),
            .. new[] { GameTextKey, GameTablesKey, TitleTextKey, TitleTablesKey }.Select(key => new ResourceIndex(key, ProgramPath(key)))
        ],
        [
            new Index(Ultima4DosFile.PackId, PackPath), .. hasCga ? [new Index(Ultima4DosFile.CgaPackId, CgaPackPath)] : (Index[])[],
            .. hasAmiga ? [Ultima4AmigaPack.PackIndex] : (Index[])[]
        ],
        [
            new Index("rules", SourcePath), .. hasCga ? [new Index(Ultima4DosFile.CgaPackId, CgaSourcePath)] : (Index[])[],
            .. hasAmiga ? [Ultima4AmigaPack.SourceIndex] : (Index[])[]
        ],
        Ultima4DosFile.PackId);

    private static PackManifest Pack() => new("rules", [.. Resources(art: true)], []);

    private static IEnumerable<ResourceIndex> Resources(bool art) => Ultima4DosFiles.All
        .Where(file => file.IsArt == art).Select(file => new ResourceIndex(file.Key, file.ResourcePath));

    private static SourceManifest Sources(Dictionary<string, byte[]> inputs) => Sources(inputs, Ultima4DosFiles.All);

    private static SourceManifest Sources(Dictionary<string, byte[]> inputs, Ultima4DosFile[] files) => new("dos", Release, Adapter, Version,
        [.. files.Select(file => new Input(file.Name, file.Id))],
        [.. files.Select(file => new Block(file.Id, inputs[file.Name].Length, Hash(inputs[file.Name]), Recipe(file, inputs[file.Name].Length)))]);

    private static Part[] Recipe(Ultima4DosFile file, int length) =>
        [new("encode", length, Codec: $"ultima4-{file.Kind.ToString().ToLowerInvariant()}-v1", Scope: file.Scope,
            Resources: [file.Key], Blocks: [])];

    /// <summary>Refuses a folder that does not hold the retail edition with its player's files.</summary>
    internal static void Check(string directory, string? playerDirectory = null) => ReadInputs(directory, playerDirectory, out _);

    private static Dictionary<string, byte[]> ReadInputs(string programDirectory, string? playerDirectory,
        out Dictionary<string, byte[]> programs)
    {
        var program = Names(programDirectory);
        var player = playerDirectory is null ? null : Names(playerDirectory);
        programs = new(StringComparer.Ordinal);
        foreach (var (name, sha256) in Programs)
        {
            var image = Ultima4DosProgram.Expand(Loose(program, name) ?? throw new InvalidDataException($"No {name} in '{programDirectory}'."));
            if (Hash(image) != sha256)
                throw new InvalidDataException($"{name} does not match Origin's 1987 IBM DOS edition.");
            programs.Add(name, image);
        }
        // A file in the archive is as Origin made it. The same name beside it may be a game that was played.
        var archive = Loose(program, Archive) is { } packed ? Ultima4DosArchive.Read(packed) : [];
        // A copy that was set up for another adapter may have none of the CGA's files.
        var hasCga = Ultima4DosFiles.Cga.Any(file => Find(file) is not null);
        return Ultima4DosFiles.All.Concat(hasCga ? Ultima4DosFiles.Cga : []).ToDictionary(file => file.Name, file =>
        {
            var content = Find(file) ??
                throw new InvalidDataException($"No {file.Name}. The files of the Player disk are needed too.");
            return file.Length is not { } length || content.Length == length ? content :
                throw new InvalidDataException($"{file.Name} must contain {length} bytes; found {content.Length}.");
        });

        byte[]? Find(Ultima4DosFile file) => (player is null ? null : Loose(player, file.Name)) ??
            archive.GetValueOrDefault(file.Name) ?? Loose(program, file.Name);

        static ILookup<string?, string> Names(string directory) =>
            Directory.EnumerateFiles(directory).ToLookup(Path.GetFileName, StringComparer.OrdinalIgnoreCase);

        static byte[]? Loose(ILookup<string?, string> folder, string name) => folder[name].ToArray() switch
        {
            [] => null,
            [var path] => File.ReadAllBytes(path),
            var paths => throw new InvalidDataException($"Expected one {name}; found {paths.Length}.")
        };
    }

    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static void Require<T>(T actual, T expected, string name)
    {
        if (!Json(actual).AsSpan().SequenceEqual(Json(expected)))
            throw new InvalidDataException($"Unexpected Ultima IV DOS {name}. Import the module again.");
    }

    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
}
