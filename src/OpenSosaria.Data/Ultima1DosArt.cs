using System.Text.Json;
using OpenSosaria.Core;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

public sealed record Ultima1IndexedArt(int Width, int Height, int Frames, ReadOnlyMemory<byte> Pixels)
{
    public IReadOnlyList<uint>? Palette { get; init; }
}

public sealed record Ultima1DosFlightArt(Ultima1IndexedArt Ships, Ultima1IndexedArt Fighters,
    Ultima1IndexedArt Planet, Ultima1IndexedArt Star, Ultima1IndexedArt Station)
{
    public const int Alignment = Ultima1SpaceRules.ShipVariants;
    public const int SpriteHeight = Ultima1SpaceRules.ShipHeight;

    // EGA colours SPACE uses for the CGA indices of the obstacle shapes (planet 0524, star 0425, station 04ca):
    // indexed by CGA colour 0-3, with -1 for indices the shape does not use.
    public static readonly int[] EgaPlanetColors = [0, 1, 10, 7];
    public static readonly int[] EgaStarColors = [0, -1, 12, 14];
    // [?] The station uses run-time word 5ad4, white in the EGA capture.
    public static readonly int[] EgaStationColors = [0, -1, -1, 15];

    public static int ShipFrame(Ultima1SpaceVessel vessel) =>
        ((int)vessel.Ship * Ultima1SpaceRules.Directions + (int)vessel.Heading) * Alignment +
        vessel.Position.X % Alignment;

    public static int FighterFrame(Ultima1SpaceTarget target) =>
        target.Appearance * Alignment + target.Position.X % Alignment;
}

/// <summary>The title, map, flight and ending art imported from the player's DOS files.</summary>
public sealed record Ultima1DosArt(Ultima1IndexedArt Castle, Ultima1IndexedArt Overworld, Ultima1IndexedArt Settlement,
    Ultima1IndexedArt Chamber, Ultima1IndexedArt Ending)
{
    private const string PackId = "dos-retail";
    private const string Prefix = "packs/" + PackId + "/";

    public Ultima1DosFlightArt? Flight { get; init; }
    public Ultima1DosTitle? Title { get; init; }
    public Ultima1IndexedArt? DeathSkull { get; init; }
    public Ultima1IigsArt? Iigs { get; init; }
    /// <summary>The dungeon view tables and pictures; null for modules imported before they were added.</summary>
    public Ultima1DosDungeonArt? Dungeon { get; init; }

    public static Ultima1DosArt Load(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var file = ModulePaths.Open(root, "module.json");
        return ReadJson(file, "module", manifest =>
        {
            var packs = RequiredProperty(manifest, "presentationPacks", JsonValueKind.Array);
            var matches = packs.EnumerateArray().Where(pack => ReadString(pack, "id") == PackId).ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException("Expected one Ultima I DOS presentation pack.");

            var path = RequirePackPath(ReadString(matches[0], "path"));
            using var packFile = ModulePaths.Open(root, path);
            return ReadJson(packFile, "presentation pack", pack =>
            {
                var resources = new ModuleResources(root, ReadResourceIndex(pack), Prefix);
                var rules = new ModuleResources(root, ReadResourceIndex(manifest));
                return new Ultima1DosArt(ReadArt("image/dos/castle-16", 320, 200, 1),
                    ReadArt("image/dos/egatiles-bin", 16, 16, 52), ReadArt("image/dos/egatown-bin", 8, 8, 51),
                    ReadArt("image/dos/egamond-bin", 16, 16, 19),
                    ReadArt(Ultima1MondainEncounter.EndingImageResource, 320, 168, 1, mask: true))
                {
                    Flight = rules.Contains(Ultima1ModuleRules.SpaceKey) ? ReadFlight() : null,
                    Dungeon = resources.Contains(Ultima1DosDungeonArt.ResourceKey)
                        ? resources.Read(Ultima1DosDungeonArt.ResourceKey, Ultima1DosDungeonArt.Read) : null,
                    Title = Ultima1DosTitle.Load(resources, (id, width, height, frames) =>
                        ReadArt(id, width, height, frames, mask: true)),
                    DeathSkull = resources.Contains(Ultima1DosDeath.SkullKey)
                        ? ReadArt(Ultima1DosDeath.SkullKey, Ultima1DosDeath.Width, Ultima1DosDeath.Height, 1, mask: true)
                        : null
                };

                Ultima1DosFlightArt ReadFlight()
                {
                    var space = Ultima1ModuleRules.ReadSpaceTables(rules);
                    return new(ReadArt("image/dos/cgaspace-bin", Ultima1SpaceRules.ShipWidth,
                            Ultima1DosFlightArt.SpriteHeight, 12, variants: Ultima1DosFlightArt.Alignment, maxIndex: 3),
                        ReadArt("image/dos/cgafight-bin", 24, Ultima1DosFlightArt.SpriteHeight, 7,
                            variants: Ultima1DosFlightArt.Alignment,
                            maxIndex: 3), ToArt(space.Planet), ToArt(space.Star), ToArt(space.Station));
                }

                Ultima1IndexedArt ReadArt(string id, int width, int height, int frames, bool mask = false,
                    int variants = 1, int maxIndex = 15) =>
                    resources.Read(id, image =>
                    {
                        ValidateFields(image, "indexed image", "encoding", "width", "height", "frames", "variants", "data");
                        if (ReadString(image, "encoding") != (mask ? "mask8" : "indexed8") || !Is("width", width) ||
                            !Is("height", height) || !Is("frames", frames) || !Is("variants", variants))
                            throw new InvalidDataException($"Invalid indexed image dimensions or encoding for '{id}'.");

                        using var input = ModulePaths.Open(root, RequirePackPath(ReadString(image, "data")));
                        var pixels = new byte[width * height * frames * variants];
                        if (input.Length != pixels.Length)
                            throw new InvalidDataException($"Invalid pixel count for '{id}'.");
                        input.ReadExactly(pixels);
                        if (pixels.Any(pixel => pixel > (mask ? 1 : maxIndex)))
                            throw new InvalidDataException($"Invalid palette index in '{id}'.");
                        if (mask)
                            for (var i = 0; i < pixels.Length; i++)
                                pixels[i] *= 15;
                        return new Ultima1IndexedArt(width, height, frames * variants, pixels);

                        bool Is(string name, int expected) =>
                            RequiredProperty(image, name, JsonValueKind.Number).TryGetInt32(out var value) && value == expected;
                    });
            });
        });
    }

    private static Ultima1IndexedArt ToArt(Ultima1SpaceShape shape) =>
        new(shape.Width, shape.Height, 1, shape.Pixels);

    private static string RequirePackPath(string path) => path.StartsWith(Prefix, StringComparison.Ordinal)
        ? path : throw new InvalidDataException($"DOS artwork path must be under {Prefix}.");
}
