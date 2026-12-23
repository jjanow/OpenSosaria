using System.Buffers.Binary;

namespace OpenSosaria.Core;

/// <summary>
/// One of the 32 people of a place, by number. The place's file gives the schedule, the look and the conversation. The rest is
/// what the person does now. Its object, if it is on the party's floor, is in the table of objects.
/// </summary>
public readonly struct Ultima5Person
{
    public const int Count = 32, Entries = 3, Hours = 4, RouteLength = 32;
    private const int SaveStart = 0x55A6, ScheduleStart = 0x5D5E - SaveStart, StateStart = 0x5F5E - SaveStart, RouteStart = 0x615E - SaveStart,
        PositionStart = 0x655E - SaveStart, TileStart = 0x659E - SaveStart, PatienceStart = 0x65C2 - SaveStart, RecordLength = 16;
    private readonly byte[] save;
    private readonly int index;
    internal Ultima5Person(byte[] save, int index) => (this.save, this.index) = (save, index);

    /// <summary>What a person does (<see cref="Doing"/>).</summary>
    internal const short Nothing = 0, Stays = 1, WalksToGoal = 2, WalksToLadder = 3, ComesFromAbove = 4, ComesFromBelow = 5,
        GoesUp = 6, GoesDown = 7, IsElsewhere = 8;
    /// <summary>How a person behaves where the schedule puts it (<see cref="Behaviour"/>). Others stand still.</summary>
    internal const byte StrollsNear = 1, Strolls = 2, Flees = 3, StrollsOrGreets = 4, Greets = 5, AttacksWhenNear = 6, Attacks = 7;
    /// <summary>Conversations that are none: one who flees, and one who sends the party away.</summary>
    internal const short Frightened = 0xFD, Hateful = 0xFE;

    /// <summary>The files' part: three entries of behaviour, column, row and floor, and the four hours at which one begins.</summary>
    internal static Span<byte> Schedules(Ultima5State state) => state.Save.AsSpan(ScheduleStart, Count * RecordLength);
    internal static Span<byte> Tiles(Ultima5State state) => state.Save.AsSpan(TileStart, Count);
    internal Span<byte> Schedule => save.AsSpan(ScheduleStart + index * RecordLength, RecordLength);
    internal Span<byte> Behaviour => Schedule[..Entries];
    internal Span<byte> HomeX => Schedule.Slice(3, Entries);
    internal Span<byte> HomeY => Schedule.Slice(6, Entries);
    internal Span<byte> HomeFloor => Schedule.Slice(9, Entries);
    internal Span<byte> Hour => Schedule.Slice(12, Hours);
    /// <summary>The tile, or 0 for no person (659e).</summary>
    public ref byte Tile => ref save[TileStart + index];

    /// <summary>What it does now (5f5e), where it is (5f60 to 5f64), and the tile it came with (5f66).</summary>
    public short Doing { get => Word(0); set => Word(0, value); }
    public short X { get => Word(2); set => Word(2, value); }
    public short Y { get => Word(4); set => Word(4, value); }
    public short Floor { get => Word(6); set => Word(6, value); }
    internal short FirstTile { get => Word(8); set => Word(8, value); }
    /// <summary>The number of its conversation (5f68), of its object (5f6a) and of the entry of its schedule it follows (5f6c).</summary>
    public short Conversation { get => Word(10); set => Word(10, value); }
    public short Object { get => Word(12); set => Word(12, value); }
    public short Entry { get => Word(14); set => Word(14, value); }

    /// <summary>The way to where it goes, as pairs of a number of steps and a direction (615e), and the pair in turn or -1 (655e).</summary>
    internal Span<byte> Route => save.AsSpan(RouteStart + index * RouteLength, RouteLength);
    internal short RoutePosition { get => At(PositionStart + index * 2); set => Put(PositionStart + index * 2, value); }
    /// <summary>How often the way was barred (65c2). From 200 on it counts turns until a new way is looked for.</summary>
    internal short Barred { get => At(PatienceStart + index * 2); set => Put(PatienceStart + index * 2, value); }

    private short Word(int offset) => At(StateStart + index * RecordLength + offset);
    private void Word(int offset, short value) => Put(StateStart + index * RecordLength + offset, value);
    private short At(int offset) => BinaryPrimitives.ReadInt16LittleEndian(save.AsSpan(offset));
    private void Put(int offset, short value) => BinaryPrimitives.WriteInt16LittleEndian(save.AsSpan(offset), value);
}
