using System.Text.Json;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

public static class ModuleRules
{
    private const int SupportedFormatVersion = 1;

    /// <summary>Resolves the rules profile and checks its required keys in the module manifest.</summary>
    public static RulesProfile Read(Stream manifest)
    {
        try
        {
            using var document = JsonDocument.Parse(manifest, new JsonDocumentOptions
            {
                AllowDuplicateProperties = false
            });
            var root = document.RootElement;
            var version = RequiredProperty(root, "formatVersion", JsonValueKind.Number);
            if (!version.TryGetInt32(out var versionNumber) || versionNumber != SupportedFormatVersion)
            {
                throw new InvalidDataException(
                    $"Unsupported module formatVersion '{version.GetRawText()}'. Supported version is {SupportedFormatVersion}.");
            }

            var profile = RulesProfile.Resolve(ReadString(root, "rulesProfile"), ReadString(root, "game"));
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var resource in RequiredProperty(root, "resources", JsonValueKind.Array).EnumerateArray())
            {
                var key = ReadString(resource, "key");
                if (key.Split('/') is not [var kind, var bank, var id] ||
                    !IsKeyComponent(kind) || !IsKeyComponent(bank) || !IsKeyComponent(id))
                {
                    throw new InvalidDataException($"Invalid resource key '{key}'.");
                }
                if (!keys.Add(key))
                {
                    throw new InvalidDataException($"Duplicate resource key '{key}'.");
                }
            }

            foreach (var required in profile.RequiredResources)
            {
                if (!keys.Contains(required))
                {
                    throw new InvalidDataException($"Rules profile '{profile.Id}' requires resource '{required}'.");
                }
            }

            return profile;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new InvalidDataException($"Invalid module JSON. {exception.Message}", exception);
        }
    }

    private static string ReadString(JsonElement element, string name)
    {
        var value = RequiredProperty(element, name, JsonValueKind.String).GetString()!;
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException($"Module property '{name}' must be nonempty.");
        }
        return value;
    }

    private static JsonElement RequiredProperty(JsonElement element, string name, JsonValueKind kind)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(name, out var property) || property.ValueKind != kind)
        {
            throw new InvalidDataException($"Module property '{name}' must be a JSON {kind.ToString().ToLowerInvariant()}.");
        }
        return property;
    }

    private static bool IsKeyComponent(string component) =>
        component.Length > 0 && component.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_');
}
