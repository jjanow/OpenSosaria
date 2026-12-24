using System.Security.Cryptography;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima5TownsPresentation;
using static OpenSosaria.Importer.RetailModuleFiles;
using Index = OpenSosaria.Importer.RetailModuleFiles.Index;

namespace OpenSosaria.Importer;

/// <summary>A resource of the pack: its key, its file under the pack's folder, and what that holds.</summary>
internal sealed record Ultima5TownsResource(string Key, string FileName, byte[] Content);

/// <summary>
/// Decodes the graphics and sound of the English half of Ultima V for the FM Towns from an image of the player's disc. The
/// graphics are read here and the sound in <see cref="Ultima5TownsSounds"/>. See docs/re/ultima5/fmtowns-formats.md.
/// </summary>
internal static class Ultima5TownsPack
{
    private const string Release = "fujitsu-origin-english";
    private const string Adapter = "ultima5-fmtowns-disc-v1";
    private const string Version = "1.0.0";
    /// <summary>The folder of the English edition on the disc.</summary>
    internal const string Folder = "U5_E/";
    /// <summary>The program of the English edition, by SHA-256. Addresses in it hold for this one alone.</summary>
    internal const string Program = Folder + "WORRIORS.EXP";
    private const string ProgramHash = "a1599baa6479f7a6d488138819c48ac9ddda35e1a90d20a6f00cb3e12c3dbcc6";

    internal static readonly Index PackIndex = new(PackId, PackPath);
    internal static readonly Index SourceIndex = new(PackId, Ultima5TownsPresentation.SourcePath);

    /// <summary>The files of the graphics, by their paths on the disc.</summary>
    private static readonly string[] graphicsFiles = Ultima5TownsGraphics.FileNames;

    /// <summary>What is read from the disc: its files by their paths, and "track-02" and so on for audio tracks.</summary>
    private static IEnumerable<string> InputNames => new[] { Program }.Concat(graphicsFiles).Concat(Ultima5TownsSounds.FileNames).Distinct();

    internal static void Export(string image, Dictionary<string, byte[]> output)
    {
        foreach (var (path, content) in Build(image, out _))
            output.Add(path, content);
    }

    /// <summary>Decodes the disc again and compares the result with the module's pack.</summary>
    internal static IReadOnlyList<(string Name, int Length)> Verify(string image, string moduleDirectory)
    {
        var files = new RetailModuleFiles(moduleDirectory);
        var output = Build(image, out var inputs);
        foreach (var (path, expected) in output)
        {
            using var actual = files.Open(path);
            var bytes = new byte[actual.Length];
            actual.ReadExactly(bytes);
            if (!bytes.AsSpan().SequenceEqual(expected))
                throw new InvalidDataException($"'{path}' does not match the player's FM Towns disc. Import the module again.");
        }
        return [.. inputs.Select(input => ("FM Towns " + input.Key, input.Value.Length))];
    }

    /// <summary>Refuses an image that is not of this disc.</summary>
    internal static void Check(string image) => Open(image).Dispose();

    private static CompactDisc Open(string image)
    {
        var disc = CompactDisc.Open(image);
        if (disc.Contains(Program) && Hash(disc.ReadFile(Program)) == ProgramHash)
            return disc;
        disc.Dispose();
        throw new InvalidDataException("The disc image does not hold Ultima V for the FM Towns.");
    }

    private static Dictionary<string, byte[]> ReadInputs(CompactDisc disc)
    {
        var inputs = InputNames.ToDictionary(name => name, disc.ReadFile, StringComparer.Ordinal);
        // An image of plain data sectors has no music tracks. The game then goes without that song.
        foreach (var track in Ultima5TownsSounds.AudioTracks.Where(number => disc.Tracks.Any(track => track.IsAudio && track.Number == number)))
            inputs.Add($"track-{track:00}", disc.ReadAudio(track));
        return inputs;
    }

    private static Dictionary<string, byte[]> Build(string image, out Dictionary<string, byte[]> inputs)
    {
        using var disc = Open(image);
        inputs = ReadInputs(disc);
        var read = inputs;
        Ultima5TownsResource[] resources = [.. Ultima5TownsGraphics.Decode(read), .. Ultima5TownsSounds.Decode(read)];
        var output = resources.ToDictionary(resource => PackDirectory + resource.FileName, resource => resource.Content, StringComparer.Ordinal);
        output.Add(PackPath, Json(new PackManifest(PackId, [.. resources.Select(resource => new ResourceIndex(resource.Key, PackDirectory + resource.FileName))], [])));
        output.Add(SourceIndex.Path, Json(new SourceManifest("fmtowns", Release, Adapter, Version,
            [.. read.Keys.Select(name => new Input(name, Id(name)))],
            [.. read.Select(input => new Block(Id(input.Key), input.Value.Length, Hash(input.Value), []))])));
        return output;

        static string Id(string name) => name.ToLowerInvariant();
    }

    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
}
