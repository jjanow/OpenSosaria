using System.Security.Cryptography;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima1IigsPresentation;
using static OpenSosaria.Importer.RetailModuleFiles;

namespace OpenSosaria.Importer;

internal static class Ultima1IigsPack
{
    internal const string SourceManifestPath = "sources/" + PackId + "/source.json";
    internal const string ForkBlock = "ultima-i-resource-fork";
    private const string ForkPath = "sources/" + PackId + "/" + ForkBlock + ".bin";
    private const int MaximumForkLength = 800 * 1024;

    internal static void Export(string resourceFork, Dictionary<string, byte[]> output)
    {
        using var input = File.OpenRead(resourceFork);
        if (input.Length is <= 0 or > MaximumForkLength)
            throw new InvalidDataException("Expected the extracted Vitesse UltimaI resource fork.");
        var bytes = new byte[input.Length];
        input.ReadExactly(bytes);

        var fork = new Apple2GsResourceFork(bytes);
        var index = new List<ResourceIndex>();
        var bindings = new Dictionary<string, string>(StringComparer.Ordinal);
        var art = Ultima1IigsGraphics.Decode(fork);
        AddImage(PublisherSlot, art.Publisher);
        AddImage(TitleSlot, art.Title);
        AddImage(CreditsSlot, art.Credits);
        for (uint id = 1; id <= SampleCount; id++)
        {
            var slot = SampleSlot(id);
            var sample = Apple2GsSoundSample.Decode(fork.Read(Apple2GsSoundSample.ResourceType, id));
            var dataPath = PackDirectory + slot + ".bin";
            Add("sound", slot, Json(new SoundData(SampleEncoding, sample.SampleRate, dataPath)));
            output.Add(dataPath, sample.Samples.ToArray());
        }

        output.Add(PackPath, Json(new PackManifest(PackId, index.ToArray(), bindings)));
        output.Add(ForkPath, bytes);
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        output.Add(SourceManifestPath, Json(new SourceManifest("apple-iigs", "vitesse-1994",
            "ultima1-iigs-resource-fork-v1", "1.0.0", [new("UltimaI.resource", ForkBlock)],
            [new(ForkBlock, bytes.Length, hash, [new("raw", bytes.Length, Path: ForkPath)])])));

        void AddImage(string slot, Ultima1IigsGraphics.Image image)
        {
            var dataPath = PackDirectory + slot + ".bin";
            Add("image", slot, Json(new ImageData(ImageEncoding, image.Width, image.Height, image.Frames,
                image.Palette, dataPath)));
            output.Add(dataPath, image.Pixels);
        }

        void Add(string kind, string slot, byte[] metadata)
        {
            var key = $"{kind}/iigs/{slot}";
            var path = PackDirectory + slot + ".json";
            index.Add(new(key, path));
            bindings.Add(slot, key);
            output.Add(path, metadata);
        }
    }

    internal static int Verify(string resourceFork, RetailModuleFiles files)
    {
        var expected = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        Export(resourceFork, expected);
        foreach (var (path, bytes) in expected)
        {
            using var file = files.Open(path);
            if (file.Length != bytes.Length)
                throw Mismatch(path);
            var actual = new byte[bytes.Length];
            file.ReadExactly(actual);
            if (!bytes.AsSpan().SequenceEqual(actual))
                throw Mismatch(path);
        }
        return expected[ForkPath].Length;

        static InvalidDataException Mismatch(string path) =>
            new($"Apple IIGS resource '{path}' differs from the supplied Vitesse fork.");
    }

    internal static byte[] Rebuild(RetailModuleFiles files)
    {
        using var input = files.Open(ForkPath);
        if (input.Length is <= 0 or > MaximumForkLength)
            throw new InvalidDataException("Invalid retained Vitesse resource fork length.");
        var bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        return bytes;
    }

    private sealed record SoundData(string Encoding, int SampleRate, string Data);
    private sealed record ImageData(string Encoding, int Width, int Height, int Frames, uint[] Palette, string Data);
    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
}
