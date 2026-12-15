using OpenSosaria.Data;
using static OpenSosaria.Importer.Ultima2DosEncoding;

namespace OpenSosaria.Importer.Tests;

public sealed class Ultima2DosEncodingTests
{
    [Fact]
    public void SurfaceAndInteriorCellsKeepTheirFullByteAndDiskQualifiedKey()
    {
        var player = new Ultima2DosMapId(Ultima2DosDisk.PlayerMaster, 4, 0);
        var galaxy = new Ultima2DosMapId(Ultima2DosDisk.Galactic, 4, 0);
        Assert.Equal("map/player-master/40", player.Key("map"));
        Assert.Equal("map/galactic/40", galaxy.Key("map"));

        var cells = new byte[MapBytes];
        cells[^1] = 0xE7;
        Assert.Equal(0xE7, DecodeMap(galaxy, cells).Cell(63, 63));
        var interior = DecodeMap(galaxy with { Area = 5 }, cells);
        Assert.Equal(0xE7, interior.Cell(15, 15, 15));
        Assert.Throws<ArgumentOutOfRangeException>(() => interior.Cell(0, 0, 16));
    }

    [Fact]
    public void ActorEditRebuildsTheCorrectColumnAndKeepsUnusedSlots()
    {
        var source = Enumerable.Range(0, ActorBytes).Select(value => (byte)value).ToArray();
        source[3 * ActorSlots + 31] = 0;
        var slots = DecodeActors(source);

        Assert.Equal(31, slots[31].X);
        Assert.Equal(63, slots[31].Y);
        Assert.Equal(95, slots[31].HitPoints);
        Assert.False(slots[31].IsOccupied);
        Assert.Equal(255, slots[31].DeltaOrCandidateY);

        slots[31] = slots[31] with { HitPoints = 0xF4 };
        var actual = new byte[ActorBytes];
        EncodeActors(slots, actual);
        source[2 * ActorSlots + 31] = 0xF4;
        Assert.Equal(source, actual);
    }

    [Fact]
    public void DialogueMasksHighBitsAndKeepsEmptyEntriesAndAnUnterminatedTail()
    {
        var source = new byte[DialogueBytes];
        source[1] = 0xC1;
        source[2] = 0x8D;
        source[^1] = 0xD4;
        var dialogue = DecodeDialogue(source);
        Assert.Equal("A\r", dialogue.Line(1));
        Assert.Equal("", dialogue.Line(2));
        Assert.Null(dialogue.Line(dialogue.Entries.Length + 1));
        Assert.Equal(new byte[] { 0xD4 }, dialogue.UnterminatedTail);

        var actual = new byte[source.Length];
        EncodeDialogue(dialogue, actual);
        Assert.Equal(source, actual);
    }

    [Fact]
    public void MonsterListsRetainThePatternAndUnusedPageBytes()
    {
        var source = new byte[Ultima2DosMonsterArt.Length];
        source[0x7F] = 0x31;
        source[0x80] = 4;
        source[0x81] = 0x7D;
        source[0x103] = 0x55;
        source[0x700] = 12;
        source[0x701] = 0xAF;

        var graphics = DecodeMonsters(source);
        var art = new Ultima2DosMonsterArt(graphics);
        Assert.Equal(new Ultima2DosMonsterPoint(4, 29, 3), Assert.Single(art.Points(2, 2)));
        Assert.Equal(new Ultima2DosMonsterPoint(12, 15, 5), Assert.Single(art.Points(7, 1)));
        Assert.Empty(art.Points(0, 7));

        var actual = new byte[source.Length];
        EncodeMonsters(graphics, actual);
        Assert.Equal(source, actual);
    }

    [Theory]
    [InlineData(256)]
    [InlineData(384)]
    public void OriginalSaveReadsPackedNumbersAndKeepsReservedAndTrailingBytes(int length)
    {
        var source = new byte[length];
        "Player"u8.CopyTo(source);
        source[0x12] = 3;
        source[0x1B] = 0x04;
        source[0x1C] = 0x23;
        source[0x1D] = 0x04;
        source[0x1E] = 0x00;
        source[0x1F] = 0x35;
        source[0xAF] = 0x21;
        source[^1] = 0x7B;

        using var input = new MemoryStream(source);
        var save = Ultima2DosSave.Read(input);
        Assert.False(save.IsEmpty);
        Assert.Equal("Player", save.Name);
        Assert.Equal(3, save.Race);
        Assert.Equal(423, save.HitPoints);
        Assert.Equal(40035, save.FoodHundredths);
        Assert.Equal(21, save.ItemAmount(15));
        using var output = new MemoryStream();
        save.Write(output);
        Assert.Equal(source, output.ToArray());
    }
}
