using System.Text.Json;
using System.Text.Json.Serialization;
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
    // The station is drawn in colour word 5ad4, which SPACE's video setup (5f5e) sets to 15 on EGA and Tandy.
    public static readonly int[] EgaStationColors = [0, -1, -1, Ultima1DosStatus.HighlightColor];

    public static int ShipFrame(Ultima1SpaceVessel vessel) =>
        ((int)vessel.Ship * Ultima1SpaceRules.Directions + (int)vessel.Heading) * Alignment +
        vessel.Position.X % Alignment;

    public static int FighterFrame(Ultima1SpaceTarget target) =>
        target.Appearance * Alignment + target.Position.X % Alignment;
}

/// <summary>
/// Lines SPACE prints in the message window, read from its data segment (docs/re/ultima1/space-flight.md): the
/// lift-off line after the countdown (3a4e), the separator after each countdown number but the last, and the
/// line before a death from drained shields (16d3, 31d7, 350a).
/// </summary>
public sealed record Ultima1DosSpaceText(string LiftedOff, string CountdownSeparator, string ShieldDrained)
{
    /// <summary>
    /// The command and event lines (docs/re/ultima1/space-flight.md, "Command and event lines"); null for modules
    /// imported before importer 1.10.0.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<Ultima1DosFlightLine, string>? Lines { get; init; }
}

/// <summary>The pieces of SPACE's command and event lines, each read from its data segment at import.</summary>
public enum Ultima1DosFlightLine
{
    // Top-view arrows (table DS:01c4) and front-view arrows (table DS:01e4), in arrow order left, right, up, down.
    CounterClockwise, Clockwise, Thrust, Retro, Left, Right, Climb, Dive,
    // Command echoes and refusals.
    Unrecognized, View, QuestionMark, ViewDocked, ViewDockedSecond, NotEnoughFuel, EnemiesRemain, EnemiesRemainSecond,
    InformAndSearch, FireRefused, Speed, NoFuel, DriftForever, Crunch, Attack, Board, Cast, Drop, Enter, Get, Klimb,
    Open, Quit, Ready, Steal, Transact, Unlock, Exit, Pass, Center, HyperJump, HyperJumpFrontOnly,
    HyperJumpFrontOnlySecond, HyperJumpUnderway, Lightspeed, HyperJumpCompleted, SpaceAceFirst, SpaceAceSecond,
    SpaceAceThird, Fire, FireNotEnoughFuel, Hit, StillSpaceAce, Noise, NoiseOn, NoiseOff, Ztats,
    // Events.
    StarMelt, Landed, HeatShield, HeatShieldSecond, AlienFires, PlayerHit, Docked, Vacuum, VacuumSecond, DockingFee,
    DockingFeeSecond, DockingFeeThird, ChooseShip, PortUnavailable, ShipPrefix, ShipSuffix,
    // Port names (table DS:0e18), in arrow order.
    PortLeft, PortRight, PortTop, PortBottom
}

/// <summary>
/// Colours of the DOS status counters. Each program's video setup (OUT b2ae, SPACE 5f5e, MONDAIN and GEN alike)
/// fills four colour words; on EGA and Tandy they are 15 (skull, station), 1, 12 (low counters) and 11 (counters).
/// </summary>
public static class Ultima1DosStatus
{
    /// <summary>Colour word one (OUT 3a70, SPACE 5ad4): the death skull and the space station.</summary>
    public const int HighlightColor = 15;
    /// <summary>Colour word three (OUT 3a74): hits and food below <see cref="LowBelow"/>.</summary>
    public const int LowColor = 12;
    /// <summary>Colour word four (OUT 3a76): every other counter value, and experience and coin always.</summary>
    public const int NormalColor = 11;
    /// <summary>Hits and food are low when the signed value is below this (OUT bc8f, bcfa).</summary>
    public const int LowBelow = 100;

    public static int HitsOrFoodColor(short value) => value < LowBelow ? LowColor : NormalColor;
}

/// <summary>The title, map, flight and ending art imported from the player's DOS files.</summary>
public sealed record Ultima1DosArt(Ultima1IndexedArt Castle, Ultima1IndexedArt Overworld, Ultima1IndexedArt Settlement,
    Ultima1IndexedArt Chamber, Ultima1IndexedArt Ending)
{
    private const string PackId = "dos-retail";
    private const string Prefix = "packs/" + PackId + "/";

    public Ultima1DosFlightArt? Flight { get; init; }
    /// <summary>The flight message lines; null for modules imported before importer 1.8.0.</summary>
    public Ultima1DosSpaceText? FlightText { get; init; }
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
                var space = rules.Contains(Ultima1ModuleRules.SpaceKey) ? Ultima1ModuleRules.ReadSpaceTables(rules) : null;
                return new Ultima1DosArt(ReadArt("image/dos/castle-16", 320, 200, 1),
                    ReadArt("image/dos/egatiles-bin", 16, 16, 52), ReadArt("image/dos/egatown-bin", 8, 8, 51),
                    ReadArt("image/dos/egamond-bin", 16, 16, 19),
                    ReadArt(Ultima1MondainEncounter.EndingImageResource, 320, 168, 1, mask: true))
                {
                    Flight = space is null ? null : ReadFlight(space),
                    FlightText = space?.Text,
                    Dungeon = resources.Contains(Ultima1DosDungeonArt.ResourceKey)
                        ? resources.Read(Ultima1DosDungeonArt.ResourceKey, Ultima1DosDungeonArt.Read) : null,
                    Title = Ultima1DosTitle.Load(resources, (id, width, height, frames) =>
                        ReadArt(id, width, height, frames, mask: true)),
                    DeathSkull = resources.Contains(Ultima1DosDeath.SkullKey)
                        ? ReadArt(Ultima1DosDeath.SkullKey, Ultima1DosDeath.Width, Ultima1DosDeath.Height, 1, mask: true)
                        : null
                };

                Ultima1DosFlightArt ReadFlight(Ultima1ModuleRules.SpaceTables space) =>
                    new(ReadArt("image/dos/cgaspace-bin", Ultima1SpaceRules.ShipWidth,
                            Ultima1DosFlightArt.SpriteHeight, 12, variants: Ultima1DosFlightArt.Alignment, maxIndex: 3),
                        ReadArt("image/dos/cgafight-bin", 24, Ultima1DosFlightArt.SpriteHeight, 7,
                            variants: Ultima1DosFlightArt.Alignment,
                            maxIndex: 3), ToArt(space.Planet), ToArt(space.Star), ToArt(space.Station));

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
