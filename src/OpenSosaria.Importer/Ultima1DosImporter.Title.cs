using System.Text.Json;
using OpenSosaria.Data;
using static OpenSosaria.Importer.RetailModuleFiles;

namespace OpenSosaria.Importer;

/// <summary>The publisher logo, castle pennants and caption panels of the DOS title program, and the outdoor death skull.</summary>
public static partial class Ultima1DosImporter
{
    private const string TitleBlock = "ultima-exe";
    private const string LogoPath = PackDirectory + "title-logo.json";
    private const string LogoPixelsPath = PackDirectory + "title-logo.bin";
    private const string PennantsPath = PackDirectory + "title-pennants.json";
    private const string PennantsPixelsPath = PackDirectory + "title-pennants.bin";
    private const string PanelsPath = PackDirectory + "title-panels.json";
    private const string SkullPath = PackDirectory + "death-skull.json";
    private const string SkullPixelsPath = PackDirectory + "death-skull.bin";

    // A property, so the other partial file's field initializers can use it in any order.
    private static ResourceIndex[] TitleIndex =>
    [
        new(Ultima1DosTitle.LogoKey, LogoPath),
        new(Ultima1DosTitle.PennantsKey, PennantsPath),
        new(Ultima1DosTitle.PanelsKey, PanelsPath),
        new(Ultima1DosDeath.SkullKey, SkullPath)
    ];

    private static Dictionary<string, byte[]> ReadTitle(Dictionary<string, (string Name, byte[] Bytes)> originals)
    {
        var (logo, pennants, panels) = Ultima1DosTitleLayout.Decode(originals[TitleBlock].Bytes.AsSpan(MzHeaderLength));
        return new(StringComparer.Ordinal)
        {
            [LogoPath] = Json(new ImageData("mask8", Ultima1DosTitle.LogoWidth, Ultima1DosTitle.LogoHeight, 1, 1,
                LogoPixelsPath)),
            [LogoPixelsPath] = logo,
            [PennantsPath] = Json(new ImageData("mask8", Ultima1DosTitle.PennantSize, Ultima1DosTitle.PennantSize,
                Ultima1DosTitle.PennantFrames, 1, PennantsPixelsPath)),
            [PennantsPixelsPath] = pennants,
            [PanelsPath] = Json(panels),
            [SkullPath] = Json(new ImageData("mask8", Ultima1DosDeath.Width, Ultima1DosDeath.Height, 1, 1, SkullPixelsPath)),
            [SkullPixelsPath] = Ultima1DosDeathLayout.Decode(originals["out-exe"].Bytes.AsSpan(MzHeaderLength))
        };
    }

    private static void VerifyTitle(Dictionary<string, (string Name, byte[] Bytes)> originals, RetailModuleFiles files)
    {
        foreach (var (path, expected) in ReadTitle(originals))
        {
            using var input = files.Open(path);
            var actual = new byte[input.Length];
            input.ReadExactly(actual);
            var same = path.EndsWith(".json", StringComparison.Ordinal)
                ? JsonElement.DeepEquals(JsonDocument.Parse(expected).RootElement, JsonDocument.Parse(actual).RootElement)
                : expected.AsSpan().SequenceEqual(actual);
            if (!same)
                throw new InvalidDataException($"Ultima I DOS title resource '{path}' differs from ULTIMA.EXE.");
        }
    }
}
