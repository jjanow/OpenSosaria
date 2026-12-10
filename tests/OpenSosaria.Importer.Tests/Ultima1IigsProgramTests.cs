using OpenSosaria.Data;
using static System.Buffers.Binary.BinaryPrimitives;
using static OpenSosaria.Importer.Ultima1IigsProgram;

namespace OpenSosaria.Importer.Tests;

public class Ultima1IigsProgramTests
{
    // Synthetic program: the wall and step rows follow their rules; the feature rows hold invented values.
    private static byte[] Program(Action<byte[]>? change = null)
    {
        var program = new byte[Length];
        Row(WallLeftRow, Enumerable.Range(0, 11).Select(Ultima1IigsDungeon.WallLeft));
        Row(WallRightRow, Enumerable.Range(0, 11).Select(Ultima1IigsDungeon.WallRight));
        Row(WallTopRow, Enumerable.Range(0, 11).Select(Ultima1IigsDungeon.WallTop));
        Row(WallBottomRow, Enumerable.Range(0, 11).Select(Ultima1IigsDungeon.WallBottom));
        Row(StepRow, Enumerable.Range(0, 10).Select(Ultima1IigsDungeon.Step));
        int[] near = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        int[] far = [11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21];
        int[] inset = [21, 22, 23, 24, 25, 26, 27, 28, 29, 30];
        Row(DoorNearRow, near);
        Row(DoorFarRow, far);
        Row(DoorNearRightRow, near.Select(x => 255 - x));
        Row(DoorFarRightRow, far.Select(x => 255 - x));
        Row(NearFloorRow, Enumerable.Range(100, 10));
        Row(FarFloorRow, Enumerable.Range(90, 10));
        Row(DoorTopRow, Enumerable.Range(40, 10));
        Row(InsetRow, inset);
        Row(InsetRightRow, inset.Select(x => 255 - x));
        change?.Invoke(program);
        return program;

        void Row(int offset, IEnumerable<int> values)
        {
            foreach (var (value, i) in values.Select((value, i) => (value, i)))
                WriteUInt16LittleEndian(program.AsSpan(offset + 2 * i), (ushort)value);
        }
    }

    [Fact]
    public void ReadsTheSixFeatureRowsAndTheirMirrorsAtTheirLengths()
    {
        var rows = Ultima1IigsProgram.ReadDungeonRows(Program());

        Assert.Equal(Enumerable.Range(1, 10), rows.DoorNearRow);
        Assert.Equal(Enumerable.Range(11, 11), rows.DoorFarRow);
        Assert.Equal(Enumerable.Range(21, 10), rows.InsetRow);
        Assert.Equal(Enumerable.Range(100, 10), rows.NearFloorRow);
        Assert.Equal(Enumerable.Range(90, 10), rows.FarFloorRow);
        Assert.Equal(Enumerable.Range(40, 10), rows.DoorTopRow);
        Assert.Equal(244, rows.DoorFarRight(0));
        Assert.Equal(225, rows.InsetRight(9));
        // A distance past a row's end reads its last value.
        Assert.Equal(10, rows.DoorNear(10));
        Assert.Equal(21, rows.DoorFar(12));
    }

    [Theory]
    [InlineData(DoorNearRightRow)] // a mirror that is not 255 - x
    [InlineData(WallLeftRow + 2)] // a wall row off its rule
    [InlineData(StepRow)] // the step row off its rule
    public void RefusesABuildWhoseTablesDifferFromTheRelease(int offset)
    {
        var program = Program(bytes => bytes[offset] ^= 1);

        Assert.Throws<InvalidDataException>(() => Ultima1IigsProgram.ReadDungeonRows(program));
    }

    // Synthetic flight text: each inline piece is "P" and its position in the piece list, ended by a line break;
    // each name table holds invented names, every index up to the last one read, with bit 7 set on the last letter.
    private static byte[] FlightProgram()
    {
        var program = new byte[Length];
        foreach (var ((_, offset), i) in FlightPieces.Select((piece, i) => (piece, i)))
        {
            var text = System.Text.Encoding.ASCII.GetBytes($"P{i}");
            text.CopyTo(program, offset);
            program[offset + text.Length] = (byte)'~';
        }
        foreach (var table in FlightNames.Select(entry => entry.Table).Distinct())
        {
            var at = table;
            var last = FlightNames.Where(entry => entry.Table == table).Max(entry => entry.Index);
            for (var index = 0; index <= last; index++)
            {
                var name = System.Text.Encoding.ASCII.GetBytes($"N{table:x}x{index} ");
                name.CopyTo(program, at);
                at += name.Length;
                program[at - 1] |= 0x80;
            }
        }
        program[QuestionMarkOperand] = (byte)'?';
        return program;
    }

    private static string Piece(Ultima1IigsFlightLine line) =>
        $"P{Array.FindIndex(FlightPieces, piece => piece.Line == line)}";

    [Fact]
    public void ReadsEveryFlightPieceAndName()
    {
        var lines = ReadFlightText(FlightProgram());

        Assert.Equal(Enum.GetValues<Ultima1IigsFlightLine>().Length, lines.Count);
        Assert.Equal(Piece(Ultima1IigsFlightLine.LiftedOff), lines[Ultima1IigsFlightLine.LiftedOff]);
        Assert.Equal(Piece(Ultima1IigsFlightLine.ToggleOff), lines[Ultima1IigsFlightLine.ToggleOff]);
        Assert.Equal("?", lines[Ultima1IigsFlightLine.QuestionMark]);
        // Names keep their trailing blanks; the refusal backs over them.
        Assert.Equal($"N{0xc3a3:x}x5 ", lines[Ultima1IigsFlightLine.Attack]);
        Assert.Equal($"N{0x85fb:x}x0 ", lines[Ultima1IigsFlightLine.PortBottom]);
    }

    [Fact]
    public void RefusesFlightTextWithAControlCode()
    {
        var program = FlightProgram();
        program[FlightPieces[0].Offset + 1] = 0x0e;

        Assert.Throws<InvalidDataException>(() => ReadFlightText(program));
    }

    [Fact]
    public void RefusesAProgramOfAnotherLength()
    {
        Assert.Throws<InvalidDataException>(() => Ultima1IigsProgram.ReadDungeonRows(new byte[1000]));
    }
}
