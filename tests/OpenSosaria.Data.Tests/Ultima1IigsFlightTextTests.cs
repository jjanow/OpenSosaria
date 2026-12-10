using System.Text.Json;

namespace OpenSosaria.Data.Tests;

/// <summary>The Vitesse pack's flight text table (docs/re/ultima1/space-flight.md, "Vitesse flight lines").</summary>
public sealed class Ultima1IigsFlightTextTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("opensosaria-ultima1-iigs-flight-text-");

    public void Dispose() => root.Delete(recursive: true);

    // A module holding only the Vitesse pack's flight text table, each piece named after its line.
    private Ultima1IigsPresentation Pack(Action<Dictionary<string, string>>? change = null)
    {
        var text = Enum.GetNames<Ultima1IigsFlightLine>().ToDictionary(name => name, name => name);
        change?.Invoke(text);
        Write("module.json", new
        {
            presentationPacks = new[] { new { id = "iigs-vitesse", path = "packs/iigs-vitesse/pack.json" } }
        });
        Write("packs/iigs-vitesse/pack.json", new
        {
            sourceSet = "iigs-vitesse",
            resources = new[] { new { key = "table/iigs/flight-text", path = "packs/iigs-vitesse/flight-text.json" } },
            bindings = new Dictionary<string, string> { ["flight-text"] = "table/iigs/flight-text" }
        });
        Write("packs/iigs-vitesse/flight-text.json", text);
        return Ultima1IigsPresentation.Load(root.FullName)!;
    }

    private void Write(string path, object value)
    {
        var file = Path.Combine(root.FullName, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(value));
    }

    [Fact]
    public void ReadsEveryLine()
    {
        var text = Pack(lines => lines["Attack"] = "Attack ").ReadFlightText();

        Assert.Equal(Enum.GetValues<Ultima1IigsFlightLine>().Length, text.Count);
        Assert.Equal("Attack ", text[Ultima1IigsFlightLine.Attack]);
        Assert.Equal("PortBottom", text[Ultima1IigsFlightLine.PortBottom]);
    }

    [Fact]
    public void RefusesAMissingLine()
    {
        var pack = Pack(lines => lines.Remove("QuestionMark"));

        Assert.Throws<InvalidDataException>(() => pack.ReadFlightText());
    }

    [Fact]
    public void RefusesAControlCharacter()
    {
        // The program's line breaks never reach the table.
        var pack = Pack(lines => lines["Unrecognized"] = "Huh~");

        Assert.Throws<InvalidDataException>(() => pack.ReadFlightText());
    }
}
