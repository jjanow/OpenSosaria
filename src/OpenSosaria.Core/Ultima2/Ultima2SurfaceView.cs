using System.Collections;

namespace OpenSosaria.Core;

/// <summary>Display codes plus the underlying terrain, including a one-cell margin for adjacent terrain.</summary>
public sealed class Ultima2SurfaceView : IReadOnlyList<byte>
{
    /// <summary>The player's column and row in the view.</summary>
    public const int CenterColumn = 9;
    public const int CenterRow = 5;
    private const int Width = Ultima2EndingFrame.ViewWidth;
    private const int Height = Ultima2EndingFrame.ViewHeight;
    private const byte BorderCode = 4;
    private const byte WaterCode = 0x00;
    private const byte GrassCode = 0x04;
    private const byte MountainCode = 0x08;
    private const byte FirstActorCode = 0x16;
    private const byte HorseCode = 0x22;
    private const byte FrigateCode = 0x24;
    private const byte RocketCode = 0x28;
    private const byte FirstPersonCode = 0x30;
    private const byte LastPersonCode = 0x36;
    private const byte FloorCode = 0x38;
    private const byte BlankFloorCode = 0x3A;
    private const byte DoorCode = 0x60;
    private const byte FirstAdventurerCode = 0x78;
    /// <summary>Marks a figure that is part of the map and has no entry in the actor table.</summary>
    public const byte MapFigureSelector = 0x40;
    private readonly byte[] codes;
    private readonly byte[] ground;
    private readonly bool[] outside;
    private readonly byte[] selectors;

    private Ultima2SurfaceView(byte[] codes, byte[] ground, bool[] outside, byte[] selectors, int planet, int profession, bool isAsleep)
    {
        this.codes = codes;
        this.ground = ground;
        this.outside = outside;
        this.selectors = selectors;
        Planet = planet;
        Profession = profession;
        IsAsleep = isAsleep;
    }

    public int Planet { get; }
    public int Profession { get; }
    public bool IsAsleep { get; }
    public int Count => codes.Length;
    public byte this[int index] => codes[index];

    public byte GroundAt(int column, int row)
    {
        if (column < -1 || column > Width || row < -1 || row > Height)
            throw new ArgumentOutOfRangeException(nameof(column), "The terrain cell is outside the surface view.");
        return ground[(row + 1) * (Width + 2) + column + 1];
    }

    /// <summary>Whether a cell, or one in the margin, is beyond the edge of a settlement's map.</summary>
    public bool IsOutside(int column, int row) => outside[(row + 1) * (Width + 2) + column + 1];

    /// <summary>The behaviour selector of the figure drawn in a cell, or zero.</summary>
    public byte SelectorAt(int column, int row) => selectors[row * Width + column];

    internal static Ultima2SurfaceView Build(byte[] cells, (int X, int Y) center, bool wraps, byte centerCode,
        byte doorGround, Ultima2SurfaceActor[]? actors, int planet, int profession = 0, bool isAsleep = false)
    {
        const int mapWidth = Ultima2SurfaceMap.Width;
        var view = new byte[Width * Height];
        var ground = new byte[(Width + 2) * (Height + 2)];
        var outside = new bool[ground.Length];
        var selectors = new byte[Width * Height];
        var tableActors = new Dictionary<int, Ultima2SurfaceActor>();
        foreach (var actor in actors ?? [])
        {
            var index = actor.Y * mapWidth + actor.X;
            if (actor.Tile != 0 && (uint)index < cells.Length && cells[index] == actor.Tile)
                tableActors[index] = actor;
        }
        for (var row = -1; row <= Height; row++)
        for (var column = -1; column <= Width; column++)
        {
            var x = center.X + column - CenterColumn;
            var y = center.Y + row - CenterRow;
            var index = IndexAt(x, y);
            var code = index < 0 ? BorderCode : Code(cells[index]);
            ground[(row + 1) * (Width + 2) + column + 1] = Underlying(x, y);
            outside[(row + 1) * (Width + 2) + column + 1] = index < 0;
            if ((uint)row >= Height || (uint)column >= Width)
                continue;
            view[row * Width + column] = code;
            if (index >= 0 && tableActors.TryGetValue(index, out var actor))
                selectors[row * Width + column] = actor.Selector;
            else if (IsFigure(code))
                selectors[row * Width + column] = MapFigureSelector;
        }

        view[CenterRow * Width + CenterColumn] = centerCode;
        selectors[CenterRow * Width + CenterColumn] = 0;
        return new(view, ground, outside, selectors, planet, profession, isAsleep);

        int IndexAt(int x, int y)
        {
            if (!wraps && ((uint)x >= mapWidth || (uint)y >= mapWidth))
                return -1;
            return (y & (mapWidth - 1)) * mapWidth + (x & (mapWidth - 1));
        }

        // Terrain known from the map or the actor table. Null marks a picture placed in the
        // map without a record of the terrain below it.
        byte? Known(int x, int y)
        {
            var index = IndexAt(x, y);
            if (index < 0)
                return BorderCode;
            if (tableActors.TryGetValue(index, out var actor))
                return Code(actor.Ground);
            var code = Code(cells[index]);
            if (code == DoorCode && actors is not null)
                return Code(doorGround);
            return IsFigure(code) ? null : code;
        }

        byte Underlying(int x, int y)
        {
            if (Known(x, y) is { } known)
                return known;
            byte?[] neighbors = [Known(x - 1, y), Known(x + 1, y), Known(x, y - 1), Known(x, y + 1)];
            var code = Code(cells[IndexAt(x, y)]);
            if (code == FrigateCode && (wraps || neighbors.Contains(WaterCode)))
                return WaterCode;
            // Outdoors a vehicle can only be left on grass.
            if (wraps && code is >= HorseCode and <= RocketCode)
                return GrassCode;
            if (neighbors.Contains(FloorCode))
                return FloorCode;
            return neighbors.FirstOrDefault(neighbor => neighbor is > WaterCode and <= MountainCode) ?? BlankFloorCode;
        }
    }

    private static bool IsFigure(byte code) => code is >= FirstActorCode and <= RocketCode or
        >= FirstPersonCode and <= LastPersonCode or >= FirstAdventurerCode;

    private static byte Code(byte tile) => (byte)((tile >> 1) & 0x7E);

    public IEnumerator<byte> GetEnumerator() => ((IEnumerable<byte>)codes).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
