using System.Buffers.Binary;

namespace OpenSosaria.Core.Tests;

public sealed class Ultima1DosSaveTests
{
    [Fact]
    public void ReadsDosNameAndLittleEndianFieldsAndPreservesTheEntireRecord()
    {
        var record = MakeRecord();
        // Stale bytes after the name, padding, and fields outside the exposed prefix must round-trip.
        record[7] = 0x87;
        record[15] = 0xf4;
        record[0x330] = 0xd3;
        ushort[] fields = [2, 3, 1, 712, 12, 13, 14, 15, 16, 17, 258, 513, 1025];
        for (var index = 0; index < fields.Length; index++)
            BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(0x10 + index * 2), fields[index]);
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(0x32), 3090);
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(0x34), 62);
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(0x36), 125);

        using var source = new MemoryStream(record);
        var save = Ultima1DosSave.Read(source);

        Assert.Equal("Élan!", save.Name);
        ushort[] decodedFields =
        [
            save.RaceIndex, save.ClassIndex, save.SexIndex, save.HitPoints, save.Strength, save.Agility,
            save.Stamina, save.Charisma, save.Wisdom, save.Intelligence, save.Coin, save.Experience, save.Food
        ];
        Assert.Equal(fields, decodedFields);
        Assert.Equal((3090, 62, 125), ((int)save.Seed, (int)save.SurfaceX, (int)save.SurfaceY));
        Assert.True(source.CanRead);
        using var exported = new MemoryStream();
        save.WriteTo(exported);
        Assert.True(exported.CanWrite);
        Assert.Equal(record, exported.ToArray());
    }

    [Fact]
    public void AcceptsANameThatUsesAllFourteenBytes()
    {
        var record = MakeRecord();
        "Test 123-456!?"u8.CopyTo(record);
        using var source = new MemoryStream(record);

        Assert.Equal("Test 123-456!?", Ultima1DosSave.Read(source).Name);
    }

    [Fact]
    public void ReadsSurfaceObjectSlotsThroughTheInclusiveLastIndex()
    {
        var record = MakeRecord();
        WriteObject(0, new(10, 1, 12, 20, 0));
        WriteObject(1, new(21, 4, 13, 20, 350));
        WriteObject(39, new(23, 2, 28, 20, 351));
        record[0xaa] = 1;

        using var source = new MemoryStream(record);
        var save = Ultima1DosSave.Read(source);
        Assert.Equal(
            [new(10, 1, 12, 20, 0), new(21, 4, 13, 20, 350)],
            save.ReadSurfaceObjects());
        using var exported = new MemoryStream();
        save.WriteTo(exported);
        Assert.Equal(record, exported.ToArray());

        record[0xaa] = 39;
        source.Position = 0;
        var fullTable = Ultima1DosSave.Read(source).ReadSurfaceObjects();
        Assert.Equal(40, fullTable.Count);
        Assert.Equal(new Ultima1DosSurfaceObject(23, 2, 28, 20, 351), fullTable[^1]);

        void WriteObject(int index, Ultima1DosSurfaceObject obj)
        {
            var bytes = record.AsSpan(0xb4 + index * 16);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes, obj.Frame);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes[2..], obj.GroundFrame);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes[4..], obj.X);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes[6..], obj.Y);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes[8..], obj.HitPoints);
        }
    }

    [Theory]
    [InlineData(40)]
    [InlineData(65535)]
    public void InvalidObjectIndexDoesNotPreventRawRosterRoundTrip(int index)
    {
        var record = MakeRecord();
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(0xaa), (ushort)index);
        using var source = new MemoryStream(record);
        var save = Ultima1DosSave.Read(source);

        Assert.Throws<InvalidDataException>(() => save.ReadSurfaceObjects());
        using var exported = new MemoryStream();
        save.WriteTo(exported);
        Assert.Equal(record, exported.ToArray());
    }

    [Theory]
    [InlineData(819)]
    [InlineData(821)]
    public void RejectsIncorrectRecordLength(int length)
    {
        using var source = new MemoryStream(new byte[length]);

        Assert.Contains("exactly 820 bytes", Assert.Throws<InvalidDataException>(() => Ultima1DosSave.Read(source)).Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsEmptyOrUnterminatedNames(bool fillName)
    {
        var record = new byte[Ultima1DosSave.RecordLength];
        if (fillName)
            Array.Fill(record, (byte)'A', 0, 15);
        using var source = new MemoryStream(record);

        Assert.Contains("roster name", Assert.Throws<InvalidDataException>(() => Ultima1DosSave.Read(source)).Message);
    }

    private static byte[] MakeRecord()
    {
        var record = new byte[Ultima1DosSave.RecordLength];
        record[0] = 0x90; // É in DOS code page 437.
        "lan!"u8.CopyTo(record.AsSpan(1));
        return record;
    }
}
