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
        var text = Ultima1DosSpaceLayout.Decode(Image()).Text!;

        Assert.Equal(("Lifted", "~~", "Drained"), (text.LiftedOff, text.CountdownSeparator, text.ShieldDrained));
    }

    [Fact]
    public void DecodesTheCommandAndEventLinesThroughTheirTables()
    {
        var lines = Ultima1DosSpaceLayout.Decode(Image()).Text!.Lines!;

        Assert.Equal(Enum.GetValues<Ultima1DosFlightLine>().Length, lines.Count);
        Assert.Equal("Eh?", lines[Ultima1DosFlightLine.Unrecognized]);
        Assert.Equal(" done.  ", lines[Ultima1DosFlightLine.HyperJumpCompleted]);
        Assert.Equal("Stats", lines[Ultima1DosFlightLine.Ztats]);
        Assert.Equal("Ccw", lines[Ultima1DosFlightLine.CounterClockwise]);
        Assert.Equal("Down", lines[Ultima1DosFlightLine.Dive]);
        Assert.Equal("Bottom", lines[Ultima1DosFlightLine.PortBottom]);
    }

    [Fact]
    public void ReadsSpaceRulesWithAndWithoutTheLines()
    {
        var tables = Complete(Ultima1DosSpaceLayout.Decode(Image()));

        Assert.Equal(tables.Text!.Lines, ReadBack(tables).Text!.Lines);
        Assert.Null(ReadBack(tables with { Text = tables.Text with { Lines = null } }).Text!.Lines);
        Assert.Null(ReadBack(tables with { Text = null }).Text);
    }

    [Fact]
    public void RejectsAnEmptyLine()
    {
        var tables = Complete(Ultima1DosSpaceLayout.Decode(Image()));
        var lines = new Dictionary<Ultima1DosFlightLine, string>(tables.Text!.Lines!) { [Ultima1DosFlightLine.Hit] = "" };

        Assert.Throws<InvalidDataException>(() => ReadBack(tables with { Text = tables.Text! with { LiftedOff = "" } }));
        Assert.Throws<InvalidDataException>(() => ReadBack(tables with { Text = tables.Text with { Lines = lines } }));
    }

    // The synthetic image names only a few lines; give the rest placeholder text.
    private static Ultima1ModuleRules.SpaceTables Complete(Ultima1ModuleRules.SpaceTables tables) =>
        tables with
        {
            Text = tables.Text! with
            {
                Lines = Enum.GetValues<Ultima1DosFlightLine>().ToDictionary(line => line,
                    line => tables.Text.Lines![line] is { Length: > 0 } value ? value : line.ToString())
            }
        };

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
        var image = new byte[DataOffset + 0x2600];
        Put(0x0c0f, "Drained");
        Put(0x0f5a, "~~");
        Put(0x0f5d, "Lifted");
        Put(0x0b31, "Eh?");
        Put(0x0cf6, " done.  ");
        Put(0x25d3, "Stats");
        // The arrow and port tables point at their names.
        Put(0x1000, "Ccw");
        Word(0x01c6, 0x1000);
        Put(0x1010, "Down");
        Word(0x01ec, 0x1010);
        Put(0x1020, "Bottom");
        Word(0x0e1e, 0x1020);
        return image;

        void Put(int offset, string value) => Encoding.ASCII.GetBytes(value).CopyTo(image, DataOffset + offset);
        void Word(int offset, int value) => BitConverter.GetBytes((ushort)value).CopyTo(image, DataOffset + offset);
    }
}
