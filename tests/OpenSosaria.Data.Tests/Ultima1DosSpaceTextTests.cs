using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSosaria.Data.Tests;

/// <summary>SPACE's message lines in the space rules (docs/re/ultima1/space-flight.md#launch-and-the-sector-chart).</summary>
public sealed class Ultima1DosSpaceTextTests : IDisposable
{
    private const int DataOffset = 0x72d0;
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("opensosaria-ultima1-space-text-");

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [Fact]
    public void DecodesTheCountdownAndDeathLinesFromTheDataSegment()
    {
        var text = Ultima1DosSpaceLayout.Decode(Image()).Text;

        Assert.Equal(new Ultima1DosSpaceText("Lifted", "~~", "Drained"), text);
    }

    [Fact]
    public void ReadsSpaceRulesWithAndWithoutTheLines()
    {
        var tables = Ultima1DosSpaceLayout.Decode(Image());

        Assert.Equal(tables.Text, ReadBack(tables).Text);
        Assert.Null(ReadBack(tables with { Text = null }).Text);
    }

    [Fact]
    public void RejectsAnEmptyLine()
    {
        var tables = Ultima1DosSpaceLayout.Decode(Image());

        Assert.Throws<InvalidDataException>(() => ReadBack(tables with { Text = tables.Text! with { LiftedOff = "" } }));
    }

    public void Dispose() => root.Delete(recursive: true);

    private Ultima1ModuleRules.SpaceTables ReadBack(Ultima1ModuleRules.SpaceTables tables)
    {
        Directory.CreateDirectory(Path.Combine(root.FullName, "data"));
        File.WriteAllBytes(Path.Combine(root.FullName, "data/space.json"),
            JsonSerializer.SerializeToUtf8Bytes(tables, WriteOptions));
        using var index = JsonDocument.Parse(
            $$"""{"key":"{{Ultima1ModuleRules.SpaceKey}}","path":"data/space.json"}""");
        var resources = new ModuleResources(root.FullName,
            new Dictionary<string, JsonElement> { [Ultima1ModuleRules.SpaceKey] = index.RootElement.Clone() });
        return Ultima1ModuleRules.ReadSpaceTables(resources);
    }

    // Zero pixel words decode as empty obstacle cells; the strings sit where the retail SPACE.EXE keeps its lines.
    private static byte[] Image()
    {
        var image = new byte[DataOffset + 0x0f80];
        Put(0x0c0f, "Drained");
        Put(0x0f5a, "~~");
        Put(0x0f5d, "Lifted");
        return image;

        void Put(int offset, string value) => Encoding.ASCII.GetBytes(value).CopyTo(image, DataOffset + offset);
    }
}
