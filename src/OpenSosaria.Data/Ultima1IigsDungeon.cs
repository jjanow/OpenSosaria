using OpenSosaria.Core;
using static OpenSosaria.Core.Ultima1DungeonFloor;

namespace OpenSosaria.Data;

/// <summary>One decoded size of a Vitesse dungeon picture, placed on the 320x200 screen.</summary>
/// <param name="Pixels">Row-first palette indices; <see cref="Ultima1IigsDungeon.Untouched"/> leaves the screen as is.</param>
public sealed record Ultima1IigsDungeonFrame(int X, int Y, int Width, int Height, ReadOnlyMemory<byte> Pixels);

/// <summary>The dungeon palette and the creature, chest and coffin pictures at their five sizes.</summary>
public sealed record Ultima1IigsDungeonArt(IReadOnlyList<uint> Palette, IReadOnlyList<IReadOnlyList<uint>> SpritePalettes,
    IReadOnlyList<IReadOnlyList<Ultima1IigsDungeonFrame>> Frames);

/// <summary>
/// The Vitesse dungeon view: its cell codes, the binding from the DOS rules' floor, and the projection rows its
/// line drawing uses. Recorded in docs/re/ultima1/iigs-presentation.md, "Dungeon view".
/// </summary>
public static class Ultima1IigsDungeon
{
    public const int ScreenWidth = 320;
    public const int ScreenHeight = 200;

    /// <summary>Pictures 0-24 are the creature types; 25 is the chest and 26 the coffin.</summary>
    public const int SpriteCount = 27;
    public const int ChestSprite = 25;
    public const int CoffinSprite = 26;
    public const int SpriteDistances = 5;

    /// <summary>Pixel value of a picture that leaves the screen unchanged.</summary>
    public const byte Untouched = 255;

    /// <summary>The corridor viewport: 256 by 128 pixels with its top left at screen (32, 16).</summary>
    public const int ViewLeft = 32;
    public const int ViewTop = 16;
    public const int ViewWidth = 256;
    public const int ViewHeight = 128;
    public const int ViewRight = ViewWidth - 1;
    public const int ViewBottom = ViewHeight - 1;
    public const int ViewCentre = ViewWidth / 2 - 1;

    public const byte LineColour = 15;
    public const byte ForceFieldColour = 10;

    // Vitesse cell codes (low four bits of a dungeon map byte).
    public const int Open = 0;
    public const int Wall = 1;
    public const int SecretDoor = 3;
    public const int Door = 4;
    public const int Chest = 5;
    public const int Coffin = 6;
    public const int LadderDown = 7;
    public const int LadderUp = 8;
    public const int Hole = 9;
    public const int ForceField = 12;

    /// <summary>Mimic and invisible seeker: creatures the view looks past.</summary>
    public const int Mimic = 11;
    public const int InvisibleSeeker = 20;

    /// <summary>The Vitesse cell code that shows a DOS-rules dungeon cell.</summary>
    public static int CellCode(Ultima1DungeonCell cell) => cell.Geometry switch
    {
        Ultima1DungeonFloor.Wall => Wall,
        ConcealedDoor => SecretDoor,
        Doorway => Door,
        DownLadder => LadderDown,
        UpLadder => LadderUp,
        Ultima1DungeonFloor.ForceField => ForceField,
        _ => cell.Fixture switch
        {
            Ultima1DungeonFloor.Chest => Chest,
            Ultima1DungeonFloor.Coffin => Coffin,
            _ => Open
        }
    };

    /// <summary>Whether a cell code is drawn as a wall face: wall, secret door or door.</summary>
    public static bool IsWallFace(int code) => code is Wall or SecretDoor or Door;

    // Projection rows, indexed by distance 0-10 in viewport pixels. A wall face at distance d spans x from WallLeft
    // to WallRight and y from WallTop to WallBottom; each step halves its distance from the centre. The feature rows
    // are recorded in the spec; right-hand and ceiling values mirror the left-hand and floor ones.
    public static int WallLeft(int d) => ViewCentre - (ViewCentre >> Math.Clamp(d, 0, 7));
    public static int WallRight(int d) => ViewRight - WallLeft(d);
    public static int WallTop(int d) => ViewHeight / 2 - 1 - ((ViewHeight / 2 - 1) >> Math.Clamp(d, 0, 6));
    public static int WallBottom(int d) => ViewBottom - WallTop(d);
    public static int Step(int d) => 16 >> Math.Clamp(d, 0, 5);

    // Feature rows (left-hand x values and y values below the centre line), indexed by distance.
    private static readonly int[] DoorNearRow = [16, 72, 100, 114, 121, 124, 127, 127, 127, 127, 127];
    private static readonly int[] DoorFarRow = [48, 88, 108, 118, 123, 124, 127, 127, 127, 127, 127];
    private static readonly int[] InsetRow = [56, 92, 110, 122, 125, 126, 127, 127, 127, 127, 127];
    private static readonly int[] NearFloorRow = [119, 91, 77, 70, 66, 64, 64, 64, 64, 64, 64];
    private static readonly int[] FarFloorRow = [103, 83, 73, 68, 66, 64, 64, 64, 64, 64, 64];
    private static readonly int[] DoorTopRow = [42, 53, 59, 61, 62, 63, 63, 63, 63, 63, 63];

    /// <summary>Near edge of a side door, and of the force field's bars.</summary>
    public static int DoorNear(int d) => DoorNearRow[Clamp(d)];

    /// <summary>Far edge of a side door; at d + 1 the near hole corner, at d + 2 the ladder's rails.</summary>
    public static int DoorFar(int d) => DoorFarRow[Clamp(d)];

    /// <summary>Near corner of a floor or ceiling hole.</summary>
    public static int Inset(int d) => InsetRow[Clamp(d)];

    /// <summary>The right-hand mirror of a left-hand x value.</summary>
    public static int Mirror(int x) => ViewRight - x;

    /// <summary>The ceiling mirror of a floor y value.</summary>
    public static int Flip(int y) => ViewBottom - y;

    /// <summary>Near floor line of holes, ladders and side doors.</summary>
    public static int NearFloor(int d) => NearFloorRow[Clamp(d)];

    /// <summary>Far floor line of holes and side doors.</summary>
    public static int FarFloor(int d) => FarFloorRow[Clamp(d)];

    /// <summary>Top of a side door's far post, and the base of the force field's bars.</summary>
    public static int DoorTop(int d) => DoorTopRow[Clamp(d)];

    private static int Clamp(int d) => Math.Clamp(d, 0, DoorNearRow.Length - 1);

    /// <summary>The picture size used for a creature <paramref name="distance"/> cells ahead (at least 1).</summary>
    public static int CreatureSize(int distance) => Math.Clamp(distance - 1, 0, SpriteDistances - 1);

    /// <summary>The picture size used for a chest or coffin <paramref name="distance"/> cells ahead.</summary>
    public static int ContainerSize(int distance) => Math.Clamp(distance, 0, SpriteDistances - 1);
}
