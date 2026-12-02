using System.Globalization;
using System.Text;
using System.Text.Json;

namespace OpenSosaria.Importer;

internal static class RetailCodecs
{
    public const string Text = "applesoft-text";
    public const string Integer = "ascii-integer";
    public const string CommonQuantity = "shop-common-quantity";
    public const string ExtraFoodQuantity = "shop-extra-food-quantity";

    internal static object DecodeText(ReadOnlySpan<byte> bytes)
    {
        if (!bytes.Contains((byte)7))
            return DecodePrintable(bytes);

        var tokens = new List<object>();
        while (!bytes.IsEmpty)
        {
            var bell = bytes.IndexOf((byte)7);
            if (bell < 0)
            {
                tokens.Add(new { text = DecodePrintable(bytes) });
                break;
            }
            if (bell > 0)
                tokens.Add(new { text = DecodePrintable(bytes[..bell]) });
            tokens.Add(new { control = "bell" });
            bytes = bytes[(bell + 1)..];
        }
        return tokens;
    }

    private static string DecodePrintable(ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes)
        {
            if (value is < 32 or > 126)
                throw new InvalidDataException($"Unsupported Applesoft display byte {value}.");
        }
        return Encoding.ASCII.GetString(bytes);
    }

    internal static byte[] Encode(string codec, JsonElement resource, string pointer)
    {
        var value = Resolve(resource, pointer);
        return codec switch
        {
            Text => EncodeText(value),
            Integer => Digits(value.GetInt32()),
            CommonQuantity => Digits(GetCommonQuantity(value)),
            ExtraFoodQuantity => Digits(value[0].GetProperty("quantity").GetInt32() - GetCommonQuantity(value)),
            _ => throw new InvalidDataException($"Unknown retail Akalabeth codec '{codec}'.")
        };
    }

    private static JsonElement Resolve(JsonElement resource, string pointer)
    {
        if (pointer.Length == 0 || pointer[0] != '/')
            throw new InvalidDataException("Missing resource field in the encoding location.");

        foreach (var segment in pointer[1..].Split('/'))
            resource = resource.ValueKind == JsonValueKind.Array
                ? resource[int.Parse(segment, NumberStyles.None, CultureInfo.InvariantCulture)]
                : resource.GetProperty(segment);
        return resource;
    }

    private static byte[] EncodeText(JsonElement value)
    {
        var encoded = new List<byte>();
        if (value.ValueKind == JsonValueKind.String)
        {
            AddPrintable(value.GetString()!);
        }
        else
        {
            foreach (var token in value.EnumerateArray())
            {
                var properties = token.EnumerateObject().ToArray();
                if (properties is [{ Name: "text" }])
                    AddPrintable(properties[0].Value.GetString()!);
                else if (properties is [{ Name: "control" }] && properties[0].Value.GetString() == "bell")
                    encoded.Add(7);
                else
                    throw new InvalidDataException("Unsupported Applesoft display token.");
            }
        }
        return encoded.ToArray();

        void AddPrintable(string text)
        {
            foreach (var character in text)
            {
                if (character is < ' ' or > '~' or '"')
                    throw new InvalidDataException("An Applesoft literal can encode printable ASCII and bell tokens.");
                encoded.Add((byte)character);
            }
        }
    }

    private static byte[] Digits(int value) => value >= 0
        ? Encoding.ASCII.GetBytes(value.ToString(CultureInfo.InvariantCulture))
        : throw new InvalidDataException("An Applesoft integer operand must be nonnegative.");

    private static int GetCommonQuantity(JsonElement offers)
    {
        if (offers.GetArrayLength() != 6)
            throw new InvalidDataException("The retail shop requires six offers.");
        var common = offers[1].GetProperty("quantity").GetInt32();
        for (var slot = 2; slot < offers.GetArrayLength(); slot++)
        {
            if (offers[slot].GetProperty("quantity").GetInt32() != common)
                throw new InvalidDataException("Non-food offers share one quantity operand.");
        }
        return common;
    }
}
