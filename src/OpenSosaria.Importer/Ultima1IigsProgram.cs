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

    // Flight text (space-flight.md, "Vitesse flight lines"). Inline strings follow a call to the print routine and
    // end with a zero byte; '~', '|' and '}' break the line, so each piece below starts after one and ends before
    // the next. Name tables hold strings whose last byte has bit 7 set; an entry is a table and its index.
    private const int CommandNames = 0xc3a3;
    private const int TopArrowNames = 0x863a;
    private const int FrontArrowNames = 0x8851;
    private const int PortNames = 0x85fb;
    // The refusal (b342) loads the question mark it prints as an immediate operand.
    internal const int QuestionMarkOperand = 0xb346;

    internal static readonly (Ultima1IigsFlightLine Line, int Table, int Index)[] FlightNames =
    [
        (Ultima1IigsFlightLine.Thrust, TopArrowNames, 0), (Ultima1IigsFlightLine.Retro, TopArrowNames, 1),
        (Ultima1IigsFlightLine.Clockwise, TopArrowNames, 2), (Ultima1IigsFlightLine.CounterClockwise, TopArrowNames, 3),
        (Ultima1IigsFlightLine.Climb, FrontArrowNames, 0), (Ultima1IigsFlightLine.Dive, FrontArrowNames, 1),
        (Ultima1IigsFlightLine.Right, FrontArrowNames, 2), (Ultima1IigsFlightLine.Left, FrontArrowNames, 3),
        (Ultima1IigsFlightLine.Pass, CommandNames, 4), (Ultima1IigsFlightLine.Attack, CommandNames, 5),
        (Ultima1IigsFlightLine.Board, CommandNames, 6), (Ultima1IigsFlightLine.Cast, CommandNames, 7),
        (Ultima1IigsFlightLine.Drop, CommandNames, 8), (Ultima1IigsFlightLine.Enter, CommandNames, 9),
        (Ultima1IigsFlightLine.Fire, CommandNames, 10), (Ultima1IigsFlightLine.Get, CommandNames, 11),
        (Ultima1IigsFlightLine.HyperJump, CommandNames, 12), (Ultima1IigsFlightLine.InformAndSearch, CommandNames, 13),
        (Ultima1IigsFlightLine.Klimb, CommandNames, 14), (Ultima1IigsFlightLine.Noise, CommandNames, 15),
        (Ultima1IigsFlightLine.Open, CommandNames, 16), (Ultima1IigsFlightLine.Quit, CommandNames, 17),
        (Ultima1IigsFlightLine.Ready, CommandNames, 18), (Ultima1IigsFlightLine.Steal, CommandNames, 19),
        (Ultima1IigsFlightLine.Transact, CommandNames, 20), (Ultima1IigsFlightLine.Unlock, CommandNames, 21),
        (Ultima1IigsFlightLine.View, CommandNames, 22), (Ultima1IigsFlightLine.Exit, CommandNames, 23),
        (Ultima1IigsFlightLine.Ztats, CommandNames, 24), (Ultima1IigsFlightLine.Music, CommandNames, 25),
        (Ultima1IigsFlightLine.Help, CommandNames, 26),
        (Ultima1IigsFlightLine.PortBottom, PortNames, 0), (Ultima1IigsFlightLine.PortLeft, PortNames, 1),
        (Ultima1IigsFlightLine.PortTop, PortNames, 2), (Ultima1IigsFlightLine.PortRight, PortNames, 3)
    ];

    internal static readonly (Ultima1IigsFlightLine Line, int Offset)[] FlightPieces =
    [
        (Ultima1IigsFlightLine.Unrecognized, 0xb2c5), (Ultima1IigsFlightLine.ToggleOn, 0xb07f),
        (Ultima1IigsFlightLine.ToggleOff, 0xb087), (Ultima1IigsFlightLine.CountdownSeparator, 0x71cc),
        (Ultima1IigsFlightLine.LiftedOff, 0x729b), (Ultima1IigsFlightLine.NoFuel, 0x72f1),
        (Ultima1IigsFlightLine.DriftForever, 0x72fb), (Ultima1IigsFlightLine.StarMelt, 0x741e),
        (Ultima1IigsFlightLine.Crunch, 0x7456), (Ultima1IigsFlightLine.ShieldDrained, 0x749c),
        (Ultima1IigsFlightLine.Docked, 0x74d2), (Ultima1IigsFlightLine.DockingFee, 0x7515),
        (Ultima1IigsFlightLine.DockingFeeSecond, 0x752f), (Ultima1IigsFlightLine.DockingFeeThird, 0x7547),
        (Ultima1IigsFlightLine.Vacuum, 0x7575), (Ultima1IigsFlightLine.VacuumSecond, 0x7593),
        (Ultima1IigsFlightLine.ChooseShip, 0x761b), (Ultima1IigsFlightLine.ShipPrefix, 0x7661),
        (Ultima1IigsFlightLine.ShipSuffix, 0x7683), (Ultima1IigsFlightLine.PortUnavailable, 0x7691),
        (Ultima1IigsFlightLine.HeatShield, 0x7744), (Ultima1IigsFlightLine.HeatShieldSecond, 0x7761),
        (Ultima1IigsFlightLine.Landed, 0x7784), (Ultima1IigsFlightLine.HyperJumpFrontOnly, 0x7883),
        (Ultima1IigsFlightLine.HyperJumpFrontOnlySecond, 0x7899), (Ultima1IigsFlightLine.SectorScan, 0x78d4),
        (Ultima1IigsFlightLine.ViewDocked, 0x7a4a), (Ultima1IigsFlightLine.ViewDockedSecond, 0x7a60),
        (Ultima1IigsFlightLine.Speed, 0x7b33), (Ultima1IigsFlightLine.Center, 0x7d4c),
        (Ultima1IigsFlightLine.Hit, 0x7e4a), (Ultima1IigsFlightLine.StillSpaceAce, 0x7e95),
        (Ultima1IigsFlightLine.SpaceAceFirst, 0x7ebf), (Ultima1IigsFlightLine.SpaceAceSecond, 0x7edd),
        (Ultima1IigsFlightLine.SpaceAceThird, 0x7ef4), (Ultima1IigsFlightLine.NotEnoughFuel, 0x7f33),
        (Ultima1IigsFlightLine.HyperJumpUnderway, 0x7f5d), (Ultima1IigsFlightLine.Lightspeed, 0x7f82),
        (Ultima1IigsFlightLine.HyperJumpCompleted, 0x7ff4), (Ultima1IigsFlightLine.EnemiesRemain, 0x8081),
        (Ultima1IigsFlightLine.EnemiesRemainSecond, 0x8099), (Ultima1IigsFlightLine.AlienFires, 0x8197),
        (Ultima1IigsFlightLine.PlayerHit, 0x81d2)
    ];

    private const byte LineBreakAtOne = (byte)'~';
    private const byte LineBreak = (byte)'|';
    private const byte LineBreakIfWritten = (byte)'}';
    private const byte NameEnd = 0x80;
    private const int MaximumFlightPiece = 40;
    private const int MaximumNameTable = 27 * MaximumFlightPiece;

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

    /// <summary>Reads the flight line pieces; a piece that is not plain text in the expected place is refused.</summary>
    internal static IReadOnlyDictionary<Ultima1IigsFlightLine, string> ReadFlightText(byte[] program)
    {
        Check(program);
        var lines = new Dictionary<Ultima1IigsFlightLine, string>();
        foreach (var (line, offset) in FlightPieces)
        {
            var end = offset;
            while (end < program.Length &&
                   program[end] is not (0 or LineBreakAtOne or LineBreak or LineBreakIfWritten))
                end++;
            lines.Add(line, Text(offset, end));
        }
        foreach (var (line, table, index) in FlightNames)
        {
            var start = table;
            for (var skipped = 0; skipped < index; start++)
            {
                if (start - table > MaximumNameTable)
                    throw BadText();
                if (program[start] >= NameEnd)
                    skipped++;
            }
            var end = start;
            while (program[end] < NameEnd)
            {
                if (++end - start > MaximumFlightPiece)
                    throw BadText();
            }
            lines.Add(line, Text(start, end) + (char)(program[end] - NameEnd));
        }
        lines.Add(Ultima1IigsFlightLine.QuestionMark, Text(QuestionMarkOperand, QuestionMarkOperand + 1));
        return lines;

        string Text(int start, int end)
        {
            if (end < start || end - start > MaximumFlightPiece ||
                program.AsSpan(start, end - start).ContainsAnyExceptInRange((byte)' ', (byte)'z'))
                throw BadText();
            return System.Text.Encoding.ASCII.GetString(program, start, end - start);
        }

        static InvalidDataException BadText() => new("The Vitesse program's flight text is not in the expected form.");
    }
}
