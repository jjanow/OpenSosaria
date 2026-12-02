using System.Text.Json;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

public static class ModuleRules
{
    private const int SupportedFormatVersion = 1;

    /// <summary>Resolves the rules profile and checks its required keys in the module manifest.</summary>
    public static RulesProfile Read(Stream manifest) => ReadJson(manifest, "module", root => ReadProfile(root, out _));

    internal static RulesProfile ReadProfile(JsonElement root, out Dictionary<string, JsonElement> resources)
    {
        var version = RequiredProperty(root, "formatVersion", JsonValueKind.Number);
        if (!version.TryGetInt32(out var versionNumber) || versionNumber != SupportedFormatVersion)
        {
            throw new InvalidDataException(
                $"Unsupported module formatVersion '{version.GetRawText()}'. Supported version is {SupportedFormatVersion}.");
        }

        var profile = RulesProfile.Resolve(ReadString(root, "rulesProfile"), ReadString(root, "game"));
        resources = ReadResourceIndex(root);
        foreach (var required in profile.RequiredResources)
        {
            if (!resources.ContainsKey(required))
            {
                throw new InvalidDataException($"Rules profile '{profile.Id}' requires resource '{required}'.");
            }
        }

        return profile;
    }

    internal static Dictionary<string, JsonElement> ReadResourceIndex(JsonElement manifest)
    {
        var resources = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var resource in RequiredProperty(manifest, "resources", JsonValueKind.Array).EnumerateArray())
        {
            var key = ReadString(resource, "key");
            if (key.Split('/') is not [var kind, var bank, var id] ||
                !IsKeyComponent(kind) || !IsKeyComponent(bank) || !IsKeyComponent(id))
            {
                throw new InvalidDataException($"Invalid resource key '{key}'.");
            }
            if (!resources.TryAdd(key, resource))
            {
                throw new InvalidDataException($"Duplicate resource key '{key}'.");
            }
        }

        return resources;
    }

    /// <summary>Reads the opening shop rule table and starts a shop for the accepted character.</summary>
    public static AkalabethOpeningShop ReadOpeningShop(Stream ruleTable, RulesProfile profile, AkalabethCharacterCreation creation)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile.CreateOpeningShop(creation, ReadJson(ruleTable, "opening shop", ReadOffers));
    }

    internal static List<AkalabethShopOffer> ReadOffers(JsonElement table)
    {
        List<AkalabethShopOffer> offers = [];
        foreach (var offer in RequiredProperty(table, "offers", JsonValueKind.Array).EnumerateArray())
        {
            var itemKey = ReadString(offer, "item");
            if (itemKey.Split('/') is not ["item", var bank, var id] || !IsKeyComponent(bank) || !IsKeyComponent(id))
            {
                throw new InvalidDataException($"Invalid shop item key '{itemKey}'.");
            }

            offers.Add(new(itemKey, ReadPositiveInteger(offer, "price"), ReadPositiveInteger(offer, "quantity"),
                offer.TryGetProperty("requiredClass", out _) ? ReadShopClass(offer) : null));
            ValidateFields(offer, "shop", "item", "price", "quantity", "requiredClass");
        }
        ValidateFields(table, "shop", "offers");
        return offers;
    }

    internal static T ReadJson<T>(Stream stream, string description, Func<JsonElement, T> read)
    {
        try
        {
            using var document = JsonDocument.Parse(stream, new JsonDocumentOptions { AllowDuplicateProperties = false });
            return read(document.RootElement);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new InvalidDataException($"Invalid {description} JSON. {exception.Message}", exception);
        }
    }

    private static int ReadPositiveInteger(JsonElement element, string name)
    {
        if (!RequiredProperty(element, name, JsonValueKind.Number).TryGetInt32(out var value) || value <= 0)
        {
            throw new InvalidDataException($"Shop property '{name}' must be a positive integer.");
        }
        return value;
    }

    private static AkalabethClass ReadShopClass(JsonElement offer) => ReadString(offer, "requiredClass") switch
    {
        "fighter" => AkalabethClass.Fighter,
        "mage" => AkalabethClass.Mage,
        var value => throw new InvalidDataException($"Unknown shop class '{value}'.")
    };

    internal static void ValidateFields(JsonElement element, string description, params string[] names)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!names.Contains(property.Name, StringComparer.Ordinal) &&
                (property.Name != "extensions" || property.Value.ValueKind != JsonValueKind.Object))
            {
                throw new InvalidDataException($"Invalid {description} property '{property.Name}'.");
            }
        }
    }

    internal static string ReadString(JsonElement element, string name)
    {
        var value = RequiredProperty(element, name, JsonValueKind.String).GetString()!;
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException($"Module property '{name}' must be nonempty.");
        }
        return value;
    }

    internal static JsonElement RequiredProperty(JsonElement element, string name, JsonValueKind kind)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(name, out var property) || property.ValueKind != kind)
        {
            throw new InvalidDataException($"Module property '{name}' must be a JSON {kind.ToString().ToLowerInvariant()}.");
        }
        return property;
    }

    internal static bool IsKeyComponent(string component) =>
        component.Length > 0 && component.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_');
}
