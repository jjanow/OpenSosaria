using System.Collections.ObjectModel;
using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

public abstract record ModuleTextToken
{
    private ModuleTextToken() { }

    public sealed record Text(string Value) : ModuleTextToken;
    public sealed record Control(string Id) : ModuleTextToken;
}

internal sealed class ModuleStrings(ModuleResources resources, string defaultLocale, string locale)
{
    private readonly Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>>> tables = new(StringComparer.Ordinal);

    internal IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> ReadTable(string key)
    {
        if (tables.TryGetValue(key, out var table))
            return table;

        if (key.Split('/') is not ["string-table", "base", var id])
            throw new InvalidDataException($"Invalid default string table reference '{key}'.");

        var entries = resources.Read(key, element => ReadEntries(element, defaultLocale));
        var translationKey = $"string-table/{locale.ToLowerInvariant()}/{id}";
        if (!locale.Equals(defaultLocale, StringComparison.OrdinalIgnoreCase) && resources.Contains(translationKey))
        {
            var translated = resources.Read(translationKey, element => ReadEntries(element, locale));
            foreach (var (entry, value) in translated)
            {
                if (entries.ContainsKey(entry))
                    entries[entry] = value;
            }
        }

        table = new ReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>>(entries);
        tables.Add(key, table);
        return table;
    }

    internal IReadOnlyList<ModuleTextToken> Resolve(JsonElement reference)
    {
        var key = ReadString(reference, "table");
        var entry = ReadString(reference, "entry");
        ValidateFields(reference, "string reference", "table", "entry");
        if (!ReadTable(key).TryGetValue(entry, out var value))
            throw new InvalidDataException($"String table '{key}' is missing entry '{entry}'.");
        return value;
    }

    internal static string ValidateLocale(string locale)
    {
        var parts = locale.Split('-');
        if (!parts[0].All(char.IsAsciiLetter) ||
            parts.Any(part => part.Length is < 1 or > 8 || !part.All(char.IsAsciiLetterOrDigit)))
            throw new InvalidDataException($"Invalid module locale '{locale}'.");
        return locale;
    }

    private static Dictionary<string, IReadOnlyList<ModuleTextToken>> ReadEntries(JsonElement table, string locale)
    {
        if (!ReadString(table, "locale").Equals(locale, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Expected string table locale '{locale}'.");
        var entries = new Dictionary<string, IReadOnlyList<ModuleTextToken>>(StringComparer.Ordinal);
        foreach (var entry in RequiredProperty(table, "entries", JsonValueKind.Object).EnumerateObject())
        {
            if (string.IsNullOrWhiteSpace(entry.Name))
                throw new InvalidDataException("String table entries need a nonempty ID.");
            entries.Add(entry.Name, ReadText(entry.Value));
        }
        ValidateFields(table, "string table", "locale", "entries");
        return entries;
    }

    private static IReadOnlyList<ModuleTextToken> ReadText(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String)
            return Array.AsReadOnly<ModuleTextToken>([new ModuleTextToken.Text(value.GetString()!)]);
        if (value.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("A string table entry needs text or an array of text and control tokens.");

        var tokens = new List<ModuleTextToken>();
        foreach (var token in value.EnumerateArray())
        {
            if (token.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Expected a string table token object.");
            tokens.Add(token.EnumerateObject().ToArray() switch
            {
                [{ Name: "text", Value: { ValueKind: JsonValueKind.String } text }] => new ModuleTextToken.Text(text.GetString()!),
                [{ Name: "control", Value: { ValueKind: JsonValueKind.String } control }] when control.GetString() == "bell"
                    => new ModuleTextToken.Control("bell"),
                _ => throw new InvalidDataException("Unsupported string table token.")
            });
        }
        return tokens.AsReadOnly();
    }
}
