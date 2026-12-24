using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

internal sealed class ModuleResources
{
    private readonly string root;
    private readonly Dictionary<string, string> paths = new(StringComparer.Ordinal);

    internal ModuleResources(string root, Dictionary<string, JsonElement> index, string directory = "data/")
    {
        this.root = root;
        var indexedPaths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, resource) in index)
        {
            var path = ReadString(resource, "path");
            ModulePaths.Validate(path);
            if (!path.StartsWith(directory, StringComparison.Ordinal))
                throw new InvalidDataException($"Module resource '{key}' must be under {directory}.");
            if (!indexedPaths.Add(path))
                throw new InvalidDataException($"Duplicate module index path '{path}'.");
            ValidateFields(resource, "resource index", "key", "path");
            paths.Add(key, path);
        }
    }

    internal bool Contains(string key) => paths.ContainsKey(key);

    /// <summary>Opens a resource that is not JSON, such as sound. The caller closes it.</summary>
    internal FileStream Open(string key) => paths.TryGetValue(key, out var path) ? ModulePaths.Open(root, path) :
        throw new InvalidDataException($"Missing module resource '{key}'.");

    internal T Read<T>(string key, Func<JsonElement, T> read)
    {
        if (!paths.TryGetValue(key, out var path))
            throw new InvalidDataException($"Missing module resource '{key}'.");

        try
        {
            using var file = ModulePaths.Open(root, path);
            return ReadJson(file, "resource", read);
        }
        catch (InvalidDataException exception)
        {
            throw new InvalidDataException($"Resource '{key}': {exception.Message}", exception);
        }
    }
}
