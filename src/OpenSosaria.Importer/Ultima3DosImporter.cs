using System.Security.Cryptography;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima3DosModule;
using static OpenSosaria.Importer.RetailModuleFiles;
using Index = OpenSosaria.Importer.RetailModuleFiles.Index;

namespace OpenSosaria.Importer;

/// <summary>Imports data from the files of Origin's 1987 IBM DOS retail disk.</summary>
public static class Ultima3DosImporter
{
    private const string Release = "origin-1987-retail";
    private const string Adapter = "ultima3-dos-retail-files-v1";
    private const string Version = "1.0.0";
    private const string DungeonProgram = "DUNGEON.DAT";
    private static readonly (string Name, int Length, string Sha256) Game =
        ("EXODUS.COM", 44234, "c8ea42099976b020971307968cfb00ac15e1d4eaef407607219688d9133098cc");
    private static readonly (string Name, int Length, string Sha256) Startup =
        ("BOOTUP.COM", 19572, "4202e62643c2862bd314261fcbc9a00a3f306a9d657fcff9d6728f85872b0c98");
    private static readonly (string Name, int Length, string Sha256) Title =
        ("ULTIMA.COM", 36692, "4f01d042a23a78d49b787d9bd6f69e66e6e81c41fb8efc4f0e9e77cf36541d71");

    /// <summary>One file rebuilt from the module and compared with the player's copy.</summary>
    public sealed record FileVerification(string Name, int Length, bool ContainsOpaqueRanges);

    /// <param name="amigaDisk">An IPF or ADF image of the 1986 Amiga edition, for its art, music and effects.</param>
    public static void Import(string programDirectory, string moduleDirectory, string? amigaDisk = null)
    {
        var inputs = ReadInputs(programDirectory, out var programs);
        var output = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var blocks = new List<Block>();
        foreach (var file in Ultima3DosFiles.All)
        {
            output.Add(file.ResourcePath, Json(file.Decode(inputs[file.Name])));
            blocks.Add(new(file.Id, file.Length, Hash(inputs[file.Name]), Recipe(file)));
        }
        foreach (var (key, value) in ProgramData(programs))
            output.Add(ProgramPath(key), value);
        output.Add(SourcePath, Json(new SourceManifest("dos", Release, Adapter, Version, InputIndex(), [.. blocks])));
        output.Add(PackPath, Json(Pack()));
        if (amigaDisk is not null)
            Ultima3AmigaPack.Export(amigaDisk, output);
        output.Add(ManifestPath, Json(Manifest(amigaDisk is not null)));
        new RetailModuleFiles(moduleDirectory).Write(output);
    }

    /// <summary>Rebuilds every data file from the module and compares it, and the program data, with the player's files.</summary>
    public static IReadOnlyList<FileVerification> Verify(string programDirectory, string moduleDirectory,
        string? amigaDisk = null)
    {
        var inputs = ReadInputs(programDirectory, out var programs);
        var files = new RetailModuleFiles(moduleDirectory);
        var module = Load(moduleDirectory);
        var hasAmiga = Ultima3AmigaPresentation.Load(moduleDirectory) is not null;
        if (hasAmiga != amigaDisk is not null)
            throw new InvalidDataException(hasAmiga ? "The module has an Amiga pack. Give the Amiga disk image as well." :
                "The module has no Amiga pack.");
        Require(files.ReadJson<ModuleManifest>(ManifestPath), Manifest(hasAmiga), "module manifest");
        Require(files.ReadJson<PackManifest>(PackPath), Pack(), "DOS pack");
        var source = files.ReadJson<SourceManifest>(SourcePath);
        Require(source, new SourceManifest("dos", Release, Adapter, Version, InputIndex(),
            [.. Ultima3DosFiles.All.Select(file => new Block(file.Id, file.Length, Hash(inputs[file.Name]), Recipe(file)))]),
            "source manifest");
        foreach (var file in Ultima3DosFiles.All)
        {
            var rebuilt = module.OriginalFile(file.Name)!;
            var difference = inputs[file.Name].AsSpan().CommonPrefixLength(rebuilt);
            if (difference != file.Length)
                throw new InvalidDataException($"{file.Name}: reconstructed bytes differ at offset {difference}.");
        }
        foreach (var (key, expected) in ProgramData(programs))
        {
            using var actual = files.Open(ProgramPath(key));
            var bytes = new byte[actual.Length];
            actual.ReadExactly(bytes);
            if (!bytes.AsSpan().SequenceEqual(expected))
                throw new InvalidDataException($"'{key}' differs from the player's program. Import the module again.");
        }
        return [.. Ultima3DosFiles.All.Select(file => new FileVerification(file.Name, file.Length, file.Name == DungeonProgram)),
            .. amigaDisk is null ? [] : Ultima3AmigaPack.Verify(amigaDisk, moduleDirectory)];
    }

