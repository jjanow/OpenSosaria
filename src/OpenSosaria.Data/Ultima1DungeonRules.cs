using OpenSosaria.Core;

namespace OpenSosaria.Data;

public readonly record struct Ultima1DungeonCell(ushort Geometry, short CreatureIndex, ushort Fixture, ushort HitPoints);

/// <summary>Loads the floor built by the imported DOS rules executable.</summary>
internal sealed class Ultima1DungeonRules(byte[] loadImage)
{
    internal const ushort DataSegment = 0x0d48;
    internal const ushort DownLadder = 6;
    internal const ushort UpLadder = 7;
    private const int Side = 11;
    private const int CellBytes = 8;
    private const int FloorOffset = 0xad56;
    private const int RandomOffset = 0x267c;

    internal (OverworldMap<Ultima1DungeonCell> Floor, ushort RandomState) BuildFloor(
        (int X, int Y) outside, ushort rosterSeed, int depth, (int X, int Y) position,
        Func<DateTimeOffset> readLocalClock, bool clearArrivalCreature)
    {
        var routine = new RealModeRoutine(loadImage, DataSegment);
        routine.WriteData(0x3aaa, rosterSeed);
        routine.WriteData(0x3aac, (ushort)outside.X);
        routine.WriteData(0x3aae, (ushort)outside.Y);
        routine.WriteData(0xad3e, (ushort)position.X);
        routine.WriteData(0xad40, (ushort)position.Y);
        routine.WriteData(0xad50, (ushort)depth);
        routine.Run(entry: 0x4761, displayRoutine: 0x456d, readLocalClock);

        var cells = new Ultima1DungeonCell[Side * Side];
        for (var y = 0; y < Side; y++)
        {
            for (var x = 0; x < Side; x++)
            {
                var source = FloorOffset + (Side * x + y) * CellBytes;
                cells[Side * y + x] = new(routine.ReadData(source), (short)routine.ReadData(source + 2),
                    routine.ReadData(source + 4), routine.ReadData(source + 6));
            }
        }

        // An upward climb clears the creature index only, after the original floor routine returns.
        if (clearArrivalCreature)
        {
            var arrival = Side * position.Y + position.X;
            cells[arrival] = cells[arrival] with { CreatureIndex = -1 };
        }

        return (new(Side, Side, cells), routine.ReadData(RandomOffset));
    }
}
