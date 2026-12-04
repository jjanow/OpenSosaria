using System.Buffers.Binary;
using OpenSosaria.Core;

namespace OpenSosaria.Data.Tests;

public sealed class Ultima1SurfaceSessionTests
{
    [Fact]
    public void BlockedMovementSpendsTimeAndGroundFramesSkipSpriteSlots()
    {
        var surface = new Ultima1SurfaceSession(new(3, 2, [0, 1, 3, 5, 6, 7]), ReadSlot(MakeSlot()), _ => { });

        Assert.True(surface.TryGetGroundFrame((0, 1), out var first));
        Assert.True(surface.TryGetGroundFrame((1, 1), out var second));
        Assert.True(surface.TryGetGroundFrame((2, 1), out var third));
        Assert.Equal((6, 7, 9), ((int)first, (int)second, (int)third));
        Assert.False(surface.TryGetGroundFrame((-1, 1), out _));

        Assert.Equal(OverworldOutcome.ImpassableTerrain, surface.TakeAction(OverworldAction.West));
        Assert.Equal(((1, 0), 1u, 8), (surface.Position, surface.Turns, (int)surface.Food));
        Assert.Equal(OverworldOutcome.ImpassableTerrain, surface.TakeAction(OverworldAction.East));
        Assert.Equal(((1, 0), 2u, 7), (surface.Position, surface.Turns, (int)surface.Food));
        Assert.Equal(OverworldOutcome.Moved, surface.TakeAction(OverworldAction.South));
        Assert.Equal(OverworldOutcome.Waited, surface.TakeAction(OverworldAction.Wait));
        Assert.Equal(((1, 1), 4u, 6), (surface.Position, surface.Turns, (int)surface.Food));
    }

    [Fact]
    public void QuitRetriesTheSameSnapshotAndReloadRestartsTheFoodInterval()
    {
        var original = MakeSlot();
        BinaryPrimitives.WriteUInt32LittleEndian(original.AsSpan(0xac), 0xffff);
        original[0x333] = 99;
        var map = new OverworldMap<byte>(3, 1, [1, 1, 1]);
        Ultima1DosSave? saved = null;
        var writes = 0;
        var surface = new Ultima1SurfaceSession(map, ReadSlot(original), slot =>
        {
            if (++writes == 1)
                throw new IOException("Simulated write failure.");
            saved = slot;
        });
        Assert.Equal(0xffffu, surface.Turns);
        surface.TakeAction(OverworldAction.East);
        Assert.False(surface.TrySaveAndQuit());
        Assert.IsType<IOException>(surface.SaveError);
        Assert.False(surface.HasQuit);
        Assert.True(surface.TrySaveAndQuit());
        Assert.True(surface.HasQuit);
        Assert.Null(surface.SaveError);
        Assert.Throws<InvalidOperationException>(() => surface.TakeAction(OverworldAction.Wait));

        original[0x34] = 2;
        original[0xb8] = 2;
        BinaryPrimitives.WriteUInt32LittleEndian(original.AsSpan(0xac), 0x10000);
        using var written = new MemoryStream();
        Assert.NotNull(saved);
        saved.WriteTo(written);
        Assert.Equal(original, written.ToArray());

        var resumed = new Ultima1SurfaceSession(map, saved, _ => { });
        resumed.TakeAction(OverworldAction.Wait);
        Assert.Equal(((2, 0), 0x10001u, 8), (resumed.Position, resumed.Turns, (int)resumed.Food));
    }

    [Fact]
    public void EmptyFoodStopsTheSessionBeforeTheNextCommand()
    {
        var slot = MakeSlot();
        slot[0x28] = 1;
        var surface = new Ultima1SurfaceSession(new(2, 1, [1, 1]), ReadSlot(slot), _ => { });

        surface.TakeAction(OverworldAction.Wait);
        Assert.True(surface.IsAlive);
        surface.TakeAction(OverworldAction.Wait);
        Assert.Equal(0, surface.Food);
        Assert.False(surface.IsAlive);
        Assert.Throws<InvalidOperationException>(() => surface.TakeAction(OverworldAction.Wait));
    }

    private static byte[] MakeSlot()
    {
        var record = new byte[Ultima1DosSave.RecordLength];
        "Rill"u8.CopyTo(record);
        record[0x16] = 12;
        record[0x28] = 8;
        record[0x34] = 1;
        record[0xb8] = 1;
        return record;
    }

    private static Ultima1DosSave ReadSlot(byte[] record)
    {
        using var stream = new MemoryStream(record);
        return Ultima1DosSave.Read(stream);
    }
}
