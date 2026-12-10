using OpenSosaria.Data;
using static System.Buffers.Binary.BinaryPrimitives;

namespace OpenSosaria.Importer;

/// <summary>
/// Reads data tables from the Vitesse program file, the data fork of <c>UltimaI</c>. Offsets are data fork
/// offsets of the 1994 release (iigs-presentation.md, projection rows). The program is read as data only.
/// </summary>
internal static class Ultima1IigsProgram
{
    /// <summary>Length of the 1994 release's data fork; the table offsets below belong to that build.</summary>
    internal const int Length = 90621;

    // Projection rows: 16-bit little-endian words, one per distance from the player's own cell.
    internal const int WallLeftRow = 0x6a3d;
    internal const int WallRightRow = 0x6a53;
    internal const int WallTopRow = 0x6a69;
    internal const int WallBottomRow = 0x6a7f;
    internal const int DoorNearRow = 0x6a95;
    internal const int DoorFarRow = 0x6aa9;
    internal const int DoorNearRightRow = 0x6abf;
    internal const int DoorFarRightRow = 0x6ad3;
    internal const int NearFloorRow = 0x6ae9;
    internal const int FarFloorRow = 0x6afd;
    internal const int DoorTopRow = 0x6b11;
    internal const int InsetRow = 0x6b25;
    internal const int InsetRightRow = 0x6b39;
    internal const int StepRow = 0x6b4d;

    // Entries per row: the wall rows and the door far rows cover distances 0-10, the other feature rows and the step
    // row 0-9.
    internal const int LongRow = 11;
    internal const int ShortRow = 10;

    // The song table: one entry per song in Ultima1IigsSong order, each a sequence resource ID word and the
    // program address word of its instrument list. A list holds resource ID and instrument number words and ends
    // with ffff. A program address plus ProgramBase is a data fork offset.
    internal const int SongTable = 0xb7f6;
    internal const int SongEntryLength = 4;
    internal const int ProgramBase = 0x130;
    internal const int ListEnd = 0xffff;
    private const int MaximumListLength = 7;
    private const int MaximumInstrument = 15;

    /// <summary>Validates the program file's length.</summary>
    internal static void Check(byte[] program)
    {
        if (program.Length != Length)
            throw new InvalidDataException($"Expected the {Length}-byte Vitesse UltimaI data fork.");
    }

    /// <summary>Reads the song table: each song's sequence resource and the instruments its list loads.</summary>
    internal static IReadOnlyList<(Ultima1IigsSong Song, uint Sequence, (uint Resource, int Number)[] Band)> ReadSongs(
        byte[] program)
    {
        Check(program);
        return Enum.GetValues<Ultima1IigsSong>().Select(song =>
        {
            var entry = SongTable + SongEntryLength * (int)song;
            var sequence = Word(entry);
            var list = Word(entry + 2) + ProgramBase;
            var band = new List<(uint Resource, int Number)>();
            for (var at = list; ; at += 4)
            {
                if (at + 2 > program.Length)
                    throw BadTable();
                var resource = Word(at);
                if (resource == ListEnd)
                    break;
                var number = at + 4 > program.Length ? -1 : Word(at + 2);
                if (band.Count == MaximumListLength || resource == 0 || number is < 0 or > MaximumInstrument)
                    throw BadTable();
                band.Add(((uint)resource, number));
            }
            if (sequence is 0 or ListEnd || band.Count == 0)
                throw BadTable();
            return (song, (uint)sequence, band.ToArray());
        }).ToArray();

        int Word(int offset) => ReadUInt16LittleEndian(program.AsSpan(offset, 2));
        static InvalidDataException BadTable() => new("The Vitesse program's song table is not in the expected form.");
    }

    /// <summary>
    /// Reads the six dungeon feature rows and their three right-hand mirrors. The wall and step rows, which the
    /// engine computes, and the mirrors are checked against their rules so a different build is refused.
    /// </summary>
    internal static Ultima1IigsDungeonRows ReadDungeonRows(byte[] program)
    {
        Check(program);
        var rows = new Ultima1IigsDungeonRows(Row(DoorNearRow, ShortRow), Row(DoorFarRow, LongRow),
            Row(InsetRow, ShortRow), Row(NearFloorRow, ShortRow), Row(FarFloorRow, ShortRow),
            Row(DoorTopRow, ShortRow), Row(DoorNearRightRow, ShortRow), Row(DoorFarRightRow, LongRow),
            Row(InsetRightRow, ShortRow));

        for (var d = 0; d < LongRow; d++)
        {
            if (Word(WallLeftRow, d) != Ultima1IigsDungeon.WallLeft(d) ||
                Word(WallRightRow, d) != Ultima1IigsDungeon.WallRight(d) ||
                Word(WallTopRow, d) != Ultima1IigsDungeon.WallTop(d) ||
                Word(WallBottomRow, d) != Ultima1IigsDungeon.WallBottom(d) ||
                (d < ShortRow && Word(StepRow, d) != Ultima1IigsDungeon.Step(d)))
                throw Unexpected();
        }
        if (!Mirrors(rows.DoorNearRow, rows.DoorNearRightRow) || !Mirrors(rows.DoorFarRow, rows.DoorFarRightRow) ||
            !Mirrors(rows.InsetRow, rows.InsetRightRow) ||
            rows.DoorNearRow.Concat(rows.DoorFarRow).Concat(rows.InsetRow).Any(x => x > Ultima1IigsDungeon.ViewCentre) ||
            rows.NearFloorRow.Concat(rows.FarFloorRow).Concat(rows.DoorTopRow).Any(y => y > Ultima1IigsDungeon.ViewBottom))
            throw Unexpected();
        return rows;

        int[] Row(int offset, int count) => Enumerable.Range(0, count).Select(d => Word(offset, d)).ToArray();
        int Word(int offset, int d) => ReadUInt16LittleEndian(program.AsSpan(offset + 2 * d, 2));
        static bool Mirrors(IReadOnlyList<int> left, IReadOnlyList<int> right) =>
            left.Count == right.Count && left.Zip(right).All(pair => pair.Second == Ultima1IigsDungeon.ViewRight - pair.First);
        static InvalidDataException Unexpected() =>
            new("The Vitesse program's dungeon tables differ from the 1994 release.");
    }
}
