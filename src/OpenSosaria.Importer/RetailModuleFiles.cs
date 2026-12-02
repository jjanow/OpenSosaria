using System.Text.Json;
using System.Text.Json.Serialization;
using OpenSosaria.Data;

namespace OpenSosaria.Importer;

internal sealed class RetailModuleFiles(string directory)
{
    internal const string ManifestPath = "module.json";
    internal const string SourceDirectory = "sources/rules/";
    internal const string SourcePath = SourceDirectory + "source.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    private readonly string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));

    internal static byte[] Json<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions);

    internal static JsonElement JsonValue<T>(T value) => JsonSerializer.SerializeToElement(value, JsonOptions);

    internal T ReadJson<T>(string path)
    {
        using var input = Open(path);
        return DecodeJson<T>(input);
    }

    internal static T DecodeJson<T>(Stream input) => JsonSerializer.Deserialize<T>(input, JsonOptions) ??
        throw new InvalidDataException("Missing JSON document.");

    internal FileStream Open(string path) => ModulePaths.Open(root, path);

    internal void Write(Dictionary<string, byte[]> files)
    {
        Directory.CreateDirectory(root);
        ModulePaths.RejectLink(root);
        if (Directory.EnumerateFileSystemEntries(root).Any())
            throw new InvalidDataException("The module output directory must be empty.");

        // Publish the entry point after writing its resources and source recipes.
        foreach (var path in files.Keys.Where(path => path != ManifestPath).Order(StringComparer.Ordinal))
            WriteFile(path);
        WriteFile(ManifestPath);

        void WriteFile(string path)
        {
            var destination = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            output.Write(files[path]);
        }
    }

    internal sealed record ModuleManifest(int FormatVersion, string Id, string Game, string RulesProfile,
        string DefaultLocale, ResourceIndex[] Resources, Index[] PresentationPacks, Index[] SourceSets,
        string? DefaultPresentationPack = null);
    internal sealed record ResourceIndex(string Key, string Path);
    internal sealed record Index(string Id, string Path);

    internal sealed record SourceManifest(string Platform, string Release, string Adapter, string ImporterVersion,
        Input[] Inputs, Block[] Blocks, JsonElement? Extensions = null);
    internal sealed record Input(string Name, string Block);
    internal sealed record Block(string Id, int Length, string Sha256, Part[] Parts);
    internal sealed record Part(string Kind, int Length, string? Path = null, string? Block = null, int? Offset = null,
        string? Codec = null, string? Scope = null, string[]? Resources = null, string[]? Blocks = null, string? Metadata = null);
}
