namespace OpenSosaria.Core;

/// <summary>
/// The combat field: 11 by 11 cells of tile numbers, up to eight creatures and the four party members. It starts as a
/// CNFLCT file, whose places and ground tiles follow the cells.
/// </summary>
public sealed class Ultima3Battlefield
{
    public const int Size = 11;
    public const int CellCount = Size * Size;
    public const int CreatureCount = 8;
    public const int FileLength = 176;
    /// <summary>The coordinate of a member who is not on the field.</summary>
    internal const byte OffField = 0xFF;
    // Seven unused bytes follow the cells.
    private const int CreatureStart = 0x80, MemberStart = 0xA0;
    private readonly byte[] cells;

    internal Ultima3Battlefield(ReadOnlySpan<byte> file)
    {
        if (file.Length != FileLength)
            throw new ArgumentException($"A combat map has {FileLength} bytes.", nameof(file));
        cells = file[..CellCount].ToArray();
        var creatures = new Ultima3Combatant[CreatureCount];
        for (var i = 0; i < creatures.Length; i++)
            creatures[i] = new()
            {
                X = file[CreatureStart + i],
                Y = file[CreatureStart + CreatureCount + i],
                Ground = file[CreatureStart + 2 * CreatureCount + i]
            };
        Creatures = creatures;
        var members = new Ultima3Combatant[Ultima3Party.MaximumMembers];
        for (var i = 0; i < members.Length; i++)
            members[i] = new()
            {
                X = file[MemberStart + i],
                Y = file[MemberStart + members.Length + i],
                Ground = file[MemberStart + 2 * members.Length + i],
                Tile = file[MemberStart + 3 * members.Length + i]
            };
        Members = members;
    }

    /// <summary>The tile shown at a cell, row by row.</summary>
    public IReadOnlyList<byte> Cells => cells;
    /// <summary>The creatures. One with no hit points left is not there.</summary>
    public IReadOnlyList<Ultima3Combatant> Creatures { get; }
    /// <summary>The party members in marching order. A dead one is off the field.</summary>
    public IReadOnlyList<Ultima3Combatant> Members { get; }

    internal byte this[int x, int y]
    {
        get => cells[y * Size + x];
        set => cells[y * Size + x] = value;
    }

    internal static bool Contains(byte x, byte y) => x < Size && y < Size;

    /// <summary>Finds the living creature at a cell, or -1. The last slot is looked at first.</summary>
    internal int CreatureAt(byte x, byte y)
    {
        for (var i = CreatureCount - 1; i >= 0; i--)
            if (Creatures[i].HitPoints != 0 && Creatures[i].X == x && Creatures[i].Y == y)
                return i;
        return -1;
    }

    internal bool Cleared => Creatures.All(creature => creature.HitPoints == 0);
}

/// <summary>One figure on the combat field.</summary>
public sealed class Ultima3Combatant
{
    public byte X { get; internal set; }
    public byte Y { get; internal set; }
    /// <summary>The tile the figure stands on.</summary>
    public byte Ground { get; internal set; }
    /// <summary>A member's figure. Every creature shows <see cref="Ultima3Session.Foe"/>.</summary>
    public byte Tile { get; internal set; }
    /// <summary>A creature's hit points. A member's are in the character record.</summary>
    public byte HitPoints { get; internal set; }
}
