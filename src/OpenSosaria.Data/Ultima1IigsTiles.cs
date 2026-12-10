using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>
/// Binds the DOS rules' surface and settlement frames to the Vitesse tile atlas, as recorded in
/// docs/re/ultima1/iigs-presentation.md. Timings are in Apple IIGS heartbeat ticks (one per 60 Hz frame).
/// </summary>
public static class Ultima1IigsTiles
{
    public const int SurfaceSize = 16;
    public const int SurfaceTileCount = 48;
    public const int WaterPhaseCount = SurfaceSize;
    public const int FirstWaterPhase = SurfaceTileCount;
    public const int FirstWavingFlag = FirstWaterPhase + WaterPhaseCount - 1;
    public const int SurfaceFrameCount = FirstWavingFlag + 3;
    public const int CellSize = 8;
    public const int CellCount = 352;
    public const int FlightCellWidth = 22;
    public const int FlightCellHeight = 20;
    public const int FlightSpriteCount = 48;

    /// <summary>Palette index left transparent when a masked surface tile is drawn over its ground.</summary>
    public const byte TransparentIndex = 9;

    public const int TicksPerSecond = 60;
    public const int WaterStepTicks = 20;
    public const int FlagStepTicks = 10;
    public const int CreatureStepTicks = 20;

    public const int Water = 0;
    private const int Castle = 4;
    private const int Town = 6;
    private const int Frigate = 12;
    private const int FirstMasked = 8;
    private const int FirstCreature = 16;
    private const int LastCreature = 45;
    private const int SettlementBank = 128;
    private const int NoTile = -1;

    // DOS surface frame -> Vitesse surface tile. The Vitesse atlas keeps one frame for each animated landmark
    // and the frigate, and it has no counterpart to DOS frame 51, which no DOS program draws.
    private static readonly sbyte[] SurfaceTiles =
    [
        0, 1, 2, 3, Castle, Castle, 5, Town, Town, 7, 8, 9, 10, 11, Frigate, Frigate, 13, 14, 15,
        16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39,
        40, 41, 42, 43, 44, 45, 46, 47, NoTile
    ];

    // Hidden woods creatures keep their own forest background; every other creature, the player marker,
    // the vehicles and the two final tiles are drawn over the ground.
    private static readonly int[] OpaqueCreatures = [28, 29, 32, 33];

    // DOS settlement frame -> Vitesse 8x8 cell. Cells from 128 hold the settlement terrain;
    // residents and the player use the text cells below 128.
    private static readonly short[] SettlementCells =
    [
        SettlementBank + 64, SettlementBank + 96, SettlementBank + 0, SettlementBank + 2, SettlementBank + 6,
        SettlementBank + 4, SettlementBank + 8, SettlementBank + 10, SettlementBank + 12, SettlementBank + 24,
        SettlementBank + 24, SettlementBank + 32, SettlementBank + 33, SettlementBank + 31, SettlementBank + 30,
        SettlementBank + 28, SettlementBank + 29,
        47, 123, 92, 30, 95, 95,
        SettlementBank + 27,
        // Shop sign letters A to Z.
        SettlementBank + 65, SettlementBank + 66, SettlementBank + 67, SettlementBank + 68, SettlementBank + 69,
        SettlementBank + 70, SettlementBank + 71, SettlementBank + 72, SettlementBank + 73, SettlementBank + 74,
        SettlementBank + 75, SettlementBank + 76, SettlementBank + 77, SettlementBank + 78, SettlementBank + 79,
        SettlementBank + 80, SettlementBank + 81, SettlementBank + 82, SettlementBank + 83, SettlementBank + 84,
        SettlementBank + 85, SettlementBank + 86, SettlementBank + 87, SettlementBank + 88, SettlementBank + 89,
        SettlementBank + 90,
        95
    ];

    /// <summary>The Vitesse surface tile for a DOS frame, or -1 when Vitesse has none.</summary>
    public static int SurfaceTile(int dosFrame) =>
        dosFrame >= 0 && dosFrame < SurfaceTiles.Length ? SurfaceTiles[dosFrame] : NoTile;

    /// <summary>Whether the tile is drawn over the ground with <see cref="TransparentIndex"/> left clear.</summary>
    public static bool IsMasked(int tile) => tile >= FirstMasked && Array.IndexOf(OpaqueCreatures, tile) < 0;

    /// <summary>Whether the tile is the first of a creature's two frames, which Vitesse alternates at random.</summary>
    public static bool IsCreature(int tile) => tile is >= FirstCreature and <= LastCreature;

    /// <summary>The atlas frame that shows a surface tile at the given heartbeat tick.</summary>
    public static int AnimatedFrame(int tile, long tick)
    {
        if (tile == Water)
        {
            var phase = (int)(tick / WaterStepTicks % WaterPhaseCount);
            return phase == 0 ? Water : FirstWaterPhase + phase - 1;
        }

        if (tick / FlagStepTicks % 2 == 0)
            return tile;
        return tile switch
        {
            Castle => FirstWavingFlag,
            Town => FirstWavingFlag + 1,
            Frigate => FirstWavingFlag + 2,
            _ => tile
        };
    }

    /// <summary>The Vitesse 8x8 cell for a DOS settlement frame, or -1 when Vitesse has none.</summary>
    public static int SettlementCell(int dosFrame) =>
        dosFrame >= 0 && dosFrame < SettlementCells.Length ? SettlementCells[dosFrame] : NoTile;
}

/// <summary>Selects Vitesse flight sprites for the DOS flight state (iigs-presentation.md, flight art).</summary>
public static class Ultima1IigsFlight
{
    public const int Planet = 8;
    public const int Station = 9;
    public const int Star = 10;
    public const int FarthestTarget = 0;
    public const int NearestTarget = 7;
    public const int ThrustOffset = 4;
    private const int ShuttleSprites = 11;
    private const int SmallFighterSprites = 19;
    private const int LargeFighterSprites = 27;

    /// <summary>Palette index left unchanged on the black flight backdrop (the original draws sprites with XOR).</summary>
    public const byte TransparentIndex = 0;

    public static int Ship(Ultima1SpaceShip ship, Ultima1SpaceHeading heading, bool thrust = false) =>
        ship switch
        {
            Ultima1SpaceShip.Shuttle => ShuttleSprites,
            Ultima1SpaceShip.SmallFighter => SmallFighterSprites,
            _ => LargeFighterSprites
        } + heading switch
        {
            Ultima1SpaceHeading.Up => 0,
            Ultima1SpaceHeading.Right => 1,
            Ultima1SpaceHeading.Down => 2,
            _ => 3
        } + (thrust ? ThrustOffset : 0);

    /// <summary>
    /// The cockpit view's enemy sprite. Vitesse has eight sizes chosen by its own range model, which has no
    /// DOS counterpart; the DOS rules have seven approach stages, and stage N uses size N + 1, the size whose
    /// width is closest to that stage's DOS hit width.
    /// </summary>
    public static int Target(int appearance) => Math.Clamp(appearance + 1, FarthestTarget, NearestTarget);
}
