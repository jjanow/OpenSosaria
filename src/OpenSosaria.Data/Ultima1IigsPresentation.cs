using System.Globalization;
using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

public sealed record Ultima1IigsSample(int SampleRate, ReadOnlyMemory<byte> Samples);

public sealed record Ultima1IigsArt(Ultima1IndexedArt Publisher, Ultima1IndexedArt Title, Ultima1IndexedArt Credits);

public sealed class Ultima1IigsPresentation
{
    internal const string PackId = "iigs-vitesse";
    internal const string PackDirectory = "packs/" + PackId + "/";
    internal const string PackPath = PackDirectory + "pack.json";
    internal const int SampleCount = 18;
    internal const string SampleEncoding = "pcm-u8-mono";
    internal const string ImageEncoding = "indexed8";
    internal const string PublisherSlot = "publisher";
    internal const string TitleSlot = "title";
    internal const string CreditsSlot = "credits";
    private const int PaletteSize = 16;
    private const int MaximumSampleLength = 64 * 1024;

    private readonly string root;
    private readonly ModuleResources resources;
    private readonly Dictionary<string, string> bindings;

    private Ultima1IigsPresentation(string root, ModuleResources resources, Dictionary<string, string> bindings)
    {
        this.root = root;
        this.resources = resources;
        this.bindings = bindings;
    }

    public static Ultima1IigsPresentation? Load(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var file = ModulePaths.Open(root, "module.json");
        return ReadJson(file, "module", manifest =>
        {
            var matches = RequiredProperty(manifest, "presentationPacks", JsonValueKind.Array)
                .EnumerateArray().Where(pack => ReadString(pack, "id") == PackId).ToArray();
            if (matches.Length == 0)
                return null;
            if (matches.Length != 1 || ReadString(matches[0], "path") != PackPath)
                throw new InvalidDataException("Invalid Ultima I Apple IIGS pack index.");

            using var packFile = ModulePaths.Open(root, PackPath);
            return ReadJson(packFile, "presentation pack", pack =>
            {
                ValidateFields(pack, "presentation pack", "sourceSet", "resources", "bindings");
                if (ReadString(pack, "sourceSet") != PackId)
                    throw new InvalidDataException("Invalid Ultima I Apple IIGS source set.");
                var resources = new ModuleResources(root, ReadResourceIndex(pack), PackDirectory);
                var bindings = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var binding in RequiredProperty(pack, "bindings", JsonValueKind.Object).EnumerateObject())
                {
                    if (binding.Value.ValueKind != JsonValueKind.String ||
                        binding.Value.GetString() is not { } key || !resources.Contains(key))
                        throw new InvalidDataException($"Invalid Apple IIGS binding '{binding.Name}'.");
                    bindings.Add(binding.Name, key);
                }
                return new Ultima1IigsPresentation(root, resources, bindings);
            });
        });
    }

    public IReadOnlyDictionary<uint, Ultima1IigsSample> ReadSamples()
    {
        var samples = new Dictionary<uint, Ultima1IigsSample>();
        for (uint id = 1; id <= SampleCount; id++)
        {
            var slot = SampleSlot(id);
            samples.Add(id, resources.Read(GetBinding(slot), sound =>
            {
                ValidateFields(sound, "sample", "encoding", "sampleRate", "data");
                if (ReadString(sound, "encoding") != SampleEncoding ||
                    !RequiredProperty(sound, "sampleRate", JsonValueKind.Number).TryGetInt32(out var rate) ||
                    rate is < 5500 or > 48000)
                    throw new InvalidDataException($"Invalid Apple IIGS sample '{slot}'.");
                using var file = OpenPackPayload(sound);
                if (file.Length is <= 0 or > MaximumSampleLength || file.Length % 256 != 0)
                    throw new InvalidDataException($"Invalid Apple IIGS sample length for '{slot}'.");
                var bytes = new byte[file.Length];
                file.ReadExactly(bytes);
                return new Ultima1IigsSample(rate, bytes);
            }));
        }
        return samples;
    }

    public Ultima1IigsArt ReadArt() => new(ReadImage(PublisherSlot, 320, 200, 1),
        ReadImage(TitleSlot, 320, 200, 1), ReadImage(CreditsSlot, 320, 200, 1));

    internal static string SampleSlot(uint id) => "sample-" + id.ToString(CultureInfo.InvariantCulture);

    private string GetBinding(string slot) => bindings.TryGetValue(slot, out var key)
        ? key : throw new InvalidDataException($"Missing Apple IIGS binding '{slot}'.");

    private Ultima1IndexedArt ReadImage(string slot, int width, int height, int frames) =>
        resources.Read(GetBinding(slot), image =>
        {
            ValidateFields(image, "Apple IIGS image", "encoding", "width", "height", "frames", "palette", "data");
            if (ReadString(image, "encoding") != ImageEncoding || !Matches("width", width) ||
                !Matches("height", height) || !Matches("frames", frames))
                throw new InvalidDataException($"Invalid Apple IIGS image dimensions or encoding for '{slot}'.");

            var palette = RequiredProperty(image, "palette", JsonValueKind.Array);
            if (palette.GetArrayLength() != PaletteSize)
                throw new InvalidDataException($"Invalid Apple IIGS palette size for '{slot}'.");
            var colors = palette.EnumerateArray().Select(color => color.ValueKind == JsonValueKind.Number &&
                color.TryGetUInt32(out var rgb) && rgb <= 0xff_ffff ? rgb :
                throw new InvalidDataException($"Invalid Apple IIGS palette color for '{slot}'.")).ToArray();

            using var file = OpenPackPayload(image);
            var pixels = new byte[width * height * frames];
            if (file.Length != pixels.Length)
                throw new InvalidDataException($"Invalid Apple IIGS pixel count for '{slot}'.");
            file.ReadExactly(pixels);
            if (pixels.Any(index => index >= colors.Length))
                throw new InvalidDataException($"Invalid Apple IIGS palette index for '{slot}'.");
            return new Ultima1IndexedArt(width, height, frames, pixels) { Palette = colors };

            bool Matches(string field, int expected) =>
                RequiredProperty(image, field, JsonValueKind.Number).TryGetInt32(out var value) && value == expected;
        });

    private FileStream OpenPackPayload(JsonElement document)
    {
        var path = ReadString(document, "data");
        if (!path.StartsWith(PackDirectory, StringComparison.Ordinal))
            throw new InvalidDataException($"Apple IIGS payload must be under {PackDirectory}.");
        return ModulePaths.Open(root, path);
    }
}