    private static Dictionary<string, byte[]> ProgramData(Dictionary<string, byte[]> programs) => new()
    {
        [GameTextKey] = Json(Ultima3DosText.Read(programs[Game.Name], Ultima3DosText.All)),
        [GameTablesKey] = Json(Ultima3DosTables.Read(programs[Game.Name], Ultima3DosTables.All)),
        [StartupTextKey] = Json(Ultima3DosStartupText.Read(programs[Startup.Name])),
        [TitleTablesKey] = Json(Ultima3DosTables.Read(programs[Title.Name], Ultima3DosStartupText.TitleTables))
    };

    private static string ProgramPath(string key) => $"data/{key}.json";

    private static ModuleManifest Manifest(bool hasAmiga) => new(1, Profile, "ultima3", Profile, "en",
        [
            .. Resources(art: false),
            .. new[] { GameTextKey, GameTablesKey, StartupTextKey, TitleTablesKey }
                .Select(key => new ResourceIndex(key, ProgramPath(key)))
        ],
        [new Index(Ultima3DosFile.PackId, PackPath), .. hasAmiga ? [Ultima3AmigaPack.PackIndex] : Array.Empty<Index>()],
        [new Index("rules", SourcePath), .. hasAmiga ? [Ultima3AmigaPack.SourceIndex] : Array.Empty<Index>()],
        Ultima3DosFile.PackId);

    private static PackManifest Pack() => new("rules", [.. Resources(art: true)], []);

    private static IEnumerable<ResourceIndex> Resources(bool art) => Ultima3DosFiles.All
        .Where(file => file.IsArt == art).Select(file => new ResourceIndex(file.Key, file.ResourcePath));

    private static Input[] InputIndex() => [.. Ultima3DosFiles.All.Select(file => new Input(file.Name, file.Id))];

    private static Part[] Recipe(Ultima3DosFile file) =>
        [new("encode", file.Length, Codec: $"ultima3-{file.Kind.ToString().ToLowerInvariant()}-v1", Scope: file.Scope,
            Resources: [file.Key], Blocks: [])];

    /// <summary>Refuses a folder that does not hold the retail edition.</summary>
    internal static void Check(string directory) => ReadInputs(directory, out _);

    private static Dictionary<string, byte[]> ReadInputs(string directory, out Dictionary<string, byte[]> programs)
    {
        var folder = Directory.EnumerateFiles(directory).ToLookup(Path.GetFileName, StringComparer.OrdinalIgnoreCase);
        programs = new(StringComparer.Ordinal);
        foreach (var (name, length, sha256) in new[] { Game, Startup, Title })
        {
            var program = Read(name, length);
            if (Hash(program) != sha256)
                throw new InvalidDataException($"{name} does not match Origin's 1987 IBM DOS retail edition.");
            programs.Add(name, program);
        }
        return Ultima3DosFiles.All.ToDictionary(file => file.Name, file => Read(file.Name, file.Length));

        byte[] Read(string name, int length)
        {
            var paths = folder[name].ToArray();
            if (paths.Length != 1)
                throw new InvalidDataException($"Expected one {name}; found {paths.Length}.");
            var bytes = File.ReadAllBytes(paths[0]);
            return bytes.Length == length ? bytes :
                throw new InvalidDataException($"{name} must contain {length} bytes; found {bytes.Length}.");
        }
    }

    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static void Require<T>(T actual, T expected, string name)
    {
        if (!Json(actual).AsSpan().SequenceEqual(Json(expected)))
            throw new InvalidDataException($"Unexpected Ultima III DOS {name}. Import the module again.");
    }

    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
}
