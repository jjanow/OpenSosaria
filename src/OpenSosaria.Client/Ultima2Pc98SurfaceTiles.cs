using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The PC-9801 picture records that show one cell of the DOS view.</summary>
internal readonly record struct Ultima2Pc98SurfaceCell(int Ground, int Coast, int Actor, bool IsStatic = false);

/// <summary>The correspondence between DOS surface pictures and the PC-9801 edition's.</summary>
internal static class Ultima2Pc98SurfaceTiles
{
    internal const int Water = 0;
    internal const int Fire = 5;
    internal const int Guard = 64;
    internal const int Swing = 98;
    internal const int Burst = 99;
    private const int LetterI = 24;
    private const int LockedDoor = 51;
    internal const int TimeDoor = 43;
    private const int Asleep = 50;
    private const int FirstActor = 52;
    private const int LastActor = 97;
    private const int FirstAdventurer = 74;
    private const int Ruler = 72;
    private const int OtherRuler = 70;
    private const byte OtherRulerSelector = 132;
    private const int DosLetterI = 40;
    private const int DosTimeDoor = 48;
    private const int DosFirstSign = 30;
    private const int DosLastSign = 59;
    private const int DosFirstAdventurer = 60;
    // The DOS view has one extra row above this one and one extra column at the right.
    private const int FirstDosRow = 1;
    private const int CenterRow = Ultima2SurfaceView.CenterRow - FirstDosRow;

    // Index: DOS picture. DOS 21 is the shield (armour) and 22 the sword (weapons).
    private static readonly int[] Records =
    [
        0, 1, 2, 3, 4, 7, 8, 9, 10, 11, 12, 52, 54, 56, 58, 60,
        62, 46, 47, 48, 49, 45, 44, Fire, Guard, 66, 68, Ruler, 6, 13, 14, 15,
        16, 17, 18, 19, 20, 21, 22, 23, LetterI, 25, 26, 27, 28, 29, 30, 31,
        TimeDoor, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, FirstAdventurer, 76, 78, 80
    ];

    // Index: which neighbours are land, as north 1, east 2, south 4 and west 8.
    private static readonly int[] Coasts = [0, 101, 103, 105, 100, 102, 104, 106,
        107, 109, 111, 113, 108, 110, 112, 114];

    internal static bool HasTwoFrames(Ultima2Pc98SurfaceCell cell) =>
        !cell.IsStatic && cell.Actor is >= FirstActor and <= LastActor;

    /// <summary>The pictures at a column and row of the 19 by 9 view.</summary>
    internal static Ultima2Pc98SurfaceCell At(IReadOnlyList<byte> codes, int column, int row)
    {
        var dosRow = row + FirstDosRow;
        var dos = codes[dosRow * Ultima2EndingFrame.ViewWidth + column] / 2;
        if (codes is not Ultima2SurfaceView view)
            return new(Records[dos], 0, 0);
        // The original replaces the map cell under a time door, so the picture has no ground.
        if (dos == DosTimeDoor)
            return new(TimeDoor, 0, 0);
        var dosGround = view.GroundAt(column, dosRow) / 2;
        var isPlayer = column == Ultima2SurfaceView.CenterColumn && row == CenterRow;
        var ground = Records[dosGround];
        if (dosGround == DosLetterI && !IsSign(view, column - 1, dosRow) && !IsSign(view, column + 1, dosRow))
            ground = LockedDoor;
        var coast = ground == Water ? CoastTile(view, column, dosRow) : 0;
        var actor = dos == dosGround && !isPlayer ? 0 : Records[dos];
        if (isPlayer && view.IsAsleep)
            actor = Asleep;
        else if (isPlayer && dos >= DosFirstAdventurer)
            actor = FirstAdventurer + 2 * view.Profession;
        else if (actor == Ruler && view.SelectorAt(column, dosRow) == OtherRulerSelector)
            actor = OtherRuler;
        return new(ground, coast, actor, view.SelectorAt(column, dosRow) == Ultima2SurfaceView.MapFigureSelector);
    }

    /// <summary>The picture record of one square of a whole map, without the coast and figures.</summary>
    internal static int MapRecord(Ultima2DosMap map, int x, int y)
    {
        var dos = Dos(x);
        return dos == DosLetterI && !IsSignAt(x - 1) && !IsSignAt(x + 1) ? LockedDoor : Records[dos];

        int Dos(int column) => (map.Cell(column, y) & 0xFF) / 4;
        bool IsSignAt(int column) => column >= 0 && column < map.Width && IsSign(Dos(column));
    }

    /// <summary>The ground and the coast of a cell of the map of what was seen.</summary>
    /// <param name="code">The code of the cell at a distance across and down, or -1 for one that was not seen.</param>
    internal static Ultima2Pc98SurfaceCell MapCell(Func<int, int, int> code)
    {
        var dos = code(0, 0) / 2;
        var ground = dos == DosLetterI && !IsSignAt(-1) && !IsSignAt(1) ? LockedDoor : Records[dos];
        var coast = ground != Water ? 0 : Coasts[(IsLand(0, -1) ? 1 : 0) | (IsLand(1, 0) ? 2 : 0) | (IsLand(0, 1) ? 4 : 0) | (IsLand(-1, 0) ? 8 : 0)];
        return new(ground, coast, 0);

        bool IsSignAt(int across) => code(across, 0) >= 0 && IsSign(code(across, 0) / 2);
        bool IsLand(int across, int down) => code(across, down) > 0;
    }

    // DOS shows a locked door with the letter I. Signs are written across, and no door has a sign beside it.
    private static bool IsSign(Ultima2SurfaceView view, int column, int row) =>
        IsSign(view.GroundAt(column, row) / 2);

    private static bool IsSign(int dos) => dos is >= DosFirstSign and <= DosLastSign and not DosTimeDoor;

    internal static int CoastTile(Ultima2SurfaceView view, int column, int row)
    {
        return Coasts[(IsLand(column, row - 1) ? 1 : 0) | (IsLand(column + 1, row) ? 2 : 0) |
            (IsLand(column, row + 1) ? 4 : 0) | (IsLand(column - 1, row) ? 8 : 0)];

        // Water at the edge of a settlement's map has no shore on the outer side.
        bool IsLand(int x, int y) => view.GroundAt(x, y) != Water && !view.IsOutside(x, y);
    }
}
