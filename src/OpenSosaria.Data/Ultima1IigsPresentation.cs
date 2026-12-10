using System.Globalization;
using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

public sealed record Ultima1IigsSample(int SampleRate, ReadOnlyMemory<byte> Samples);

public sealed record Ultima1IigsArt(Ultima1IndexedArt Publisher, Ultima1IndexedArt Title, Ultima1IndexedArt Credits)
{
    /// <summary>The "in association with" plate shown between the publisher and title plates.</summary>
    public Ultima1IndexedArt? Association { get; init; }

    /// <summary>16x16 surface tiles, then the water phases and waving-flag frames (see <see cref="Ultima1IigsTiles"/>).</summary>
    public Ultima1IndexedArt? Surface { get; init; }

    /// <summary>The 352 8x8 cells used for settlements and text.</summary>
    public Ultima1IndexedArt? Settlement { get; init; }

    /// <summary>The ending picture before and after its palette fade.</summary>
    public Ultima1IndexedArt? Ending { get; init; }

    public Ultima1IndexedArt? EndingText { get; init; }

    /// <summary>The skull and crossbones shown when the player dies.</summary>
    public Ultima1IndexedArt? Death { get; init; }

    /// <summary>Flight sprites, one 22x20 cell per frame, with each sprite's drawn size.</summary>
    public Ultima1IigsSpriteSheet? Flight { get; init; }

    /// <summary>The dungeon palette, pictures and feature rows, or null for an older pack.</summary>
    public Ultima1IigsDungeonArt? Dungeon { get; init; }

    /// <summary>The program's flight line pieces, or null for a pack imported before importer 1.2.0.</summary>
    public IReadOnlyDictionary<Ultima1IigsFlightLine, string>? FlightText { get; init; }
}

public sealed record Ultima1IigsSpriteSheet(Ultima1IndexedArt Cells, IReadOnlyList<(int Width, int Height)> Sizes);

public sealed partial class Ultima1IigsPresentation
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
    internal const string AssociationSlot = "association";
    internal const string SurfaceSlot = "surface-tiles";
    internal const string SettlementSlot = "settlement-cells";
    internal const string EndingSlot = "ending";
    internal const string EndingTextSlot = "ending-text";
    internal const string DeathSlot = "death";
    internal const string FlightSlot = "flight-sprites";
    internal const string FlightTextSlot = "flight-text";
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
        ReadImage(TitleSlot, 320, 200, 1), ReadImage(CreditsSlot, 320, 200, 1))
    {
        Association = ReadOptionalImage(AssociationSlot, 320, 200, 1),
        Surface = ReadOptionalImage(SurfaceSlot, Ultima1IigsTiles.SurfaceSize, Ultima1IigsTiles.SurfaceSize,
            Ultima1IigsTiles.SurfaceFrameCount),
        Settlement = ReadOptionalImage(SettlementSlot, Ultima1IigsTiles.CellSize, Ultima1IigsTiles.CellSize,
            Ultima1IigsTiles.CellCount),
        Ending = ReadOptionalImage(EndingSlot, 320, 200, 1),
        EndingText = ReadOptionalImage(EndingTextSlot, 320, 200, 1),
        Death = bindings.ContainsKey(DeathSlot) ? ReadImage(DeathSlot, DeathWidth, DeathHeight, 1) : null,
        Flight = bindings.ContainsKey(FlightSlot) ? ReadFlight() : null,
        // A pack imported before the feature rows were read from the program file keeps the DOS dungeon view.
        Dungeon = bindings.ContainsKey(DungeonSlot) && bindings.ContainsKey(DungeonRowsSlot) ? ReadDungeon() : null,
        FlightText = bindings.ContainsKey(FlightTextSlot) ? ReadFlightText() : null
    };

    private const int MaximumFlightPiece = 40;

    internal IReadOnlyDictionary<Ultima1IigsFlightLine, string> ReadFlightText() =>
        resources.Read(GetBinding(FlightTextSlot), table =>
        {
            ValidateFields(table, "Apple IIGS flight text", Enum.GetNames<Ultima1IigsFlightLine>());
            return Enum.GetValues<Ultima1IigsFlightLine>().ToDictionary(line => line, line =>
            {
                var text = RequiredProperty(table, line.ToString(), JsonValueKind.String).GetString()!;
                return text.Length <= MaximumFlightPiece && text.All(c => c is >= ' ' and <= 'z')
                    ? text
                    : throw new InvalidDataException("Invalid Apple IIGS flight text.");
            });
        });

    private const int DeathWidth = 62;
    private const int DeathHeight = 58;

    private Ultima1IndexedArt? ReadOptionalImage(string slot, int width, int height, int frames) =>
        bindings.ContainsKey(slot) ? ReadImage(slot, width, height, frames) : null;

    private Ultima1IigsSpriteSheet ReadFlight() => resources.Read(GetBinding(FlightSlot), sheet =>
    {
        ValidateFields(sheet, "Apple IIGS sprite sheet", "encoding", "width", "height", "frames", "palette", "sizes", "data");
        var sizes = RequiredProperty(sheet, "sizes", JsonValueKind.Array).EnumerateArray().Select(size =>
            size.ValueKind == JsonValueKind.Array && size.GetArrayLength() == 2 &&
            size[0].TryGetInt32(out var width) && size[1].TryGetInt32(out var height) &&
            width is > 0 and <= Ultima1IigsTiles.FlightCellWidth && height is > 0 and <= Ultima1IigsTiles.FlightCellHeight
                ? (width, height)
                : throw new InvalidDataException("Invalid Apple IIGS flight sprite size.")).ToArray();
        if (sizes.Length != Ultima1IigsTiles.FlightSpriteCount)
            throw new InvalidDataException("Invalid Apple IIGS flight sprite count.");
        return new Ultima1IigsSpriteSheet(ReadIndexed(sheet, FlightSlot, Ultima1IigsTiles.FlightCellWidth,
            Ultima1IigsTiles.FlightCellHeight, Ultima1IigsTiles.FlightSpriteCount), sizes);
    });

    private byte[] ReadPayload(JsonElement document, string field, int maximum)
    {
        var path = ReadString(document, field);
        if (!path.StartsWith(PackDirectory, StringComparison.Ordinal))
            throw new InvalidDataException($"Apple IIGS payload must be under {PackDirectory}.");
        using var file = ModulePaths.Open(root, path);
        if (file.Length is <= 0 || file.Length > maximum)
            throw new InvalidDataException($"Invalid Apple IIGS payload length for '{field}'.");
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }

    internal static string SampleSlot(uint id) => "sample-" + id.ToString(CultureInfo.InvariantCulture);

    private string GetBinding(string slot) => bindings.TryGetValue(slot, out var key)
        ? key : throw new InvalidDataException($"Missing Apple IIGS binding '{slot}'.");

    private Ultima1IndexedArt ReadImage(string slot, int width, int height, int frames) =>
        resources.Read(GetBinding(slot), image =>
        {
            ValidateFields(image, "Apple IIGS image", "encoding", "width", "height", "frames", "palette", "data");
            return ReadIndexed(image, slot, width, height, frames);
        });

    private Ultima1IndexedArt ReadIndexed(JsonElement image, string slot, int width, int height, int frames)
    {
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
    }

    private FileStream OpenPackPayload(JsonElement document)
    {
        var path = ReadString(document, "data");
        if (!path.StartsWith(PackDirectory, StringComparison.Ordinal))
            throw new InvalidDataException($"Apple IIGS payload must be under {PackDirectory}.");
        return ModulePaths.Open(root, path);
    }
}
