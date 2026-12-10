using System.Buffers.Binary;
using System.Text;
using OpenSosaria.Core;

namespace OpenSosaria.Data.Tests;

public sealed class Ultima1SessionTests
{
    private static readonly Ultima1Rules NoSpawns = new([0], new ushort[15], new ushort[15], [0, 1],
        [100, 0, 0, 0, 0, 0, 0, 0], [2, 1, 2, 3, 4, 3, 1, 0]);

    [Fact]
    public void BlockedMovementSpendsTimeAndGroundFramesSkipSpriteSlots()
    {
        var surface = Start(new(3, 2, [0, 1, 3, 5, 6, 7]), MakeSlot());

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
    public void SurfaceFrameUsesFirstSavedObjectThenGroundAndFollowsThePlayerMarker()
    {
        var slot = MakeSlot();
        BinaryPrimitives.WriteUInt16LittleEndian(slot.AsSpan(0xaa), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(slot.AsSpan(0xb4), 10);
        BinaryPrimitives.WriteUInt16LittleEndian(slot.AsSpan(0xc4), 6);
        BinaryPrimitives.WriteUInt16LittleEndian(slot.AsSpan(0xc8), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(slot.AsSpan(0xd4), 27);
        BinaryPrimitives.WriteUInt16LittleEndian(slot.AsSpan(0xd8), 2);
        var surface = Start(new(3, 1, [0, 1, 0]), slot);

        Assert.False(surface.TryGetSurfaceFrame((-1, 0), out _));
        Assert.True(surface.TryGetSurfaceFrame((0, 0), out var water));
        Assert.Equal(0, water);
        Assert.True(surface.TryGetSurfaceFrame((1, 0), out var player));
        Assert.Equal(10, player);
        Assert.True(surface.TryGetSurfaceFrame((2, 0), out var firstObject));
        Assert.Equal(6, firstObject);

        Assert.Equal(OverworldOutcome.Moved, surface.TakeAction(OverworldAction.East));
        Assert.True(surface.TryGetSurfaceFrame((1, 0), out var revealedGround));
        Assert.Equal(1, revealedGround);
        Assert.True(surface.TryGetSurfaceFrame((2, 0), out var overlappingPlayer));
        Assert.Equal(10, overlappingPlayer);
    }

    [Fact]
    public void ViewportWrapsBothAxesAndKeepsTheFirstVisibleObject()
    {
        var slot = MakeSlot();
        SetPosition(slot, 0, 0);
        PutObject(slot, 1, 6, x: 21, y: 0, hits: 0);
        PutObject(slot, 2, 27, x: 21, y: 0, hits: 10);
        var tiles = Enumerable.Repeat((byte)1, 22 * 11).ToArray();
        tiles[7 * 22 + 13] = 2;
        var surface = Start(new(22, 11, tiles), slot);

        var view = surface.CaptureViewport();

        Assert.Equal((19, 9), (view.Width, view.Height));
        Assert.True(view.TryGetTerrain((0, 0), out var northwest));
        Assert.True(view.TryGetTerrain((8, 4), out var west));
        Assert.True(view.TryGetTerrain((9, 4), out var center));
        Assert.Equal((2, 6, 10), ((int)northwest, (int)west, (int)center));
        Assert.Equal(OverworldOutcome.Moved, surface.TakeAction(OverworldAction.West));

        var moved = surface.CaptureViewport();
        Assert.True(moved.TryGetTerrain((9, 4), out var movedCenter));
        Assert.True(moved.TryGetTerrain((10, 4), out var oldPosition));
        Assert.Equal((10, 1), ((int)movedCenter, (int)oldPosition));
        Assert.True(view.TryGetTerrain((8, 4), out var previousWest));
        Assert.Equal(6, previousWest);
    }

    [Fact]
    public void GroundViewportShowsTheTerrainUnderObjectsInTheSameGrid()
    {
        var slot = MakeSlot();
        SetPosition(slot, 0, 0);
        PutObject(slot, 1, 27, x: 21, y: 0, hits: 10);
        var tiles = Enumerable.Repeat((byte)1, 22 * 11).ToArray();
        tiles[0 * 22 + 21] = 0;
        tiles[7 * 22 + 13] = 7;
        var surface = Start(new(22, 11, tiles), slot);

        var objects = surface.CaptureViewport();
        var ground = surface.CaptureGroundViewport();

        Assert.Equal((objects.Width, objects.Height), (ground.Width, ground.Height));
        Assert.True(objects.TryGetTerrain((8, 4), out var creature));
        Assert.True(ground.TryGetTerrain((8, 4), out var water));
        Assert.True(ground.TryGetTerrain((9, 4), out var underPlayer));
        Assert.True(ground.TryGetTerrain((0, 0), out var dungeon));
        Assert.Equal((27, 0, 1, 9), ((int)creature, (int)water, (int)underPlayer, (int)dungeon));
    }

    [Fact]
    public void IdleDeadlineUsesTheCommonTurnAndRestartsAfterAnExplicitCommand()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x28, 1);
        SetPosition(slot, 10, 7);
        PutObject(slot, 1, 27, x: 12, y: 7, hits: 10);
        var surface = Start(new(15, 10, Enumerable.Repeat((byte)1, 150).ToArray()), slot);

        for (var poll = 0; poll < 1499; poll++)
            Assert.False(surface.PollIdle());
        Assert.Equal(((10, 7), 0u), (surface.Position, surface.Turns));

        surface.TakeAction(OverworldAction.Wait);
        Assert.Empty(surface.LastHostileAttacks);
        for (var poll = 0; poll < 1499; poll++)
            Assert.False(surface.PollIdle());
        Assert.Equal(1u, surface.Turns);

        Assert.True(surface.PollIdle());
        Assert.True(Assert.Single(surface.LastHostileAttacks).ReachedPlayer);
        Assert.Equal(((10, 7), 2u, 0), (surface.Position, surface.Turns, (int)surface.Food));
        Assert.False(surface.IsAlive);
        Assert.False(surface.PollIdle());
    }

    [Theory]
    [InlineData(Ultima1OutdoorCommand.Drop, "Discard?")]
    [InlineData(Ultima1OutdoorCommand.Get, "Take?")]
    [InlineData(Ultima1OutdoorCommand.HyperJump, "Warp?")]
    [InlineData(Ultima1OutdoorCommand.Klimb, "Ladder?")]
    [InlineData(Ultima1OutdoorCommand.Open, "Unseal?")]
    [InlineData(Ultima1OutdoorCommand.Steal, "Pilfer?")]
    [InlineData(Ultima1OutdoorCommand.Transact, "Trade?")]
    [InlineData(Ultima1OutdoorCommand.Unlock, "Release?")]
    [InlineData(Ultima1OutdoorCommand.ViewChange, "Perspective?")]
    [InlineData(Ultima1OutdoorCommand.Escape, "Pardon?")]
    [InlineData(Ultima1OutdoorCommand.Unrecognized, "Pardon?")]
    public void OutdoorRefusalUsesImportedTextAndSpendsOneCommonTurn(Ultima1OutdoorCommand command, string response)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x38, 1);
        SetPosition(slot, 1, 1);
        PutObject(slot, 1, 27, x: 2, y: 1, hits: 10);
        var surface = Start(new(3, 3, Enumerable.Repeat((byte)1, 9).ToArray()), slot, InventoryRules());
        surface.TakeAction(OverworldAction.Wait);
        for (var poll = 0; poll < 1499; poll++)
            Assert.False(surface.PollIdle());

        Assert.Equal(new Ultima1OutdoorResponse(response, true), surface.TakeAction(command));

        Assert.Equal(((1, 1), 2u, 7), (surface.Position, surface.Turns, (int)surface.Food));
        Assert.True(Assert.Single(surface.LastHostileAttacks).ReachedPlayer);
        Assert.True(surface.Character.SoundEnabled);
        Assert.False(surface.PollIdle());
    }

    [Fact]
    public void NoiseTogglesTheSavedSoundWordAndLeavesRefusalsSilentWhenMuted()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x38, 7);
        var map = new OverworldMap<byte>(3, 1, [1, 1, 1]);
        var rules = InventoryRules();
        Ultima1DosSave? written = null;
        var surface = new Ultima1Session(map, ReadSlot(slot), save => written = save, rules, default);

        Assert.Equal(new Ultima1OutdoorResponse("Audio out", false), surface.TakeAction(Ultima1OutdoorCommand.Noise));
        Assert.False(surface.Character.SoundEnabled);
        Assert.Equal(new Ultima1OutdoorResponse("Discard?", false), surface.TakeAction(Ultima1OutdoorCommand.Drop));
        Assert.True(surface.TrySaveAndQuit());
        Assert.False(written!.SoundEnabled);
        Assert.Equal((2u, 7), (written.SurfaceTurns, (int)written.Food));

        var resumed = new Ultima1Session(map, written, _ => { }, rules, default);
        Assert.Equal(new Ultima1OutdoorResponse("Audio up", false), resumed.TakeAction(Ultima1OutdoorCommand.Noise));
        Assert.Equal(new Ultima1OutdoorResponse("Pardon?", true), resumed.TakeAction(Ultima1OutdoorCommand.Unrecognized));
        using var stream = new MemoryStream();
        resumed.CaptureCharacter().WriteTo(stream);
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(stream.ToArray().AsSpan(0x38)));
        Assert.Equal((4u, 6), (resumed.Turns, (int)resumed.Food));
    }

    [Fact]
    public void StarvationRestoresHitsAndFoodBeforeResumingWithoutSpendingATurn()
    {
        var slot = MakeSlot();
        SetPosition(slot, 49, 40);
        SetWord(slot, 0x24, 200);
        SetWord(slot, 0x28, 1);
        var map = new OverworldMap<byte>(168, 156, Enumerable.Repeat((byte)1, 168 * 156).ToArray());
        var surface = Start(map, slot, InventoryRules());

        surface.TakeAction(OverworldAction.Wait);
        surface.TakeAction(OverworldAction.Wait);

        Assert.False(surface.IsAlive);
        Assert.Equal((0, 0, 0), ((int)surface.Character.HitPoints, (int)surface.Food, (int)surface.Coin));
        Assert.Equal("Rill falls", surface.Resurrection!.DeathNotice);
        Assert.Null(surface.Resurrection.ResurrectionNotice);
        Assert.Throws<InvalidOperationException>(() => surface.TakeAction(OverworldAction.Wait));
        Assert.Throws<InvalidOperationException>(() => surface.TrySaveAndQuit());
        Assert.False(surface.PollIdle());

        Assert.False(surface.AdvanceResurrection(79));
        Assert.Equal(0, surface.Character.HitPoints);
        Assert.False(surface.AdvanceResurrection(1));
        Assert.Equal("Returning", surface.Resurrection!.ResurrectionNotice);
        Assert.Equal((1, 0), ((int)surface.Character.HitPoints, (int)surface.Food));
        Assert.False(surface.AdvanceResurrection(98));
        Assert.Equal((99, 0), ((int)surface.Character.HitPoints, (int)surface.Food));
        Assert.False(surface.AdvanceResurrection(1));
        Assert.Equal(1, surface.Food);
        Assert.False(surface.AdvanceResurrection(98));
        Assert.Equal(99, surface.Food);
        Assert.False(surface.IsAlive);
        Assert.True(surface.AdvanceResurrection(1));

        Assert.True(surface.IsAlive);
        Assert.Null(surface.Resurrection);
        Assert.Equal(((43, 46), 2u, 99), (surface.Position, surface.Turns, (int)surface.Food));
        surface.TakeAction(OverworldAction.Wait);
        Assert.Equal((3u, 99), (surface.Turns, (int)surface.Food));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65535)]
    public void DepletedMountedSaveResurrectsWithTheDosInventoryAndObjectPenalties(ushort hits)
    {
        var slot = MakeSlot();
        SetPosition(slot, 49, 40);
        SetWord(slot, 0x16, hits);
        SetWord(slot, 0x24, 32);
        SetWord(slot, 0x26, 77);
        SetWord(slot, 0x2a, 2);
        SetWord(slot, 0x2c, 4);
        SetWord(slot, 0x2e, 3);
        SetWord(slot, 0x30, 2);
        SetWord(slot, 0x50, 1);
        SetWord(slot, 0x5a, 2);
        SetWord(slot, 0x60, ushort.MaxValue);
        SetWord(slot, 0x64, 3);
        SetWord(slot, 0x7e, 5);
        SetWord(slot, 0x88, 6);
        SetWord(slot, 0x9a, 2);
        PutObject(slot, 0, 12, x: 49, y: 40, hits: 7);
        PutObject(slot, 1, 12, x: 48, y: 40, hits: 0);
        PutObject(slot, 2, 27, x: 48, y: 40, hits: 20);
        PutObject(slot, 3, 29, x: 110, y: 40, hits: 30);
        PutObject(slot, 4, 15, x: 46, y: 43, hits: 0);
        PutObject(slot, 5, 31, x: 120, y: 130, hits: 40);
        var tiles = new byte[168 * 156];
        tiles[43 * 168 + 45] = 2;
        var surface = Start(new(168, 156, tiles), slot);

        Assert.False(surface.IsAlive);
        Assert.True(surface.AdvanceResurrection(int.MaxValue));
        Assert.False(surface.AdvanceResurrection(1));
        Assert.Equal(((45, 43), 0u, 99), (surface.Position, surface.Turns, (int)surface.Food));

        var save = surface.CaptureCharacter();
        Assert.Equal((99, 0, 77), ((int)save.HitPoints, (int)save.Coin, (int)save.Experience));
        Assert.Equal((0, 0, 0, 0), ((int)save.WeaponIndex, (int)save.SpellIndex, (int)save.ArmourIndex,
            (int)save.TransportIndex));
        Assert.Equal(ushort.MaxValue, save.GetWeaponQuantity(0));
        Assert.All(Enumerable.Range(1, 15), index => Assert.Equal(0, save.GetWeaponQuantity(index)));
        Assert.Equal((1, 2, 6, 1), ((int)save.GetGemQuantity(2), (int)save.GetArmourQuantity(3),
            (int)save.GetSpellQuantity(4), (int)save.GetTransportQuantity(2)));
        Assert.Equal(new Ultima1DosSurfaceObject[] { new(10, 2, 45, 43, 7), new(27, 0, 48, 40, 20),
            new(15, 0, 46, 43, 0) }, save.ReadSurfaceObjects());
    }

    [Fact]
    public void ResurrectionWithoutAnEligibleSiteReturnsControlWithCommandsSuspended()
    {
        var slot = MakeSlot();
        SetPosition(slot, 0, 0);
        SetWord(slot, 0x16, 0);
        var surface = Start(new(168, 156, new byte[168 * 156]), slot);

        Assert.False(surface.AdvanceResurrection(278));
        Assert.True(surface.Resurrection!.SiteUnavailable);
        Assert.Equal(((0, 0), 0u, 99, 99), (surface.Position, surface.Turns, (int)surface.Character.HitPoints,
            (int)surface.Food));
        Assert.False(surface.IsAlive);
        Assert.False(surface.AdvanceResurrection(int.MaxValue));
        Assert.False(surface.PollIdle());
    }

    [Theory]
    [InlineData(1, 0, false)]
    [InlineData(2, 2, true)]
    [InlineData(3, 0, true)]
    [InlineData(3, 1, false)]
    [InlineData(4, 0, true)]
    [InlineData(4, 3, false)]
    [InlineData(5, 0, true)]
    [InlineData(5, 2, false)]
    [InlineData(5, 3, false)]
    [InlineData(6, 1, false)]
    [InlineData(7, 1, false)]
    public void MountedMovementUsesSavedTransportAndSpendsBlockedTurns(int transport, int tile, bool moves)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x30, (ushort)transport);
        var surface = Start(new(3, 1, [1, 1, (byte)tile]), slot);

        Assert.Equal(moves ? OverworldOutcome.Moved : OverworldOutcome.ImpassableTerrain,
            surface.TakeAction(OverworldAction.East));
        Assert.Equal(((moves ? 2 : 1, 0), 1u), (surface.Position, surface.Turns));
    }

    [Fact]
    public void MountedSaveKeepsTheTransportThroughAWorldSeam()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x30, 3);
        SetPosition(slot, 167, 70);
        PutObject(slot, 0, 13, x: 167, y: 70, hits: 0);
        PutObject(slot, 1, 27, x: 164, y: 70, hits: 10);
        var tiles = new byte[168 * 156];
        tiles[147 * 168] = 2;
        Ultima1DosSave? saved = null;
        var surface = new Ultima1Session(new(168, 156, tiles), ReadSlot(slot), save => saved = save,
            NoSpawns, default);

        Assert.Equal(OverworldOutcome.Moved, surface.TakeAction(OverworldAction.East));
        Assert.Equal(((0, 147), 1u, 8), (surface.Position, surface.Turns, (int)surface.Food));
        surface.TakeAction(OverworldAction.Wait);
        Assert.Equal(8, surface.Food);
        surface.TakeAction(OverworldAction.Wait);
        Assert.Equal(7, surface.Food);
        Assert.Equal(3, surface.TransportIndex);
        Assert.True(surface.TrySaveAndQuit());
        Assert.False(surface.PollIdle());

        Assert.NotNull(saved);
        Assert.Equal(3, saved.TransportIndex);
        var marker = Assert.Single(saved.ReadSurfaceObjects());
        Assert.Equal((13, 0, 147), ((int)marker.Frame, (int)marker.X, (int)marker.Y));
        Assert.Equal(((0, 147), 3u, 7), (((int)saved.SurfaceX, (int)saved.SurfaceY), saved.SurfaceTurns, (int)saved.Food));
    }

    [Fact]
    public void MountedPursuitUsesTheTransportThreshold()
    {
        var slot = MakeSlot();
        SetPosition(slot, 10, 7);
        PutObject(slot, 1, 27, x: 12, y: 7, hits: 10);
        var map = new OverworldMap<byte>(15, 10, Enumerable.Repeat((byte)1, 150).ToArray());
        var foot = Start(map, slot);
        SetWord(slot, 0x30, 1);
        var horse = Start(map, slot);

        foot.TakeAction(OverworldAction.Wait);
        horse.TakeAction(OverworldAction.Wait);

        Assert.True(foot.TryGetSurfaceFrame((11, 7), out var moved));
        Assert.True(horse.TryGetSurfaceFrame((12, 7), out var stationary));
        Assert.Equal(27, moved);
        Assert.Equal(27, stationary);
    }

    [Theory]
    [InlineData(11, 1)]
    [InlineData(12, 2)]
    [InlineData(13, 3)]
    [InlineData(14, 4)]
    [InlineData(15, 4)]
    [InlineData(16, 5)]
    public void BoardAndExitKeepTheVehicleFrameAndCompactWholeSlots(int frame, int transport)
    {
        var slot = MakeSlot();
        PutObject(slot, 0, 10, x: 1, y: 0, hits: 0);
        PutObject(slot, 1, (ushort)frame, x: 1, y: 0, hits: 0);
        PutObject(slot, 2, 6, x: 3, y: 0, hits: 0);
        slot[0xe3] = 0xab;
        var map = new OverworldMap<byte>(4, 1, [1, 1, 1, 1]);
        Ultima1DosSave? saved = null;
        var surface = new Ultima1Session(map, ReadSlot(slot), save => saved = save, NoSpawns, default);

        Assert.Equal(Ultima1BoardOutcome.Boarded, surface.Board());
        Assert.Equal((transport, 1u), ((int)surface.TransportIndex, surface.Turns));
        Assert.True(surface.TryGetSurfaceFrame(surface.Position, out var mounted));
        Assert.Equal(frame, mounted);
        Assert.Equal(Ultima1ExitTransportOutcome.Exited, surface.ExitTransport());
        Assert.Equal((0, 2u), ((int)surface.TransportIndex, surface.Turns));

        Assert.True(surface.TrySaveAndQuit());
        Assert.NotNull(saved);
        Assert.Collection(saved.ReadSurfaceObjects(),
            marker => Assert.Equal(new Ultima1DosSurfaceObject(10, (ushort)frame, 1, 0, 0), marker),
            other => Assert.Equal(new Ultima1DosSurfaceObject(6, 0, 3, 0, 0), other),
            parked => Assert.Equal(new Ultima1DosSurfaceObject((ushort)frame, (ushort)frame, 1, 0, 0), parked));
        using var written = new MemoryStream();
        saved.WriteTo(written);
        Assert.Equal(0xab, written.ToArray()[0xd3]);
        Assert.Equal(0xab, written.ToArray()[0xe3]);
        var resumed = Start(map, written.ToArray());
        Assert.Equal(Ultima1BoardOutcome.Boarded, resumed.Board());
        Assert.Equal((transport, 3u), ((int)resumed.TransportIndex, resumed.Turns));
    }

    [Fact]
    public void BoardingAndParkingUseTheNewTravelModeOnTheSameTurn()
    {
        var slot = MakeSlot();
        SetPosition(slot, 10, 7);
        PutObject(slot, 1, 11, x: 10, y: 7, hits: 0);
        PutObject(slot, 2, 37, x: 13, y: 7, hits: 10);
        var tiles = new byte[16 * 9];
        Array.Fill<byte>(tiles, 1);
        var surface = Start(new(16, 9, tiles), slot, NoSpawns with
        {
            FoodIntervals = [1, 3, 2, 3, 4, 3, 1, 0]
        });

        Assert.Equal(Ultima1BoardOutcome.Boarded, surface.Board());
        Assert.Equal(8, surface.Food);
        Assert.Equal(37, FrameAt((13, 7)));
        Assert.Equal(OverworldOutcome.Moved, surface.TakeAction(OverworldAction.West));
        Assert.Equal(1, FrameAt((10, 7)));
        Assert.Equal(11, FrameAt((9, 7)));
        Assert.Equal(Ultima1ExitTransportOutcome.Exited, surface.ExitTransport());
        Assert.Equal(7, surface.Food);
        Assert.Equal(37, FrameAt((12, 7)));
        Assert.Equal(OverworldOutcome.Moved, surface.TakeAction(OverworldAction.West));
        Assert.Equal(11, FrameAt((9, 7)));
        Assert.Equal(10, FrameAt((8, 7)));

        ushort FrameAt((int, int) position)
        {
            Assert.True(surface.TryGetSurfaceFrame(position, out var frame));
            return frame;
        }
    }

    [Theory]
    [InlineData(2, 0, Ultima1ExitTransportOutcome.Exited)]
    [InlineData(3, 0, Ultima1ExitTransportOutcome.CannotExitHere)]
    [InlineData(2, 5, Ultima1ExitTransportOutcome.CannotExitHere)]
    [InlineData(2, 2, Ultima1ExitTransportOutcome.Exited)]
    public void DismountChecksTheLocalObjectAndTheNearbyGroundIndependently(
        int landDistance, int overlappingFrame, Ultima1ExitTransportOutcome outcome)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x30, 3);
        SetPosition(slot, 3, 3);
        PutObject(slot, 0, 13, x: 3, y: 3, hits: 0);
        if (overlappingFrame != 0)
            PutObject(slot, 1, (ushort)overlappingFrame, x: 3, y: 3, hits: 0);
        var tiles = new byte[7 * 7];
        tiles[(3 + landDistance) * 7 + 3 + landDistance] = 3;
        var surface = Start(new(7, 7, tiles), slot);

        Assert.Equal(outcome, surface.ExitTransport());
        Assert.Equal(outcome == Ultima1ExitTransportOutcome.Exited ? 0 : 3, surface.TransportIndex);
        Assert.Equal(1u, surface.Turns);
    }

    [Fact]
    public void ExitStillDismountsAtCapacity()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x30, 3);
        PutObject(slot, 0, 13, x: 1, y: 0, hits: 0);
        for (ushort index = 1; index < 40; index++)
            PutObject(slot, index, 5, x: 2, y: 0, hits: 0);
        Ultima1DosSave? saved = null;
        var surface = new Ultima1Session(new(3, 1, [1, 1, 1]), ReadSlot(slot), save => saved = save,
            NoSpawns, default);

        Assert.Equal(Ultima1ExitTransportOutcome.Exited, surface.ExitTransport());
        Assert.True(surface.TrySaveAndQuit());
        Assert.NotNull(saved);
        Assert.Equal(0, saved.TransportIndex);
        var objects = saved.ReadSurfaceObjects();
        Assert.Equal(40, objects.Count);
        Assert.Equal(new Ultima1DosSurfaceObject(10, 13, 1, 0, 0), objects[0]);
        Assert.DoesNotContain(objects, entry => entry.Frame == 13);
    }

    [Fact]
    public void DismountAtTheWorldEdgeUsesOnlyMapData()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x30, 3);
        PutObject(slot, 0, 13, x: 1, y: 0, hits: 0);
        PutObject(slot, 34, 5, x: 10, y: 40, hits: 0);
        slot[0xb4 + 34 * 16 + 11] = 0x11;
        var surface = Start(new(168, 156, new byte[168 * 156]), slot);

        Assert.Equal(Ultima1ExitTransportOutcome.CannotExitHere, surface.ExitTransport());
        Assert.Equal(3, surface.TransportIndex);
    }

    [Fact]
    public void BoardingUsesTheFirstObjectAndRejectionsSpendATurn()
    {
        var slot = MakeSlot();
        PutObject(slot, 1, 6, x: 1, y: 0, hits: 0);
        PutObject(slot, 2, 11, x: 1, y: 0, hits: 0);
        var map = new OverworldMap<byte>(3, 1, [1, 1, 1]);
        var surface = Start(map, slot);

        Assert.Equal(Ultima1BoardOutcome.NoTransport, surface.Board());
        Assert.Equal(Ultima1ExitTransportOutcome.OnFoot, surface.ExitTransport());
        Assert.Equal((0, 2u, 7), ((int)surface.TransportIndex, surface.Turns, (int)surface.Food));

        SetWord(slot, 0x30, 1);
        surface = Start(map, slot);
        Assert.Equal(Ultima1BoardOutcome.AlreadyMounted, surface.Board());
        Assert.Equal((1, 1u), ((int)surface.TransportIndex, surface.Turns));
    }

    [Theory]
    [InlineData(17, false, Ultima1BoardOutcome.SpaceTransferRequired)]
    [InlineData(18, true, Ultima1BoardOutcome.TimeTravelTransferRequired)]
    [InlineData(18, false, Ultima1BoardOutcome.MissingGems)]
    public void SpecialCraftDistinguishesTransferFromTheMissingGemTurn(int frame, bool allGems, Ultima1BoardOutcome result)
    {
        var slot = MakeSlot();
        SetPosition(slot, 1, 0);
        PutObject(slot, 1, (ushort)frame, x: 1, y: 0, hits: 0);
        for (var offset = 0x4c; offset <= (allGems ? 0x52 : 0x50); offset += 2)
            SetWord(slot, offset, 1);
        var surface = Start(new(3, 1, [1, 1, 1]), slot);

        Assert.Equal(result, surface.Board());
        if (result == Ultima1BoardOutcome.MissingGems)
        {
            Assert.Equal((7, 1u, 7), ((int)surface.TransportIndex, surface.Turns, (int)surface.Food));
            Assert.Equal(Ultima1ExitTransportOutcome.Exited, surface.ExitTransport());
        }
        else
        {
            var transfer = Assert.IsType<Ultima1OverlayTransfer>(surface.OverlayTransfer);
            Assert.Equal(frame == 17 ? Ultima1Overlay.Space : Ultima1Overlay.TimeMachine, transfer.Destination);
            Assert.Equal(((ushort)(frame - 11), 0u, (ushort)8),
                (transfer.Character.TransportIndex, surface.Turns, surface.Food));
            Assert.Equal((ushort)frame, Assert.Single(transfer.Character.ReadSurfaceObjects()).Frame);
            Assert.Throws<InvalidOperationException>(() => surface.Board());
            Assert.False(surface.PollIdle());
        }
    }

    [Theory]
    [InlineData(17, false)]
    [InlineData(17, true)]
    [InlineData(18, true)]
    public void OverlayTransferRestoresTheReturnedRecordWithoutWritingTheRoster(int frame, bool defeat)
    {
        var slot = MakeSlot();
        SetPosition(slot, 1, 0);
        SetWord(slot, 0xac, 543);
        SetWord(slot, 0xae, 4);
        for (var offset = 0x4c; offset <= 0x52; offset += 2)
            SetWord(slot, offset, 1);
        PutObject(slot, 1, (ushort)frame, x: 1, y: 0, hits: 0);
        PutObject(slot, 2, 16, x: 0, y: 0, hits: 0);
        slot[0xda] = 73;
        slot[0x333] = 99;
        var surface = new Ultima1Session(new(3, 1, [1, 1, 1]), ReadSlot(slot),
            _ => throw new InvalidOperationException("An overlay must not write the roster."), NoSpawns, default);
        surface.Board();

        using var stream = new MemoryStream();
        surface.OverlayTransfer!.Character.WriteTo(stream);
        var bytes = stream.ToArray();
        Assert.Equal((ushort)1, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(0xaa)));
        Assert.Equal((byte)73, bytes[0xca]);
        Assert.Equal((byte)99, bytes[0x333]);
        SetWord(bytes, 0x24, 91);
        SetWord(bytes, 0x26, 623);
        SetWord(bytes, 0xa6, 20);
        if (defeat && frame == 17)
        {
            SetWord(bytes, 0x16, 0);
            SetWord(bytes, 0x28, 0);
        }

        if (frame == 18)
            surface.ReturnFromTimeMachineDefeat(ReadSlot(bytes));
        else
            surface.ReturnToSurface(ReadSlot(bytes));

        Assert.Null(surface.OverlayTransfer);
        Assert.Equal(0x0004021fu, surface.Turns);
        Assert.Equal((1, 0), surface.Position);
        Assert.Equal((ushort)(frame - 11), surface.TransportIndex);
        Assert.Equal((ushort)623, surface.Experience);
        Assert.Equal((ushort)20, surface.Character.EnemyVesselsDestroyed);
        Assert.Equal(!defeat, surface.IsAlive);
        Assert.Equal((ushort)(defeat ? 0 : 91), surface.Coin);
        if (!defeat)
        {
            Assert.Equal((ushort)8, surface.Food);
            Assert.Equal(Ultima1ExitTransportOutcome.Exited, surface.ExitTransport());
            Assert.Equal(Ultima1BoardOutcome.SpaceTransferRequired, surface.Board());
        }
    }

    [Fact]
    public void TimeMachineDefeatResumesSurfaceResurrectionAfterTheDelay()
    {
        var surface = BoardTimeMachine(1, (0, 1), 1000);
        var chamber = Assert.IsType<Ultima1MondainEncounter>(surface.Mondain);
        Assert.Equal(Ultima1MondainStage.Arrival, chamber.Stage);
        Assert.True(chamber.ShowArrivalGems);
        for (var panel = 0; panel < 4; panel++)
        {
            Assert.Equal(Ultima1MondainStage.Arrival, chamber.Stage);
            chamber.Acknowledge();
        }
        Assert.Equal(0, chamber.Turns);

        chamber.TakeAction(OverworldAction.West);
        Assert.Equal(Ultima1MondainStage.Defeat, chamber.Stage);
        Assert.Equal(((ushort)0, (ushort)0), (chamber.Character.HitPoints, chamber.Character.Food));
        chamber.AdvanceScene(49);
        Assert.Same(chamber, surface.Mondain);
        chamber.AdvanceScene(1);

        Assert.Equal(Ultima1MondainStage.Returned, chamber.Stage);
        Assert.Null(surface.Mondain);
        Assert.Null(surface.OverlayTransfer);
        Assert.Equal(((1, 0), 543u, false), (surface.Position, surface.Turns, surface.IsAlive));
        Assert.Equal((ushort)7, surface.TransportIndex);
        Assert.NotNull(surface.Resurrection);
    }

    [Theory]
    [InlineData(OverworldAction.East, true)]
    [InlineData(OverworldAction.West, false)]
    public void ChamberAttackReportsWhetherItIsAimedAtMondain(OverworldAction direction, bool aimed)
    {
        var surface = BoardTimeMachine(200, (13, 4), 1, slot => SetWord(slot, 0x38, 1));
        var chamber = Assert.IsType<Ultima1MondainEncounter>(surface.Mondain);
        for (var panel = 0; panel < 4; panel++)
            chamber.Acknowledge();

        chamber.TakeAction(Ultima1MondainCommand.Attack);
        chamber.Poll();
        chamber.ChooseDirection(direction);

        Assert.Equal(aimed, chamber.Sounds.Contains(Ultima1ChamberSound.AimedAtMondain));
        Assert.Contains(Ultima1ChamberSound.Swing, chamber.Sounds);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TimeMachineCanWinInEitherOrderAndHoldsTheEnding(bool gemFirst)
    {
        var surface = BoardTimeMachine(200, (13, 4), 1);
        var chamber = Assert.IsType<Ultima1MondainEncounter>(surface.Mondain);
        for (var panel = 0; panel < 4; panel++)
            chamber.Acknowledge();

        if (gemFirst)
            chamber.TakeAction(Ultima1MondainCommand.Get);

        chamber.TakeAction(Ultima1MondainCommand.Attack);
        Assert.True(chamber.NeedsDirection);
        chamber.Poll();
        chamber.ChooseDirection(OverworldAction.East);

        if (!gemFirst)
        {
            Assert.False(chamber.HasWon);
            Assert.Equal(4, chamber.MondainFrame);
            chamber.TakeAction(Ultima1MondainCommand.Get);
        }

        Assert.True(chamber.HasWon);
        Assert.True(chamber.GemDestroyed);
        Assert.True(chamber.Character.SoundEnabled);
        Assert.Equal(Ultima1MondainStage.Victory, chamber.Stage);
        Assert.Equal(((ushort)50, (ushort)8, 2), (chamber.Character.HitPoints, chamber.Character.Food, chamber.Turns));
        Assert.True(chamber.TryGetTile((14, 4), out var gem));
        Assert.Equal(0, gem);
        chamber.SkipVictoryNotice();
        Assert.Equal(Ultima1MondainStage.Victory, chamber.Stage);
        chamber.AdvanceScene(10);
        if (gemFirst)
            chamber.SkipVictoryNotice();
        else
        {
            for (var poll = 0; poll < 9997; poll++)
                chamber.Poll();
            Assert.Equal(Ultima1MondainStage.Victory, chamber.Stage);
            chamber.Poll();
        }
        Assert.Equal(Ultima1MondainStage.EndingImage, chamber.Stage);
        chamber.AdvanceScene(75);
        Assert.Equal(Ultima1MondainStage.Complete, chamber.Stage);
        Assert.Same(chamber, surface.Mondain);
        Assert.Equal(543u, surface.Turns);
        Assert.Throws<InvalidOperationException>(() => chamber.TakeAction(Ultima1MondainCommand.Pass));
    }

    [Theory]
    [InlineData(2680, 0, 0, 4, 1000, true, true, 2000)]  // Roll 189 passes at 30 Wisdom with zero Intelligence.
    [InlineData(2744, 99, 0, 4, 1000, true, false, 1000)] // Roll 190 fails even with high Intelligence.
    [InlineData(6520, 0, 1, 4, 1000, true, true, 2000)]  // A Cleric passes on 249.
    [InlineData(2680, 0, 0, 7, 1000, true, false, 1000)]
    [InlineData(2680, 0, 0, 6, 14999, true, true, 29998)]
    [InlineData(2680, 0, 0, 6, 15000, true, true, 15000)]
    [InlineData(2680, 0, 0, 6, 15001, false, true, 15001)]
    public void ChamberKillUsesWisdomAndTheRetailStrengtheningThreshold(ushort seed, ushort intelligence,
        ushort characterClass, int distance, short initialHp, bool sound, bool succeeds, int expectedHp)
    {
        var surface = BoardTimeMachine(200, (15 - distance, 4), initialHp, slot =>
        {
            SetWord(slot, 0x12, characterClass);
            SetWord(slot, 0x20, 30);
            SetWord(slot, 0x22, intelligence);
            SetWord(slot, 0x2c, Ultima1Spell.Kill);
            SetWord(slot, 0x32, (ushort)(seed - Ultima1DosSave.ClockSeed(DateTimeOffset.UnixEpoch)));
            SetWord(slot, 0x38, sound ? (ushort)1 : (ushort)0);
            SetWord(slot, 0x80 + 2 * Ultima1Spell.Kill, 1);
        });
        var chamber = Assert.IsType<Ultima1MondainEncounter>(surface.Mondain);
        for (var panel = 0; panel < 4; panel++)
            chamber.Acknowledge();

        chamber.TakeAction(Ultima1MondainCommand.Cast);

        Assert.Equal(expectedHp, chamber.MondainHitPoints);
        string[] expectedResponse = succeeds ? ["Line 1", "Line 2", "Line 3"] : ["SpellFailed"];
        Assert.Equal(expectedResponse, chamber.Messages.Skip(1));
        Assert.Equal(sound && succeeds, chamber.PlayKillSound);
        Assert.Equal(sound && !succeeds, chamber.PlayRejectionSound);
        Assert.Equal(sound ? [succeeds ? Ultima1ChamberSound.Magic : Ultima1ChamberSound.Fizzle] : [], chamber.Sounds);
        Assert.Equal((0, 1, false), ((int)chamber.Character.GetSpellQuantity(Ultima1Spell.Kill),
            chamber.Turns, chamber.MondainAwake));

        chamber.TakeAction(Ultima1MondainCommand.Cast);
        Assert.Contains("SpellExhausted", chamber.Messages);
        Assert.False(chamber.PlayKillSound);
        Assert.Equal(sound ? [Ultima1ChamberSound.Fizzle] : [], chamber.Sounds);
        Assert.Equal(expectedHp, chamber.MondainHitPoints);
    }

    [Theory]
    [InlineData(OverworldAction.West)]
    [InlineData(OverworldAction.East)]
    [InlineData(OverworldAction.North)]
    [InlineData(OverworldAction.South)]
    public void ChamberStepsAndLavaSoundTheirDosCues(OverworldAction direction)
    {
        var surface = BoardTimeMachine(200, (8, 4), 1000, slot => SetWord(slot, 0x38, 1));
        var chamber = Assert.IsType<Ultima1MondainEncounter>(surface.Mondain);
        for (var panel = 0; panel < 4; panel++)
            chamber.Acknowledge();
        var start = chamber.Position;
        var hitPoints = chamber.Character.HitPoints;

        chamber.TakeAction(direction);

        Ultima1ChamberSound[] expected = chamber.Position != start ? [Ultima1ChamberSound.Step]
            : chamber.Character.HitPoints < hitPoints ? [Ultima1ChamberSound.Blocked, Ultima1ChamberSound.Hurt]
            : [Ultima1ChamberSound.Blocked];
        Assert.Equal(expected, chamber.Sounds.Take(expected.Length));

        chamber.TakeAction(Ultima1MondainCommand.Board);
        Assert.Equal([Ultima1ChamberSound.Refusal], chamber.Sounds.Take(1));
    }

    [Fact]
    public void ChamberMissileUsesWisdomToCastAndIntelligenceForDamage()
    {
        var surface = BoardTimeMachine(200, (11, 4), 1000, slot =>
        {
            SetWord(slot, 0x20, 99);
            SetWord(slot, 0x22, 10);
            SetWord(slot, 0x2c, Ultima1Spell.MagicMissile);
            SetWord(slot, 0x32, unchecked((ushort)(-Ultima1DosSave.ClockSeed(DateTimeOffset.UnixEpoch))));
            SetWord(slot, 0x80 + 2 * Ultima1Spell.MagicMissile, 1);
        });
        var chamber = Assert.IsType<Ultima1MondainEncounter>(surface.Mondain);
        for (var panel = 0; panel < 4; panel++)
            chamber.Acknowledge();

        chamber.TakeAction(Ultima1MondainCommand.Cast);
        Assert.True(chamber.NeedsDirection);
        chamber.ChooseDirection(OverworldAction.East);

        Assert.Equal(994, chamber.MondainHitPoints);
        Assert.Equal(0, chamber.Character.GetSpellQuantity(Ultima1Spell.MagicMissile));
    }

    [Theory]
    [InlineData(115, 116, 0, 183)]
    [InlineData(116, 115, 0, 200)]
    [InlineData(116, 115, 1, 183)]
    public void ChamberMeleeUsesAgilityAndArmourAtTheRetailThreshold(ushort agility, ushort stamina,
        ushort armour, int expectedHp)
    {
        var surface = BoardTimeMachine(200, (14, 4), 1000, slot =>
        {
            SetWord(slot, 0x1a, agility);
            SetWord(slot, 0x1c, stamina);
            SetWord(slot, 0x2a, 1); // This fixture's weapon is out of range of the table, so it wakes Mondain without a damage roll.
            SetWord(slot, 0x2e, armour);
            SetWord(slot, 0x32, (ushort)(14718 - Ultima1DosSave.ClockSeed(DateTimeOffset.UnixEpoch)));
        });
        var chamber = Assert.IsType<Ultima1MondainEncounter>(surface.Mondain);
        for (var panel = 0; panel < 4; panel++)
            chamber.Acknowledge();

        chamber.AttackShortcut(OverworldAction.East);

        Assert.Contains("Melee", chamber.Messages);
        Assert.Equal(expectedHp, chamber.Character.HitPoints);
    }

    private static Ultima1Session BoardTimeMachine(ushort hp, (int X, int Y) arrival, short mondainHp,
        Action<byte[]>? prepare = null)
    {
        var slot = MakeSlot();
        SetPosition(slot, 1, 0);
        SetWord(slot, 0x16, hp);
        SetWord(slot, 0x18, 90);
        SetWord(slot, 0x1a, 90);
        SetWord(slot, 0xac, 543);
        for (var offset = 0x4c; offset <= 0x52; offset += 2)
            SetWord(slot, offset, 1);
        PutObject(slot, 1, 18, x: 1, y: 0, hits: 0);
        prepare?.Invoke(slot);

        const int height = Ultima1MondainEncounter.Height;
        var room = new byte[Ultima1MondainEncounter.Width * height];
        room[arrival.X * height + arrival.Y] = 20;
        room[14 * height + 4] = 6;
        room[16 * height + 4] = room[15 * height + 3] = room[15 * height + 5] = 5;
        Ultima1MondainRules chamber = new(room, new byte[5], arrival, (15, 4), mondainHp,
            [3], ["Test weapon"], ["", "West", "East", "North", "South"], id => id.ToString(),
            [[], [], [], []], [], [], [], ["Line 1", "Line 2", "Line 3"]);
        var rules = InventoryRules() with { LoadMondain = () => chamber };
        var surface = new Ultima1Session(new(3, 1, [1, 1, 1]), ReadSlot(slot),
            _ => throw new InvalidOperationException("Time travel must not write the roster."), rules, default,
            clock: new DungeonClock { Time = DateTimeOffset.UnixEpoch });
        Assert.Equal(Ultima1BoardOutcome.TimeTravelTransferRequired, surface.Board());
        return surface;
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
        var surface = new Ultima1Session(map, ReadSlot(original), slot =>
        {
            if (++writes == 1)
                throw new IOException("Simulated write failure.");
            saved = slot;
        }, NoSpawns, default);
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

        var resumed = new Ultima1Session(map, saved, _ => { }, NoSpawns, default);
        resumed.TakeAction(OverworldAction.Wait);
        Assert.Equal(((2, 0), 0x10001u, 8), (resumed.Position, resumed.Turns, (int)resumed.Food));
    }

    [Fact]
    public void EmptyFoodStopsTheSessionBeforeTheNextCommand()
    {
        var slot = MakeSlot();
        slot[0x28] = 1;
        var surface = Start(new(2, 1, [1, 1]), slot);

        surface.TakeAction(OverworldAction.Wait);
        Assert.True(surface.IsAlive);
        surface.TakeAction(OverworldAction.Wait);
        Assert.Equal(0, surface.Food);
        Assert.False(surface.IsAlive);
        Assert.Throws<InvalidOperationException>(() => surface.TakeAction(OverworldAction.Wait));
    }

    [Fact]
    public void HostileOverlayBlocksFootMovementBeforeTheGroundIsChecked()
    {
        var slot = MakeSlot();
        PutObject(slot, 1, 19, x: 2, y: 0, hits: 10);
        var surface = Start(new(3, 1, [0, 1, 0]), slot);

        Assert.Equal(OverworldOutcome.Occupied, surface.TakeAction(OverworldAction.East));
        Assert.Equal(((1, 0), 1u), (surface.Position, surface.Turns));
        Assert.Equal((ushort)19, Assert.Single(surface.LastHostileAttacks).Attacker.Frame);
    }

    [Fact]
    public void NewlySpawnedMonsterMovesBeforeTheNextCommand()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x32, 1037);
        SetPosition(slot, 49, 40);
        var tiles = Enumerable.Repeat((byte)2, 168 * 156).ToArray();
        var rules = NoSpawns with { SpawnThresholds = [35], MonsterWeights = [0, 0, 0, 0, 0, 0, 0, 6] };
        var surface = Start(new(168, 156, tiles), slot, rules);

        surface.TakeAction(OverworldAction.Wait);

        Assert.True(surface.TryGetSurfaceFrame((61, 30), out var moved));
        Assert.Equal(33, moved);
        Assert.True(surface.TryGetSurfaceFrame((62, 30), out var original));
        Assert.Equal(2, original);
        Assert.Empty(surface.LastHostileAttacks);
    }

    [Fact]
    public void QueuedAttacksRunInReverseOrderAndReportBlockedProjectiles()
    {
        var slot = MakeSlot();
        SetPosition(slot, 5, 3);
        PutObject(slot, 1, 27, x: 4, y: 3, hits: 10);
        PutObject(slot, 2, 31, x: 8, y: 3, hits: 10);
        var tiles = Enumerable.Repeat((byte)1, 10 * 7).ToArray();
        tiles[3 * 10 + 6] = 3;
        var surface = Start(new(10, 7, tiles), slot);

        surface.TakeAction(OverworldAction.Wait);

        Assert.Collection(surface.LastHostileAttacks,
            attack => Assert.Equal((31, false, 0), ((int)attack.Attacker.Frame, attack.ReachedPlayer, attack.Damage)),
            attack => Assert.Equal((27, true), ((int)attack.Attacker.Frame, attack.ReachedPlayer)));
    }

    [Theory]
    [InlineData(11, 0, 0, 2)]
    [InlineData(11, 99, 0, 2)]
    [InlineData(20, 0, 0, 0)]
    [InlineData(11, 0, 3, 0)]
    public void OutdoorEvasionUsesAgilityAndArmour(ushort agility, ushort stamina, ushort armour, int damage)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x1a, agility);
        SetWord(slot, 0x1c, stamina);
        SetWord(slot, 0x2e, armour);
        SetWord(slot, 0x32, (ushort)(11200 - Ultima1DosSave.ClockSeed(default) % 999));
        PutObject(slot, 1, 27, x: 2, y: 0, hits: 10);
        var rules = NoSpawns with { MonsterDamage = [0, 0, 0, 0, 4] };
        var surface = Start(new(3, 1, [1, 1, 1]), slot, rules);

        surface.TakeAction(OverworldAction.Wait);

        var attack = Assert.Single(surface.LastHostileAttacks);
        Assert.True(attack.ReachedPlayer);
        Assert.Equal(damage, attack.Damage);
        Assert.Equal(12 - damage, surface.Character.HitPoints);
    }

    [Fact]
    public void KillingBeforeTheEncounterPhaseCompactsCompleteSlotsAndSavesRewards()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x18, 20);
        SetWord(slot, 0x1a, 100);
        SetWord(slot, 0x2a, 1);
        PutObject(slot, 1, 27, x: 2, y: 0, hits: 24);
        PutObject(slot, 2, 6, x: 3, y: 0, hits: 0);
        slot[0xe3] = 0xab;
        var rules = NoSpawns with { MonsterDamage = [0, 0, 0, 0, 2] };
        Ultima1DosSave? saved = null;
        var surface = new Ultima1Session(new(4, 1, [1, 1, 1, 1]), ReadSlot(slot), save => saved = save,
            rules, default);

        Assert.Equal(new(Ultima1AttackOutcome.Killed, 27, 24), surface.Attack(OverworldAction.East));
        Assert.Equal((13, 6, 1u), ((int)surface.Coin, (int)surface.Experience, surface.Turns));
        Assert.Empty(surface.LastHostileAttacks);
        Assert.True(surface.TrySaveAndQuit());
        Assert.NotNull(saved);
        Assert.Equal(2, saved.ReadSurfaceObjects().Count);
        Assert.Equal(6, saved.ReadSurfaceObjects()[1].Frame);
        using var written = new MemoryStream();
        saved.WriteTo(written);
        Assert.Equal(0xab, written.ToArray()[0xd3]);
        Assert.Equal(0xab, written.ToArray()[0xe3]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(7)]
    public void UnarmedTravelRejectsFireAndSpendsOneTurn(ushort transport)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x30, transport);
        var surface = Start(new(4, 1, [1, 1, 1, 1]), slot);

        Assert.Equal(new(Ultima1AttackOutcome.UnavailableVehicle), surface.Fire(null));
        Assert.Equal(1u, surface.Turns);
    }

    [Theory]
    [InlineData(4, 2040, 0, Ultima1AttackOutcome.Hit, 52)]
    [InlineData(5, 0, 0, Ultima1AttackOutcome.Hit, 77)]
    [InlineData(5, 2104, 100, Ultima1AttackOutcome.Missed, 0)]
    public void FireUsesTheVehicleDamageAndFixedAccuracy(ushort transport, ushort seed, ushort agility,
        Ultima1AttackOutcome outcome, int damage)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x30, transport);
        SetWord(slot, 0x32, unchecked((ushort)(seed - Ultima1DosSave.ClockSeed(default) % 999)));
        SetWord(slot, 0x1a, agility);
        PutObject(slot, 1, 27, x: 4, y: 0, hits: 100);
        PutObject(slot, 2, 29, x: 5, y: 0, hits: 1);
        var surface = Start(new(6, 1, [1, 1, 1, 1, 1, 1]), slot);

        Assert.Equal(new(outcome, 27, damage), surface.Fire(OverworldAction.East));
        var savedObjects = surface.CaptureCharacter().ReadSurfaceObjects();
        Assert.Equal(100 - damage, savedObjects[1].HitPoints);
        Assert.Equal(1, savedObjects[2].HitPoints);
    }

    [Fact]
    public void BoardingEnablesFireAndTimeoutCanHitAnObjectUnderThePlayer()
    {
        var slot = MakeSlot();
        PutObject(slot, 1, 15, x: 1, y: 0, hits: 0);
        PutObject(slot, 2, 27, x: 1, y: 0, hits: 1);
        var rules = NoSpawns with { MonsterDamage = [0, 0, 0, 0, 2] };
        var surface = Start(new(4, 1, [1, 1, 1, 1]), slot, rules);

        Assert.Equal(Ultima1BoardOutcome.Boarded, surface.Board());
        Assert.Equal(new(Ultima1AttackOutcome.InvalidDirection), surface.Fire(null));
        Assert.Equal(1, surface.CaptureCharacter().ReadSurfaceObjects()[1].HitPoints);

        var shot = surface.Fire(OverworldAction.Wait);
        Assert.Equal(Ultima1AttackOutcome.Killed, shot.Outcome);
        Assert.Equal(27, shot.Frame);
        Assert.Equal(3u, surface.Turns);
        var save = surface.CaptureCharacter();
        Assert.Single(save.ReadSurfaceObjects());
        using var written = new MemoryStream();
        save.WriteTo(written);
        Assert.Equal(1 - shot.Damage, BinaryPrimitives.ReadInt16LittleEndian(written.ToArray().AsSpan(0xcc)));
    }

    [Theory]
    [InlineData(Ultima1EquipmentKind.Weapon, 0x2a, 0x60, 15, "Weapon")]
    [InlineData(Ultima1EquipmentKind.Armour, 0x2e, 0x54, 5, "Armour")]
    [InlineData(Ultima1EquipmentKind.Spell, 0x2c, 0x80, 10, "Spell")]
    public void ReadyKeepsSparseLettersWaitsForAnItemAndPersistsEquipment(
        Ultima1EquipmentKind kind, int equippedOffset, int quantityOffset, int index, string name)
    {
        var slot = MakeSlot();
        SetWord(slot, equippedOffset, 1);
        SetWord(slot, quantityOffset, ushort.MaxValue);
        SetWord(slot, quantityOffset + 2, 1);
        SetWord(slot, quantityOffset + index * 2, 2);
        var surface = Start(new(4, 1, [1, 1, 1, 1]), slot, InventoryRules());

        surface.StartReady();
        Assert.NotNull(surface.ReadyCategoryPrompt);
        surface.ChooseReadyCategory(kind);
        var menu = Assert.IsType<Ultima1ReadyMenu>(surface.ReadyMenu);
        Assert.Equal([0, 1, index], menu.Choices.Select(choice => choice.Index));
        Assert.Equal(new(index, (char)('a' + index), name + index), menu.Choices[^1]);
        Assert.All(Enumerable.Range(0, 1501), _ => Assert.False(surface.PollIdle()));
        Assert.Throws<InvalidOperationException>(() => surface.TrySaveAndQuit());
        Assert.Equal(0u, surface.Turns);

        surface.ChooseReadyItem(2);
        Assert.Equal(name + "1", surface.LastReadyMessage);
        surface.StartReady();
        surface.ChooseReadyCategory(kind);
        surface.ChooseReadyItem(index);
        Assert.Equal(name + index, surface.LastReadyMessage);
        Assert.Equal((2u, 7), (surface.Turns, (int)surface.Food));

        using var output = new MemoryStream();
        surface.CaptureCharacter().WriteTo(output);
        var written = output.ToArray();
        Assert.Equal(index, BinaryPrimitives.ReadUInt16LittleEndian(written.AsSpan(equippedOffset)));
        Assert.Equal(slot[0x4c..0xa8], written[0x4c..0xa8]);
    }

    [Fact]
    public void ReadyTimeoutAndInvalidCategorySpendOneTurnEach()
    {
        var surface = Start(new(4, 1, [1, 1, 1, 1]), MakeSlot(), InventoryRules());

        surface.StartReady();
        Assert.All(Enumerable.Range(0, 1499), _ => Assert.False(surface.PollIdle()));
        Assert.True(surface.PollIdle());
        Assert.Equal("No selection", surface.LastReadyMessage);
        Assert.Null(surface.ReadyCategoryPrompt);
        Assert.Equal(1u, surface.Turns);
        Assert.False(surface.PollIdle());

        surface.StartReady();
        surface.ChooseReadyCategory(null);
        Assert.Equal("No selection", surface.LastReadyMessage);
        Assert.Equal((2u, 7), (surface.Turns, (int)surface.Food));
    }

    [Fact]
    public void ZtatsUsesLiveStateAndWaitsAtEachPageUntilAcknowledged()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x10, 2);
        SetWord(slot, 0x12, 3);
        SetWord(slot, 0x14, 1);
        SetWord(slot, 0x24, 110);
        SetWord(slot, 0x26, 998);
        SetWord(slot, 0x1a, 100);
        SetWord(slot, 0x2a, 1);
        SetWord(slot, 0x2c, 10);
        SetWord(slot, 0x2e, 5);
        SetWord(slot, 0xa6, 19);
        foreach (var (offset, count) in new[] { (0x54, 6), (0x60, 16), (0x80, 11), (0x96, 8), (0x4c, 4) })
        {
            for (var index = 0; index < count; index++)
                SetWord(slot, offset + index * 2, (ushort)(index + 1));
        }
        PutObject(slot, 1, 27, x: 2, y: 0, hits: 1);
        PutObject(slot, 2, 11, x: 1, y: 0, hits: 0);
        var surface = Start(new(4, 1, [1, 1, 1, 1]), slot, InventoryRules());
        Assert.Equal(Ultima1AttackOutcome.Killed, surface.Attack(OverworldAction.East).Outcome);
        Assert.Equal(Ultima1BoardOutcome.Boarded, surface.Board());

        surface.OpenZtats();
        var first = Assert.IsType<Ultima1ZtatsPage>(surface.ZtatsPage);
        Assert.Equal("Player Rill", first.PlayerLine);
        Assert.Equal("Level 2 Female Race2 Class3", first.Description);
        Assert.Equal("More", first.MoreLabel);
        Assert.Equal(26, first.Entries.Count);
        Assert.Equal([new("Attribute0", 12), new("Attribute2", 100), new("Copper", 1), new("Silver", 2),
            new("Gold", 1), new("Kills", 19)], first.Entries.Take(6));
        Assert.Contains(new Ultima1ZtatsEntry("Armour5", 6, true), first.Entries);
        Assert.Contains(new Ultima1ZtatsEntry("Weapon1", 2, true), first.Entries);
        Assert.All(Enumerable.Range(0, 1501), _ => Assert.False(surface.PollIdle()));
        Assert.Throws<InvalidOperationException>(() => surface.TakeAction(OverworldAction.East));
        Assert.Equal(2u, surface.Turns);

        surface.AdvanceZtats();
        var second = Assert.IsType<Ultima1ZtatsPage>(surface.ZtatsPage);
        Assert.Null(second.Heading);
        Assert.Null(second.MoreLabel);
        Assert.Null(second.PlayerLine);
        Assert.Contains(new Ultima1ZtatsEntry("Spell10", 11, true), second.Entries);
        Assert.Contains(new Ultima1ZtatsEntry("Transport1", 2, true), second.Entries);
        Assert.Equal(new("Gem3", 4), second.Entries[^1]);
        Assert.Equal(2u, surface.Turns);

        surface.AdvanceZtats();
        Assert.Null(surface.ZtatsPage);
        Assert.Equal((3u, 6), (surface.Turns, (int)surface.Food));
    }

    [Fact]
    public void ZtatsWithExactlyOneFullPageReturnsAfterOneAcknowledgement()
    {
        var slot = MakeSlot();
        for (var index = 1; index < 16; index++)
            SetWord(slot, 0x60 + 2 * index, 1);
        for (var index = 1; index < 11; index++)
            SetWord(slot, 0x80 + 2 * index, 1);
        var surface = Start(new(4, 1, [1, 1, 1, 1]), slot, InventoryRules());

        surface.OpenZtats();
        Assert.Equal(26, surface.ZtatsPage?.Entries.Count);
        Assert.Null(surface.ZtatsPage?.MoreLabel);
        surface.AdvanceZtats();
        Assert.Null(surface.ZtatsPage);
        Assert.Equal(1u, surface.Turns);
    }

    [Fact]
    public void InformLeavesTheQuestAndRewardForEnterAndSavingKeepsRepeatSuppression()
    {
        var data = new byte[0x3718];
        PutLandmark(data, 42, 1, 0, "Obelisk");
        PutLandmark(data, 47, 2, 0, "Ridge");
        SetWord(data, 0x370a, 6);
        SetWord(data, 0x28aa + 12, 0x90);
        Encoding.ASCII.GetBytes("Intellect", data.AsSpan(0x90));
        var rules = NoSpawns with { Locations = Ultima1DosLayout.ReadLocations(data) };
        var slot = MakeSlot();
        SetWord(slot, 0x22, 20);
        SetWord(slot, 0x48, ushort.MaxValue);
        SetWord(slot, 0xa8, ushort.MaxValue);
        var map = new OverworldMap<byte>(4, 1, [1, 1, 1, 1]);
        Ultima1DosSave? saved = null;
        var surface = new Ultima1Session(map, ReadSlot(slot), save => saved = save, rules, default);

        Assert.Equal("Obelisk", surface.InformAndSearch().Description);
        Assert.Equal(20, surface.Character.Intelligence);
        var visit = Assert.IsType<Ultima1SignpostVisit>(surface.Enter().Signpost);
        Assert.True(visit.QuestCompleted);
        Assert.Equal((Ultima1SignpostEffect.Attribute, "Intellect", 2), (visit.Effect, visit.RewardName, visit.Amount));
        Assert.True(surface.TrySaveAndQuit());
        Assert.NotNull(saved);
        Assert.Equal(22, saved.Intelligence);
        Assert.Equal(2u, saved.SurfaceTurns);

        var resumed = new Ultima1Session(map, saved, _ => { }, rules, default);
        var repeat = Assert.IsType<Ultima1SignpostVisit>(resumed.Enter().Signpost);
        Assert.False(repeat.QuestCompleted);
        Assert.Equal(Ultima1SignpostEffect.NoEffect, repeat.Effect);
        resumed.TakeAction(OverworldAction.East);
        Assert.Equal(Ultima1SignpostEffect.Silent, resumed.Enter().Signpost?.Effect);
        resumed.TakeAction(OverworldAction.West);
        Assert.Equal(3, resumed.Enter().Signpost?.Amount);
        Assert.Equal(25, resumed.Character.Intelligence);
    }

    [Fact]
    public void CastleHandoffCountsTheEntryTurnWithoutRunningOutdoorFoodOrPursuit()
    {
        var data = new byte[0x3718];
        PutLandmark(data, 33, 10, 7, "Keep");
        SetWord(data, 0x31dc, 13);
        var map = new OverworldMap<byte>(15, 10, Enumerable.Repeat((byte)1, 150).ToArray());
        var slot = MakeSlot();
        SetPosition(slot, 10, 7);
        SetWord(slot, 0x30, 1);
        PutObject(slot, 1, 27, x: 12, y: 7, hits: 10);
        var surface = new Ultima1Session(map, ReadSlot(slot), _ => { },
            NoSpawns with { Locations = Ultima1DosLayout.ReadLocations(data), Text = Ultima1DosLayout.ReadText(data) },
            default, _ => new byte[38 * 18]);

        var castle = Assert.IsType<Ultima1SettlementEntry>(surface.Enter().Area);
        Assert.True(castle.KingIsProtected);
        Assert.Equal((0, 9), castle.Position);
        Assert.Equal(new Ultima1NearbyTerrain(0, 9, 0), castle.NearbyTerrain);
        Assert.True(castle.Layout.TryGetTerrain((31, 14), out var gate));
        Assert.Equal(11, gate);
        Assert.Equal(13, castle.Actors[0].Frame);
        var view = Assert.IsType<OverworldMap<ushort>>(surface.CaptureSettlementViewport());
        Assert.Equal((38, 18), (view.Width, view.Height));
        Assert.True(view.TryGetTerrain(castle.Position, out var playerFrame));
        Assert.Equal(18, playerFrame);
        Assert.True(view.TryGetTerrain((31, 14), out var gateFrame));
        Assert.Equal(gate, gateFrame);
        Assert.Equal(1u, surface.Turns);
        Assert.Equal(8, surface.Food);
        Assert.True(surface.TryGetSurfaceFrame((12, 7), out var monster));
        Assert.Equal(27, monster);
        Assert.False(surface.PollIdle());
        Assert.False(surface.TrySaveAndQuit());
    }

    [Theory]
    [InlineData(42, 0, 75)]
    [InlineData(ushort.MaxValue, 1, 32)]
    public void DungeonHandoffPreservesTheSurfaceAndProvidesTheInitialEntryState(
        ushort seed, ushort mount, ushort expectedFloorSeed)
    {
        var data = new byte[0x3718];
        PutLandmark(data, 49, 2, 2, "Hollow");
        var tiles = Enumerable.Repeat((byte)1, 25).ToArray();
        tiles[6] = 0;
        tiles[11] = 2;
        var slot = MakeSlot();
        SetPosition(slot, 2, 2);
        SetWord(slot, 0x30, mount);
        SetWord(slot, 0x32, seed);
        SetWord(slot, 0xac, 26);
        PutObject(slot, 0, (ushort)(10 + mount), x: 2, y: 2, hits: 0);
        PutObject(slot, 1, 27, x: 3, y: 2, hits: 10);
        var clock = new DungeonClock { Time = new(2026, 12, 5, 0, 0, 0, TimeSpan.Zero) };
        var surface = new Ultima1Session(new(5, 5, tiles), ReadSlot(slot), _ => { },
            NoSpawns with
            {
                Locations = Ultima1DosLayout.ReadLocations(data),
                Text = Ultima1DosLayout.ReadText(data),
                DungeonFloors = (_, _, _, _, time) => TestFloor(cells =>
                    cells[FloorIndex(8, 1)] = new(3, 4, 5, ClockWord(time)))
            },
            clock.GetLocalNow(), clock: clock);
        var objectsBeforeEntry = surface.CaptureCharacter().ReadSurfaceObjects();
        clock.Time = clock.Time.AddMilliseconds(1230);

        var result = surface.Enter();

        var entry = Assert.IsType<Ultima1DungeonEntry>(result.Area);
        Assert.Same(entry, surface.AreaEntry);
        Assert.Equal(new Ultima1Landmark(49, (2, 2), "Hollow"), entry.Landmark);
        Assert.Equal(((1, 1), 1, OverworldAction.South, expectedFloorSeed),
            (entry.Position, entry.Depth, entry.Facing, entry.FloorSeed));
        Assert.Equal((11, 11), (entry.Floor.Width, entry.Floor.Height));
        Assert.True(entry.Floor.TryGetTerrain((8, 1), out var cell));
        Assert.Equal(new Ultima1DungeonCell(3, 4, 5, 0x117), cell);
        Assert.True(entry.Floor.TryGetTerrain((1, 8), out var transposed));
        Assert.Equal(new Ultima1DungeonCell(0, -1, 0, 0), transposed);
        Assert.Equal(new Ultima1NearbyTerrain(1, 6, 1), entry.NearbyTerrain);
        Assert.Equal(((2, 2), 27u, (ushort)8, mount),
            (surface.Position, surface.Turns, surface.Food, surface.TransportIndex));
        Assert.Equal(objectsBeforeEntry, surface.CaptureCharacter().ReadSurfaceObjects());
        Assert.Empty(surface.LastHostileAttacks);
        Assert.False(surface.TrySaveAndQuit());
        Assert.Equal(28u, surface.Turns);
    }

    [Fact]
    public void DungeonEntryBuildsTheFloorWithTheRuleTable()
    {
        var data = new byte[0x3718];
        PutLandmark(data, 49, 2, 2, "Hollow");
        var slot = MakeSlot();
        SetPosition(slot, 2, 2);
        SetWord(slot, 0x32, 42);
        PutObject(slot, 0, 10, x: 2, y: 2, hits: 0);
        var obstacles = Enumerable.Repeat((5, 5), 16).ToArray();
        var clock = new DungeonClock { Time = new(2026, 12, 5, 13, 7, 41, 250, TimeSpan.Zero) };
        var rules = NoSpawns with { Locations = Ultima1DosLayout.ReadLocations(data), DungeonObstacles = obstacles };
        var surface = new Ultima1Session(new(5, 5, Enumerable.Repeat((byte)1, 25).ToArray()), ReadSlot(slot),
            _ => { }, rules, clock.GetLocalNow(), clock: clock);

        var entry = Assert.IsType<Ultima1DungeonEntry>(surface.Enter().Area);

        var expected = Ultima1DungeonFloor.Build(42, (2, 2), 1, (1, 1), new(13, 7, 41, 25), obstacles);
        for (var y = 0; y < Ultima1DungeonFloor.Side; y++)
        {
            for (var x = 0; x < Ultima1DungeonFloor.Side; x++)
            {
                Assert.True(entry.Floor.TryGetTerrain((x, y), out var cell));
                Assert.Equal(expected[x, y], cell);
            }
        }
        Assert.Equal(Ultima1DungeonFloor.UpLadder, expected[1, 1].Geometry);
    }

    [Fact]
    public void DungeonTraversalPreservesOutdoorStateUntilKlimbReturnsToTheSurface()
    {
        var data = new byte[0x3a23];
        PutLandmark(data, 49, 2, 2, "Hollow");
        Encoding.ASCII.GetBytes("Climb", data.AsSpan(0xcdc));
        Encoding.ASCII.GetBytes(" huh?", data.AsSpan(0xce3));
        Encoding.ASCII.GetBytes("Turn first", data.AsSpan(0xcea));
        Encoding.ASCII.GetBytes(" upwards ", data.AsSpan(0xcb1));
        Encoding.ASCII.GetBytes(" downwards ", data.AsSpan(0xccc));
        var slot = MakeSlot();
        SetPosition(slot, 2, 2);
        SetWord(slot, 0x30, 1);
        SetWord(slot, 0x38, 1);
        PutObject(slot, 0, 11, x: 2, y: 2, hits: 0);
        PutObject(slot, 1, 12, x: 3, y: 2, hits: 0);
        var clock = new DungeonClock { Time = new(2026, 12, 5, 0, 0, 0, TimeSpan.Zero) };
        var surface = new Ultima1Session(new(5, 5, Enumerable.Repeat((byte)1, 25).ToArray()),
            ReadSlot(slot), _ => { }, NoSpawns with
            {
                Locations = Ultima1DosLayout.ReadLocations(data),
                Text = Ultima1DosLayout.ReadText(data),
                DungeonFloors = (_, _, depth, position, time) => TestFloor(cells =>
                {
                    cells[FloorIndex(1, 1)] = new(Ultima1DungeonFloor.UpLadder, -1, 0, 0);
                    cells[FloorIndex(1, 2)] = new(Ultima1DungeonFloor.Doorway, -1, 0, 0);
                    cells[FloorIndex(1, 3)] = new(Ultima1DungeonFloor.Doorway, -1, 0, 0);
                    cells[FloorIndex(0, 2)] = new(Ultima1DungeonFloor.Wall, 0, 0, 0);
                    // A fixture word of 999 keeps the blocker out of the encounter scan.
                    cells[FloorIndex(2, 2)] = new(0, 4, 999, 0);

                    // A ladder at (2,1): down on depth 1, up on depth 2, with a creature if the player rode it.
                    cells[FloorIndex(2, 1)] = new((ushort)(depth + 5), (short)(position.X == 2 ? 5 : -1), 0,
                        ClockWord(time));
                })
            }, clock.GetLocalNow(), clock: clock);
        var surfaceObjects = surface.CaptureCharacter().ReadSurfaceObjects();
        var entry = Assert.IsType<Ultima1DungeonEntry>(surface.Enter().Area);

        var turns = 1u;
        var facing = OverworldAction.South;
        Assert.Equal(0, entry.ExitHitPointAward);
        Move(OverworldAction.North, OverworldOutcome.Moved, (1, 2));
        Move(OverworldAction.North, OverworldOutcome.ImpassableTerrain, (1, 2));
        Climb("Climb huh?", rejection: true);
        facing = OverworldAction.West;
        Move(OverworldAction.East, OverworldOutcome.Turned, (1, 2));
        Move(OverworldAction.North, OverworldOutcome.ImpassableTerrain, (1, 2));
        facing = OverworldAction.East;
        Move(OverworldAction.South, OverworldOutcome.Turned, (1, 2));
        Move(OverworldAction.North, OverworldOutcome.Occupied, (1, 2));
        facing = OverworldAction.North;
        Move(OverworldAction.West, OverworldOutcome.Turned, (1, 2));
        Move(OverworldAction.North, OverworldOutcome.Moved, (1, 1));
        facing = OverworldAction.East;
        Move(OverworldAction.East, OverworldOutcome.Turned, (1, 1));
        Move(OverworldAction.North, OverworldOutcome.Moved, (2, 1));
        Climb("Climb\nTurn first", rejection: true);
        Assert.Same(entry.Floor, Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry).Floor);

        facing = OverworldAction.South;
        Move(OverworldAction.East, OverworldOutcome.Turned, (2, 1));
        clock.Time = clock.Time.AddMilliseconds(1230);
        Climb("Climb downwards 2");
        CheckFloor(2, 5, 0x117);

        clock.Time = clock.Time.AddMilliseconds(1120);
        Climb("Climb upwards 1");
        CheckFloor(1, -1, 0x223);
        facing = OverworldAction.West;
        Move(OverworldAction.East, OverworldOutcome.Turned, (2, 1));
        Move(OverworldAction.North, OverworldOutcome.Moved, (1, 1));
        facing = OverworldAction.South;
        Move(OverworldAction.West, OverworldOutcome.Turned, (1, 1));
        Assert.Equal(surfaceObjects, surface.CaptureCharacter().ReadSurfaceObjects());

        Climb("Climb upwards 0");
        Assert.Null(surface.AreaEntry);
        Assert.Equal(((2, 2), (ushort)1, (ushort)7), (surface.Position, surface.TransportIndex, surface.Food));
        Assert.Equal(surfaceObjects, surface.CaptureCharacter().ReadSurfaceObjects());

        void Move(OverworldAction direction, OverworldOutcome expected, (int X, int Y) position)
        {
            Assert.Equal(expected, surface.TakeAction(direction));
            Assert.Equal(++turns, surface.Turns);
            var dungeon = Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry);
            Assert.Equal((position, facing), (dungeon.Position, dungeon.Facing));
            Assert.Equal(((2, 2), (ushort)8), (surface.Position, surface.Food));
        }

        void Climb(string message, bool rejection = false)
        {
            Assert.Equal(new Ultima1OutdoorResponse(message, rejection), surface.TakeAction(Ultima1OutdoorCommand.Klimb));
            Assert.Equal(++turns, surface.Turns);
        }

        void CheckFloor(int depth, short creature, ushort creatureHp)
        {
            var dungeon = Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry);
            Assert.Equal((depth, (2, 1), facing), (dungeon.Depth, dungeon.Position, dungeon.Facing));
            Assert.True(dungeon.Floor.TryGetTerrain(dungeon.Position, out var ladder));
            Assert.Equal(new Ultima1DungeonCell((ushort)(depth + 5), creature, 0, creatureHp), ladder);
            Assert.Equal(8, surface.Food);
        }
    }

    [Theory]
    [InlineData(9900, 0, 0)]
    [InlineData(800, 150, 150)]
    [InlineData(9900, 150, 99)]
    [InlineData(9999, 1000, 0)]
    public void DungeonExitAwardUsesTheDosHitPointCap(ushort hits, ushort accumulated, short applied) =>
        Assert.Equal(applied, Ultima1Session.ExitHitPointAward(hits, accumulated));

    [Fact]
    public void DungeonEntryPursuitKeepsCellHitPointsAndBlockedCommandsSpendEncounterTurns()
    {
        var surface = StartDungeon(MakeSlot(), (_, _, _, _, _) => TestFloor(cells =>
        {
            cells[FloorIndex(2, 2)] = new(Ultima1DungeonFloor.Doorway, 4, Ultima1DungeonFloor.Chest, 27);
            cells[FloorIndex(1, 2)] = new(Ultima1DungeonFloor.Open, -1, Ultima1DungeonFloor.Coffin, 7);
        }), hitPoints: 100);

        var entry = Assert.IsType<Ultima1DungeonEntry>(surface.Enter().Area);
        Assert.Empty(surface.LastDungeonAttacks);
        Assert.True(entry.Floor.TryGetTerrain((2, 2), out var source));
        Assert.Equal(new Ultima1DungeonCell(Ultima1DungeonFloor.Doorway, -1, Ultima1DungeonFloor.Chest, 27), source);
        Assert.True(entry.Floor.TryGetTerrain((1, 2), out var destination));
        Assert.Equal(new Ultima1DungeonCell(Ultima1DungeonFloor.Open, 4, Ultima1DungeonFloor.Coffin, 7), destination);

        Assert.Equal(OverworldOutcome.Occupied, surface.TakeAction(OverworldAction.North));
        Assert.Equal(17, Assert.Single(surface.LastDungeonAttacks).Damage);
        Assert.Equal(83, surface.Character.HitPoints);
        surface.TakeAction(Ultima1OutdoorCommand.Klimb);
        Assert.Equal(17, Assert.Single(surface.LastDungeonAttacks).Damage);
        Assert.Equal((3u, (ushort)66, (ushort)8), (surface.Turns, surface.Character.HitPoints, surface.Food));
    }

    [Theory]
    [InlineData(4, 0, 3, 8, Ultima1DungeonAttackOutcome.Missed, 0, 8, 93, null)]
    [InlineData(9, 427, 3, 8, Ultima1DungeonAttackOutcome.ArmourDestroyed, 0, 8, 93, null)]
    [InlineData(9, 0, 0, 8, Ultima1DungeonAttackOutcome.Hit, 82, 8, 93, null)]
    [InlineData(16, 0, 0, 1, Ultima1DungeonAttackOutcome.FoodStolen, 0, 0, 93, null)]
    [InlineData(21, 6968, 0, 8, Ultima1DungeonAttackOutcome.MentalAttack, 0, 8, 51, null)]
    [InlineData(21, 0, 0, 8, Ultima1DungeonAttackOutcome.Hit, 241, 8, 93, null)]
    [InlineData(2, 0, 0, 8, Ultima1DungeonAttackOutcome.Hit, 5, 8, 93, 4)]
    public void DungeonAttackAppliesTheRetailDamageOrCreatureEffect(short creature, ushort seed, ushort armour,
        ushort food, Ultima1DungeonAttackOutcome outcome, int damage, ushort remainingFood,
        ushort intelligence, int? stolenWeapon)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x22, 93);
        SetWord(slot, 0x28, food);
        SetWord(slot, 0x2a, 1);
        SetWord(slot, 0x2e, armour);
        SetWord(slot, 0x5a, 2);
        SetWord(slot, 0x62, 1);
        SetWord(slot, 0x68, 2);
        var surface = StartDungeon(slot, (_, _, _, _, _) =>
        {
            var floor = TestFloor(cells => cells[FloorIndex(2, 1)] = new(0, creature, 0, 30));
            return new(floor.Cells.ToArray(), seed);
        }, hitPoints: 500);

        surface.Enter();

        var attack = Assert.Single(surface.LastDungeonAttacks);
        Assert.Equal(((2, 1), creature, outcome, damage, stolenWeapon),
            (attack.Position, attack.CreatureIndex, attack.Outcome, attack.Damage, attack.StolenWeaponIndex));
        var destroyed = outcome == Ultima1DungeonAttackOutcome.ArmourDestroyed;
        Assert.Equal((remainingFood == 0 ? 0 : 500 - damage, remainingFood, intelligence, destroyed ? 0 : armour),
            ((int)surface.Character.HitPoints, surface.Food, surface.Character.Intelligence,
                (int)surface.Character.ArmourIndex));
        Assert.Equal(destroyed ? 1 : 2, surface.Character.GetArmourQuantity(3));
        Assert.Equal(1, surface.Character.GetWeaponQuantity(1));
        Assert.Equal(stolenWeapon.HasValue ? 1 : 2, surface.Character.GetWeaponQuantity(4));
        Assert.Equal(remainingFood > 0, surface.IsAlive);
        if (remainingFood == 0)
            Assert.Throws<InvalidOperationException>(() => surface.TakeAction(OverworldAction.North));
    }

    [Theory]
    [InlineData(5, 30)]   // Giant Spider
    [InlineData(15, 230)] // Tangler
    [InlineData(17, 237)] // Wandering Eyes
    public void DungeonCreaturesAtDepthFiveDealOrdinaryDamageAndLeaveMovementAvailable(short creature, int damage)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x28, 100);
        var surface = StartDungeon(slot, (_, _, depth, _, _) => TestFloor(cells =>
        {
            cells[FloorIndex(1, 1)] = new(Ultima1DungeonFloor.DownLadder, -1, 0, 0);
            if (depth == 5)
                cells[FloorIndex(2, 1)] = new(Ultima1DungeonFloor.Open, creature, 0, 30);
        }), hitPoints: 999);
        surface.Enter();
        for (var depth = 1; depth < 5; depth++)
            surface.TakeAction(Ultima1OutdoorCommand.Klimb);

        var attack = Assert.Single(surface.LastDungeonAttacks);
        Assert.Equal((creature, Ultima1DungeonAttackOutcome.Hit, damage),
            (attack.CreatureIndex, attack.Outcome, attack.Damage));
        Assert.Equal((999 - damage, 100), ((int)surface.Character.HitPoints, (int)surface.Food));
        Assert.Equal(OverworldOutcome.Moved, surface.TakeAction(OverworldAction.North));
        Assert.Equal((1, 2), Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry).Position);
        Assert.Equal(100, surface.Food);
    }

    [Theory]
    [InlineData(8, 47, 0, 0, Ultima1DungeonAttackOutcome.Missed)]
    [InlineData(16, 47, 0, 0, Ultima1DungeonAttackOutcome.Hit)]
    [InlineData(8, 0, 47, 0, Ultima1DungeonAttackOutcome.Hit)]
    [InlineData(16, 0, 0, 3, Ultima1DungeonAttackOutcome.Missed)]
    [InlineData(24, 0, 0, 3, Ultima1DungeonAttackOutcome.Hit)]
    public void DungeonEvasionUsesAgilityAndArmourAtTheRetailThreshold(ushort seed, ushort agility, ushort stamina,
        ushort armour, Ultima1DungeonAttackOutcome expected)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x1a, agility);
        SetWord(slot, 0x1c, stamina);
        SetWord(slot, 0x2e, armour);
        var surface = StartDungeon(slot, (_, _, _, _, _) =>
        {
            var floor = TestFloor(cells => cells[FloorIndex(2, 1)] = new(0, 4, 0, 30));
            return new(floor.Cells.ToArray(), seed);
        }, hitPoints: 100);

        surface.Enter();

        Assert.Equal(expected, Assert.Single(surface.LastDungeonAttacks).Outcome);
        Assert.Equal(expected == Ultima1DungeonAttackOutcome.Hit ? 83 : 100, surface.Character.HitPoints);
    }

    [Fact]
    public void DungeonKlimbRunsEncountersOnTheDestinationFloor()
    {
        var surface = StartDungeon(MakeSlot(), (_, _, depth, _, _) => TestFloor(cells =>
        {
            cells[FloorIndex(1, 1)] = new(depth == 1 ? Ultima1DungeonFloor.DownLadder : Ultima1DungeonFloor.UpLadder,
                -1, 0, 0);
            if (depth == 2)
                cells[FloorIndex(2, 1)] = new(0, 16, 0, 30);
        }), hitPoints: 100);

        surface.Enter();
        Assert.Empty(surface.LastDungeonAttacks);
        surface.TakeAction(Ultima1OutdoorCommand.Klimb);
        Assert.Equal(Ultima1DungeonAttackOutcome.FoodStolen, Assert.Single(surface.LastDungeonAttacks).Outcome);
        Assert.Equal(4, surface.Food);
        surface.TakeAction(Ultima1OutdoorCommand.Klimb);
        Assert.Empty(surface.LastDungeonAttacks);
        Assert.Equal((3u, (ushort)4, 1), (surface.Turns, surface.Food,
            Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry).Depth));
    }

    [Fact]
    public void DungeonAttackUsesFacingAndCompletesTheQuestBeforeTheCreatureTurn()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x18, 35);
        SetWord(slot, 0x1a, 50);
        SetWord(slot, 0x2a, 1);
        SetWord(slot, 0x3e, ushort.MaxValue);
        var surface = StartDungeon(slot, (_, _, depth, _, _) => TestFloor(cells =>
        {
            cells[FloorIndex(1, 1)] = new(Ultima1DungeonFloor.DownLadder, -1, 0, 0);
            if (depth != 3)
                return;
            cells[FloorIndex(1, 2)] = new(0, -1, Ultima1DungeonFloor.Coffin, 1);
            cells[FloorIndex(1, 3)] = new(0, 9, 0, 30);
        }), hitPoints: 100);

        surface.Enter();
        surface.TakeAction(Ultima1OutdoorCommand.Klimb);
        surface.TakeAction(Ultima1OutdoorCommand.Klimb);
        var attack = surface.Attack(OverworldAction.West);

        Assert.Equal(Ultima1AttackOutcome.Killed, attack.Outcome);
        Assert.Equal(((1, 2), (short)9), (attack.Dungeon!.Position!.Value, attack.Dungeon.CreatureIndex!.Value));
        Assert.True(attack.Dungeon.QuestCompleted);
        Assert.Equal((4u, (ushort)13, (ushort)18, (ushort)100), (surface.Turns, surface.Coin, surface.Experience,
            surface.Character.HitPoints));
        Assert.Empty(surface.LastDungeonAttacks);
        Assert.Equal(1, surface.Character.CastleQuest(2));
        var dungeon = Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry);
        Assert.Equal(36, dungeon.ExitHitPointAward);
        Assert.True(dungeon.Floor.TryGetTerrain((1, 2), out var target));
        Assert.Equal(new Ultima1DungeonCell(0, -1, Ultima1DungeonFloor.Coffin, 0), target);
    }

    [Fact]
    public void DungeonDestroyOpensTheWayForPursuitOnTheSameTurn()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x2c, Ultima1Spell.Destroy);
        SetWord(slot, 0x80 + 2 * Ultima1Spell.Destroy, 1);
        var surface = StartDungeon(slot, (_, _, _, _, _) => TestFloor(cells =>
        {
            cells[FloorIndex(1, 2)] = new(Ultima1DungeonFloor.ForceField, -1, 0, 7);
            cells[FloorIndex(1, 3)] = new(0, 2, 0, 30);
        }), hitPoints: 100);

        surface.Enter();
        surface.StartCast();

        Assert.Null(surface.CastPrompt);
        Assert.Equal(Ultima1CastOutcome.DestroyedField, surface.LastCastResult!.Outcome);
        Assert.Equal(0, surface.Character.GetSpellQuantity(Ultima1Spell.Destroy));
        Assert.Equal(2u, surface.Turns);
        var dungeon = Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry);
        Assert.True(dungeon.Floor.TryGetTerrain((1, 2), out var target));
        Assert.Equal(new Ultima1DungeonCell(0, 2, 0, 7), target);
    }

    [Theory]
    [InlineData(Ultima1DungeonFloor.Open, true)]
    [InlineData(Ultima1DungeonFloor.Doorway, false)]
    public void DungeonSearchRevealsTheFacingDoorBeforePursuit(ushort origin, bool revealed)
    {
        var surface = StartDungeon(MakeSlot(), (_, _, _, _, _) => TestFloor(cells =>
        {
            cells[FloorIndex(1, 1)] = new(origin, -1, 0, 0);
            cells[FloorIndex(1, 2)] = new(Ultima1DungeonFloor.ConcealedDoor, -1, Ultima1DungeonFloor.Chest, 7);
            cells[FloorIndex(1, 3)] = new(Ultima1DungeonFloor.Open, 4, 0, 27);
            cells[FloorIndex(2, 1)] = new(Ultima1DungeonFloor.ConcealedDoor, -1, 0, 0);
        }), hitPoints: 100);
        surface.Enter();

        surface.InformAndSearch();

        var dungeon = Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry);
        Assert.Equal(2u, surface.Turns);
        Assert.True(dungeon.Floor.TryGetTerrain((1, 2), out var ahead));
        Assert.Equal(revealed
            ? new Ultima1DungeonCell(Ultima1DungeonFloor.Doorway, 4, Ultima1DungeonFloor.Chest, 7)
            : new Ultima1DungeonCell(Ultima1DungeonFloor.ConcealedDoor, -1, Ultima1DungeonFloor.Chest, 7), ahead);
        Assert.True(dungeon.Floor.TryGetTerrain((2, 1), out var beside));
        Assert.Equal(Ultima1DungeonFloor.ConcealedDoor, beside.Geometry);
    }

    [Fact]
    public void DungeonCoffinCanReleaseACreatureBeforeItsAttackTurn()
    {
        var surface = StartDungeon(MakeSlot(), (_, _, _, _, _) => TestFloor(cells =>
        {
            cells[FloorIndex(1, 1)] = new(Ultima1DungeonFloor.Open, -1, Ultima1DungeonFloor.Coffin, 0);
            cells[FloorIndex(1, 2)] = new(Ultima1DungeonFloor.DownLadder, -1, Ultima1DungeonFloor.Chest, 7);
        }), hitPoints: 100);
        surface.Enter();

        var opened = surface.TakeAction(Ultima1OutdoorCommand.Open);
        Assert.True(opened.CoffinAmbush);
        Assert.False(opened.CoffinLooted);

        var dungeon = Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry);
        Assert.Equal((short)4, Assert.Single(surface.LastDungeonAttacks).CreatureIndex);
        Assert.Equal((0, 2u), ((int)surface.Coin, surface.Turns));
        Assert.True(dungeon.Floor.TryGetTerrain((1, 1), out var coffin));
        Assert.Equal(Ultima1DungeonFloor.Coffin, coffin.Fixture);
        Assert.True(dungeon.Floor.TryGetTerrain((1, 2), out var ahead));
        Assert.Equal((Ultima1DungeonFloor.DownLadder, Ultima1DungeonFloor.Chest, (short)4),
            (ahead.Geometry, ahead.Fixture, ahead.CreatureIndex));
    }

    [Fact]
    public void DungeonCoffinFacingAWallIsLootedWithoutAnAmbush()
    {
        var surface = StartDungeon(MakeSlot(), (_, _, _, _, _) => TestFloor(cells =>
        {
            cells[FloorIndex(1, 1)] = new(Ultima1DungeonFloor.Open, -1, Ultima1DungeonFloor.Coffin, 0);
            cells[FloorIndex(1, 2)] = new(Ultima1DungeonFloor.Wall, -1, Ultima1DungeonFloor.NoFixture, 0);
        }), hitPoints: 100);
        surface.Enter();

        var response = surface.TakeAction(Ultima1OutdoorCommand.Open);

        Assert.True(response.CoffinLooted);
        Assert.False(response.CoffinAmbush);
    }

    [Theory]
    [InlineData(0, 67, true, true)]
    [InlineData(0, 67, false, true)]
    [InlineData(0, 68, true, false)]
    [InlineData(3, 0, true, false)]
    public void DungeonChestTrapDependsOnAgilityAndClass(ushort characterClass, ushort agility, bool sound, bool trapped)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x12, characterClass);
        SetWord(slot, 0x1a, agility);
        SetWord(slot, 0x38, sound ? (ushort)1 : (ushort)0);
        var surface = StartDungeon(slot, (_, _, _, _, _) => TestFloor(cells =>
            cells[FloorIndex(1, 1)] = new(Ultima1DungeonFloor.Open, -1, Ultima1DungeonFloor.Chest, 0)), hitPoints: 1);
        surface.Enter();

        Assert.Equal(sound, surface.TakeAction(Ultima1OutdoorCommand.Get).PlayRejectionSound);
        var response = surface.TakeAction(Ultima1OutdoorCommand.Unlock);

        var dungeon = Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry);
        Assert.Equal(3u, surface.Turns);
        Assert.Equal(sound && trapped, response.PlayTrapSound);
        Assert.Equal(!trapped, response.ContainerOpened);
        Assert.False(response.CoffinAmbush);
        Assert.False(response.PlayRejectionSound);
        Assert.Equal(!trapped, surface.IsAlive);
        Assert.Equal(!trapped, surface.Coin > 0);
        Assert.True(dungeon.Floor.TryGetTerrain((1, 1), out var player));
        Assert.Equal(trapped ? Ultima1DungeonFloor.Chest : Ultima1DungeonFloor.NoFixture, player.Fixture);
    }

    [Fact]
    public void DungeonPrayerMapsTheUnlistedRollToDownLadderWithoutSpendingCharges()
    {
        var surface = StartDungeon(MakeSlot(), (_, _, _, _, _) =>
        {
            var floor = TestFloor(cells => cells[FloorIndex(1, 1)] = new(Ultima1DungeonFloor.UpLadder, -1, 0, 0));
            return new(floor.Cells.ToArray(), 24);
        }, hitPoints: 12);

        surface.Enter();
        surface.StartCast();

        Assert.Null(surface.CastPrompt);
        Assert.Equal(Ultima1CastOutcome.CreatedLadder, surface.LastCastResult!.Outcome);
        Assert.Equal((2u, (ushort)12, (ushort)8), (surface.Turns, surface.Character.HitPoints, surface.Food));
        Assert.Equal(0, surface.Character.GetSpellQuantity(Ultima1Spell.Prayer));
        Assert.Equal(0, surface.Character.GetSpellQuantity(Ultima1Spell.LadderDown));
        var dungeon = Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry);
        Assert.True(dungeon.Floor.TryGetTerrain(dungeon.Position, out var tile));
        Assert.Equal(Ultima1DungeonFloor.DownLadder, tile.Geometry);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(33)]
    public void SettlementCastRefusesAndSpendsTheLocalTurnWithoutConsumingTheSpell(int landmark)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x2c, Ultima1Spell.Kill);
        SetWord(slot, 0x80 + 2 * Ultima1Spell.Kill, 1);
        var surface = StartSettlement(landmark, slot, ThroneSettlement(), []);
        var turns = surface.Turns;

        surface.StartCast();

        Assert.IsType<Ultima1SettlementEntry>(surface.AreaEntry);
        Assert.Null(surface.CastPrompt);
        Assert.Equal(Ultima1CastOutcome.UnavailableHere, surface.LastCastResult!.Outcome);
        Assert.Equal(turns + 1, surface.Turns);
        Assert.Equal(1, surface.Character.GetSpellQuantity(Ultima1Spell.Kill));
    }

    [Fact]
    public void DungeonPassAndInventoryCommandsResumeTheCreatureTurn()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x62, 1);
        var surface = StartDungeon(slot, (_, _, _, _, _) => TestFloor(cells =>
            cells[FloorIndex(1, 5)] = new(0, 4, 0, 30)), hitPoints: 100);
        var entry = Assert.IsType<Ultima1DungeonEntry>(surface.Enter().Area);

        Assert.Equal(OverworldOutcome.Waited, surface.TakeAction(OverworldAction.Wait));
        Assert.Equal((2u, (ushort)8), (surface.Turns, surface.Food));
        var dungeon = Assert.IsType<Ultima1DungeonEntry>(surface.AreaEntry);
        Assert.Equal((entry.Position, entry.Facing), (dungeon.Position, dungeon.Facing));
        Assert.Empty(surface.LastDungeonAttacks);

        for (var poll = 0; poll < 1499; poll++)
            Assert.False(surface.PollIdle());
        Assert.True(surface.PollIdle());
        Assert.Equal(3u, surface.Turns);
        Assert.Empty(surface.LastDungeonAttacks);

        surface.StartReady();
        surface.ChooseReadyCategory(Ultima1EquipmentKind.Weapon);
        for (var poll = 0; poll < 1500; poll++)
            Assert.False(surface.PollIdle());
        Assert.Equal(3u, surface.Turns);
        Assert.Throws<InvalidOperationException>(() => surface.TakeAction(OverworldAction.Wait));
        surface.ChooseReadyItem(1);
        Assert.Equal((4u, (ushort)1), (surface.Turns, surface.Character.WeaponIndex));
        Assert.Single(surface.LastDungeonAttacks);

        surface.OpenZtats();
        Assert.Contains(new Ultima1ZtatsEntry("Weapon1", 1, true), surface.ZtatsPage!.Entries);
        Assert.Throws<InvalidOperationException>(() => surface.Attack());
        Assert.Equal(4u, surface.Turns);
        surface.AdvanceZtats();
        Assert.Equal((5u, (ushort)8), (surface.Turns, surface.Food));
        Assert.Single(surface.LastDungeonAttacks);
        Assert.Null(surface.ZtatsPage);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(33, false)]
    public void SettlementSearchInventoryAndQuitUseTheLocalTurn(int landmark, bool sound)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x38, sound ? (ushort)1 : (ushort)0);
        var surface = StartSettlement(landmark, slot, OpenSettlement(), []);
        var position = surface.CurrentSettlement!.Position;

        var information = surface.InformAndSearch();
        Assert.Equal(landmark, information.Landmark!.Id);
        Assert.Equal(landmark == 1 ? "Town of Market" : "Market", information.Description);
        Assert.Equal((2u, position), (surface.Turns, surface.CurrentSettlement!.Position));

        surface.StartReady();
        for (var poll = 0; poll < 1499; poll++)
            Assert.False(surface.PollIdle());
        Assert.Equal(2u, surface.Turns);
        Assert.True(surface.PollIdle());
        Assert.Equal("No selection", surface.LastReadyMessage);

        surface.OpenZtats();
        Assert.Throws<InvalidOperationException>(() => surface.InformAndSearch());
        Assert.Equal(3u, surface.Turns);
        surface.AdvanceZtats();
        Assert.Equal(4u, surface.Turns);

        Assert.False(surface.TrySaveAndQuit());
        Assert.False(surface.HasQuit);
        Assert.Null(surface.SaveError);
        Assert.Equal(new Ultima1OutdoorResponse("Quit: go outside", sound), surface.LastSaveRefusal);
        Assert.Equal((5u, (ushort)8, position), (surface.Turns, surface.Food, surface.CurrentSettlement!.Position));
    }

    [Theory]
    [InlineData(4, 1, 8)]
    [InlineData(16, 100, 1)]
    public void FatalDungeonQuitRefusalReturnsOutdoorsAfterTheResurrectionTimer(short creature, ushort hits, ushort food)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x24, 30);
        SetWord(slot, 0x28, food);
        SetWord(slot, 0x2a, 1);
        SetWord(slot, 0x62, 1);
        var surface = StartDungeon(slot, (_, _, _, _, _) => TestFloor(cells =>
            cells[FloorIndex(1, 3)] = new(0, creature, 0, 30)), hits);

        surface.Enter();
        Assert.True(surface.IsAlive);
        Assert.False(surface.TrySaveAndQuit());
        Assert.False(surface.HasQuit);
        Assert.NotNull(surface.LastSaveRefusal);
        Assert.Single(surface.LastDungeonAttacks);
        Assert.False(surface.IsAlive);
        Assert.Equal((2u, (ushort)0, (ushort)0, (ushort)0),
            (surface.Turns, surface.Character.HitPoints, surface.Food, surface.Coin));
        Assert.False(surface.PollIdle());
        Assert.Throws<InvalidOperationException>(() => surface.StartReady());
        Assert.False(surface.AdvanceResurrection(80));
        Assert.Equal((ushort)1, surface.Character.HitPoints);
        Assert.True(surface.AdvanceResurrection(int.MaxValue));
        Assert.Null(surface.AreaEntry);
        Assert.Null(surface.Resurrection);
        Assert.Equal((2u, (ushort)99, (ushort)99, (ushort)0, (ushort)0),
            (surface.Turns, surface.Character.HitPoints, surface.Food,
                surface.Character.WeaponIndex, surface.Character.GetWeaponQuantity(1)));
        Assert.Equal(OverworldOutcome.Waited, surface.TakeAction(OverworldAction.Wait));
        Assert.Equal(3u, surface.Turns);
    }

    private static Ultima1Session StartDungeon(byte[] slot, Ultima1DungeonFloorBuilder floors, ushort hitPoints)
    {
        var data = new byte[0x3a23];
        PutLandmark(data, 49, 2, 2, "Hollow");
        SetPosition(slot, 2, 2);
        SetWord(slot, 0x16, hitPoints);
        PutObject(slot, 0, 10, x: 2, y: 2, hits: 0);
        return new(new(5, 5, Enumerable.Repeat((byte)1, 25).ToArray()), ReadSlot(slot), _ => { },
            InventoryRules() with
            {
                Locations = Ultima1DosLayout.ReadLocations(data),
                Text = Ultima1DosLayout.ReadText(data),
                DungeonFloors = floors
            }, DateTimeOffset.UnixEpoch);
    }

    private static Ultima1DungeonFloorResult TestFloor(Action<Ultima1DungeonCell[]> fill)
    {
        var cells = new Ultima1DungeonCell[Ultima1DungeonFloor.Side * Ultima1DungeonFloor.Side];
        Array.Fill(cells, new(0, Ultima1DungeonFloor.NoCreature, 0, 0));
        fill(cells);
        return new(cells, 0);
    }

    private static int FloorIndex(int x, int y) => Ultima1DungeonFloor.Side * y + x;

    private static ushort ClockWord(Ultima1DosClock time) => (ushort)((time.Second << 8) | time.Hundredths);

    private sealed class DungeonClock : TimeProvider
    {
        internal DateTimeOffset Time { get; set; }
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => Time;
    }

    [Fact]
    public void SettlementTurnsUseLocalBlockingAndReturnToTheSuspendedMountedSurface()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x30, 1);
        PutObject(slot, 0, 11, x: 10, y: 7, hits: 0);
        PutObject(slot, 1, 27, x: 12, y: 7, hits: 10);
        var tiles = OpenSettlement();
        tiles[16 * 38 + 19] = 23;
        tiles[17 * 38 + 18] = 63;
        tiles[17 * 38 + 20] = 51;
        var surface = StartSettlement(1, slot, tiles, [new(21, 18, 17, 1)]);

        Assert.Equal((19, 17), surface.CurrentSettlement!.Position);
        Assert.Equal(1u, surface.Turns);
        Assert.Equal(OverworldOutcome.ImpassableTerrain, surface.TakeAction(OverworldAction.North));
        Assert.Equal(OverworldOutcome.Occupied, surface.TakeAction(OverworldAction.West));
        Assert.Equal(OverworldOutcome.Moved, surface.TakeAction(OverworldAction.East));
        Assert.Equal((20, 17), surface.CurrentSettlement!.Position);
        for (var poll = 0; poll < 1499; poll++)
            Assert.False(surface.PollIdle());
        Assert.True(surface.PollIdle());
        Assert.Equal(5u, surface.Turns);
        Assert.Equal(8, surface.Food);
        Assert.Equal(OverworldOutcome.Exited, surface.TakeAction(OverworldAction.South));

        Assert.Null(surface.AreaEntry);
        Assert.Null(surface.CurrentSettlement);
        Assert.Equal(((10, 7), 6u, 7, 1), (surface.Position, surface.Turns, (int)surface.Food, (int)surface.TransportIndex));
        var resumed = surface.CaptureCharacter();
        Assert.Equal((10, 7, 6u), ((int)resumed.SurfaceX, (int)resumed.SurfaceY, resumed.SurfaceTurns));
        Assert.Equal(11, resumed.ReadSurfaceObjects()[0].Frame);

        surface.Enter();
        Assert.Equal((19, 17), surface.CurrentSettlement!.Position);
        Assert.Equal(7u, surface.Turns);
        Assert.Equal(7, surface.Food);
    }

    [Fact]
    public void LocalPickpocketKeepsTheReadiedWeaponAndChangesTheSavedInventory()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x1a, 130);
        SetWord(slot, 0x2a, 15);
        SetWord(slot, 0x7e, 2);
        SetWord(slot, 0x7c, 3);
        var surface = StartSettlement(1, slot, OpenSettlement(), [new(19, 20, 17, 1)], seed: 0);

        surface.TakeAction(OverworldAction.Wait);

        Assert.Empty(surface.LastSettlementSounds);
        Assert.Equal(new Ultima1SettlementActor(19, 20, 17, 1), surface.CurrentSettlement!.Actors[0]);
        Assert.Equal(2, surface.CaptureCharacter().GetWeaponQuantity(15));
        Assert.Equal(2, surface.CaptureCharacter().GetWeaponQuantity(14));
    }

    [Fact]
    public void SuccessfulSettlementAttackAlertsGuardsAndQueuesNearbyAttemptsInSlotOrder()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x18, 40);
        SetWord(slot, 0x1a, 100);
        SetWord(slot, 0x2a, 1);
        var surface = StartSettlement(1, slot, OpenSettlement(),
            [new(19, 20, 17, 1), new(17, 18, 16, 500), new(17, 23, 14, 500), new(17, 19, 16, 500)]);

        Assert.Equal(Ultima1AttackOutcome.Killed, surface.Attack(OverworldAction.East).Outcome);

        var state = surface.CurrentSettlement!;
        Assert.True(state.GuardsAlerted);
        Assert.Equal(new Ultima1SettlementActor(-1, 127, 17, 1), state.Actors[0]);
        Assert.Equal(new Ultima1SettlementActor(17, 22, 14, 500), state.Actors[2]);
        Assert.Equal(new[] { state.Actors[1], state.Actors[3] }, surface.LastGuardAttacks);
        Assert.Equal(
            [Ultima1SettlementSound.PersonStep, Ultima1SettlementSound.GuardSwing, Ultima1SettlementSound.PlayerHurt,
                Ultima1SettlementSound.GuardSwing],
            surface.LastSettlementSounds);
        Assert.Equal(3, surface.Character.HitPoints);
        Assert.Equal(1, surface.Experience);
        Assert.Equal(2u, surface.Turns);
    }

    [Fact]
    public void TownGuardCanMissOnTheSecondEvasionRoll()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x1a, 100);
        SetWord(slot, 0x2a, 1);
        var surface = StartSettlement(1, slot, OpenSettlement(),
            [new(19, 20, 17, 1), new(17, 19, 16, 500)], seed: 32);

        Assert.Equal(Ultima1AttackOutcome.Killed, surface.Attack(OverworldAction.East).Outcome);

        Assert.Single(surface.LastGuardAttacks);
        Assert.Equal([Ultima1SettlementSound.GuardSwing], surface.LastSettlementSounds);
        Assert.Equal(12, surface.Character.HitPoints);
    }

    [Fact]
    public void CastleGuardUsesItsOwnEvasionThresholdAndLethalDamageReturnsOutdoors()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x16, 2);
        SetWord(slot, 0x1a, 100);
        SetWord(slot, 0x24, 30);
        SetWord(slot, 0x2a, 1);
        var surface = StartSettlement(33, slot, OpenSettlement(),
            [new(19, 1, 9, 1), new(17, 0, 8, 500), new(17, 1, 8, 500)], seed: 0);

        Assert.Equal(Ultima1AttackOutcome.Killed, surface.Attack(OverworldAction.East).Outcome);

        Assert.Single(surface.LastGuardAttacks);
        Assert.False(surface.IsAlive);
        Assert.Equal((0, 0, 2u), ((int)surface.Character.HitPoints, (int)surface.Coin, surface.Turns));
        Assert.Throws<InvalidOperationException>(() => surface.TakeAction(OverworldAction.Wait));
        Assert.True(surface.AdvanceResurrection(int.MaxValue));
        Assert.Null(surface.CurrentSettlement);
        Assert.Null(surface.AreaEntry);
        Assert.Equal((99, 99, 2u), ((int)surface.Character.HitPoints, (int)surface.Food, surface.Turns));
        surface.TakeAction(OverworldAction.Wait);
        Assert.Equal(3u, surface.Turns);
    }

    [Theory]
    [InlineData(0, 10, 7000, true, true)]
    [InlineData(0, 10, 6999, true, false)]
    [InlineData(1, 8, 7000, false, false)]
    public void CastleExitChecksEscortPositionAndUsesExperienceBeforeTheReward(int x, int y, ushort experience,
        bool rescued, bool placed)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x16, 40);
        SetWord(slot, 0x24, 8);
        SetWord(slot, 0x26, experience);
        SetWord(slot, 0xa6, 20);
        var ground = Enumerable.Repeat((byte)1, 168 * 156).ToArray();
        ground[14 * 168 + 17] = 2;
        var surface = StartSettlement(33, slot, OpenSettlement(), [new(22, x, y, 1)],
            ground: new(168, 156, ground));

        Assert.Equal(OverworldOutcome.Exited, surface.TakeAction(OverworldAction.West));

        Assert.Equal((10, 7), surface.Position);
        Assert.Equal(2u, surface.Turns);
        Assert.Equal(rescued ? 540 : 40, surface.Character.HitPoints);
        Assert.Equal(rescued ? 508 : 8, surface.Coin);
        Assert.Equal(experience + (rescued ? 500 : 0), surface.Experience);
        Assert.Equal(rescued, surface.LastSettlementRescue is not null);
        Assert.Equal(placed, surface.LastSettlementRescue?.TimeMachineDisclosed == true);
        Assert.Equal(placed ? 1 : 0, surface.CaptureCharacter().GetTransportQuantity(7));
        if (placed)
        {
            Assert.Equal((17, 14), surface.LastSettlementRescue!.TimeMachinePlaced);
            Assert.Equal(new Ultima1DosSurfaceObject(18, 2, 17, 14, 0),
                surface.CaptureCharacter().ReadSurfaceObjects()[1]);
        }
    }

    [Fact]
    public void CastleKeyOpensOnlyItsAssociatedDoor()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x18, 40);
        SetWord(slot, 0x1a, 100);
        SetWord(slot, 0x2a, 1);
        var tiles = OpenSettlement();
        tiles[9 * 38] = 61;
        tiles[10 * 38] = 60;
        tiles[8 * 38] = 11;
        var surface = StartSettlement(33, slot, tiles, [new(19, 1, 9, 1)]);

        Assert.Equal(60, Assert.IsType<Ultima1SettlementEntry>(surface.AreaEntry).CastleKeyId);
        Assert.Equal(Ultima1SettlementUnlockOutcome.NoKey, surface.UnlockSettlementCell());

        surface = StartSettlement(33, slot, tiles, [new(19, 1, 9, 1)]);
        Assert.Equal(Ultima1AttackOutcome.Killed, surface.Attack(OverworldAction.East).Outcome);
        Assert.True(surface.CurrentSettlement!.HasCastleKey);
        Assert.Equal(Ultima1SettlementUnlockOutcome.WrongLock, surface.UnlockSettlementCell());
        surface.TakeAction(OverworldAction.South);
        Assert.Equal(Ultima1SettlementUnlockOutcome.Unlocked, surface.UnlockSettlementCell());
        Assert.True(surface.CurrentSettlement!.Layout.TryGetTerrain((0, 9), out var gate));
        Assert.Equal(1, gate);
    }

    private static byte[] OpenSettlement() => Enumerable.Repeat((byte)1, 38 * 18).ToArray();

    [Theory]
    [InlineData(1704, 3, true)] // 37: even a Thief is caught.
    [InlineData(1712, 3, false)] // 38: a Thief succeeds.
    [InlineData(1712, 0, true)]
    [InlineData(2024, 0, true)] // 77: a Fighter is still caught.
    [InlineData(0, 0, false)] // 78: a Fighter succeeds.
    public void SettlementTheftChecksClassAndAlertsGuardsBeforeTheirTurn(ushort seed, ushort classIndex, bool caught)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x12, classIndex);
        var tiles = OpenSettlement();
        tiles[17 * 38 + 19] = 55;
        var surface = StartSettlement(1, slot, tiles, [new(17, 23, 17, 100)], seed);

        Assert.False(surface.TakeAction(Ultima1OutdoorCommand.Steal).PlayRejectionSound);

        var state = surface.CurrentSettlement!;
        Assert.Equal(caught, state.GuardsAlerted);
        Assert.Equal(caught ? 22 : 23, state.Actors[0].X);
        Assert.Equal(caught ? 0 : 1, Enumerable.Range(1, 5).Sum(i => surface.Character.GetArmourQuantity(i)));
        Assert.Equal(2u, surface.Turns);
        if (caught)
        {
            surface.TakeAction(Ultima1OutdoorCommand.Steal);
            Assert.Equal(0, Enumerable.Range(1, 5).Sum(i => surface.Character.GetArmourQuantity(i)));
            Assert.Equal(3u, surface.Turns);
        }
    }

    [Theory]
    [InlineData(57, 9998, 9999, 254, 254)]
    [InlineData(59, 200, 200, 254, 255)]
    [InlineData(59, 200, 200, 255, 255)]
    [InlineData(58, 200, 200, 254, 254)]
    public void TheftUsesTheRawMarkerAndUpdatesTheSavedFoodOrInventory(byte marker, ushort initialFood,
        ushort expectedFood, ushort initialWeapons, ushort expectedWeapons)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x28, initialFood);
        SetWord(slot, 0x38, 1);
        SetWord(slot, 0x6e, initialWeapons);
        var tiles = OpenSettlement();
        tiles[17 * 38 + 19] = marker;
        var surface = StartSettlement(1, slot, tiles, [], seed: 0);

        var response = surface.TakeAction(Ultima1OutdoorCommand.Steal);
        var saved = surface.CaptureCharacter();

        Assert.Equal(marker == 58, response.PlayRejectionSound);
        Assert.Equal(expectedFood, saved.Food);
        Assert.Equal(expectedWeapons, saved.GetWeaponQuantity(7));
        Assert.Equal(2u, saved.SurfaceTurns);
        Assert.False(surface.CurrentSettlement!.GuardsAlerted);
        Assert.Equal(OverworldOutcome.Exited, surface.TakeAction(OverworldAction.South));
        Assert.Equal(expectedFood, surface.Food);
    }

    [Fact]
    public void FoodTransactionSpendsOneLocalTurnAndCarriesFoodOutOfTown()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x22, 20);
        SetWord(slot, 0x24, 100);
        SetWord(slot, 0x28, 200);
        var tiles = OpenSettlement();
        tiles[17 * 38 + 19] = 57;
        var surface = StartSettlement(1, slot, tiles, []);
        var entered = surface.Turns;

        surface.TakeAction(Ultima1OutdoorCommand.Transact);
        Assert.Equal(Ultima1TradeStage.BuyOrSell, surface.TradePrompt!.Stage);
        surface.EnterTradeKey('b');
        Assert.Equal(Ultima1TradeStage.FoodQuantity, surface.TradePrompt!.Stage);
        Assert.Throws<InvalidOperationException>(() => surface.TakeAction(OverworldAction.South));
        for (var i = 0; i < 1500; i++)
            Assert.False(surface.PollIdle());
        Assert.Equal(entered, surface.Turns);
        foreach (var key in "012\b3\r")
            surface.EnterTradeKey(key);

        Assert.Equal(Ultima1TradeOutcome.Purchased, surface.LastTradeResult!.Outcome);
        Assert.Equal(entered + 1, surface.Turns);
        Assert.Equal(48, surface.Coin);
        Assert.Equal(330, surface.Food);
        Assert.Equal(330, surface.CaptureCharacter().Food);
        Assert.Equal(OverworldOutcome.Exited, surface.TakeAction(OverworldAction.South));
        Assert.Equal(330, surface.Food);
        surface.TakeAction(OverworldAction.Wait);
        Assert.Equal(329, surface.Food);
    }

    [Fact]
    public void ArmourStockUsesTheTurnThresholdAndSellingClearsEquipment()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x1e, 40);
        SetWord(slot, 0x22, 20);
        SetWord(slot, 0x24, 900);
        SetWord(slot, 0x2e, 5);
        SetWord(slot, 0x5e, 254);
        var tiles = OpenSettlement();
        tiles[17 * 38 + 19] = 54;
        SetWord(slot, 0xac, 2999);
        var surface = StartSettlement(1, slot, tiles, []);

        surface.StartTransact();
        surface.EnterTradeKey('B');
        Assert.Equal(new[] { 'b', 'c', 'd' }, surface.TradePrompt!.Offers.Select(offer => offer.Key));
        surface.EnterTradeKey('F');
        Assert.Equal(Ultima1TradeOutcome.Cancelled, surface.LastTradeResult!.Outcome);

        surface.StartTransact();
        surface.EnterTradeKey('b');
        Assert.Equal(new[] { 'b', 'c', 'd', 'e', 'f' }, surface.TradePrompt!.Offers.Select(offer => offer.Key));
        surface.EnterTradeKey('f');
        Assert.Equal(Ultima1TradeOutcome.Purchased, surface.LastTradeResult!.Outcome);
        Assert.Equal(255, surface.Character.GetArmourQuantity(5));
        Assert.Equal(675, surface.Coin);

        surface.StartTransact();
        surface.EnterTradeKey('s');
        surface.EnterTradeKey('f');
        Assert.Equal(Ultima1TradeOutcome.Sold, surface.LastTradeResult!.Outcome);
        Assert.Equal(254, surface.Character.GetArmourQuantity(5));
        Assert.Equal(0, surface.Character.ArmourIndex);
        Assert.Equal(725, surface.Coin);
    }

    [Fact]
    public void OrdinarySpellPurchaseSpendsOnlyGold()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x20, 40);
        SetWord(slot, 0x24, 100);
        var tiles = OpenSettlement();
        tiles[17 * 38 + 19] = 60;
        var surface = StartSettlement(1, slot, tiles, []);

        surface.StartTransact();
        surface.EnterTradeKey('b');
        var spell = surface.TradePrompt!.Offers[0];
        Assert.Equal((5, 0), (spell.Price, spell.ExperienceCost));
        surface.EnterTradeKey('b');

        Assert.Equal(Ultima1TradeOutcome.Purchased, surface.LastTradeResult!.Outcome);
        Assert.Equal(95, surface.Coin);
        Assert.Equal(0, surface.Experience);
        Assert.Equal(1, surface.Character.GetSpellQuantity(1));
    }

    [Theory]
    [InlineData(50, 10, 0, true)]
    [InlineData(100, 9, 3, false)]
    [InlineData(49, 20, 3, false)]
    [InlineData(100, 20, 255, true)]
    public void KillPurchaseChecksBothBalancesBeforeSpending(ushort coin, ushort experience, ushort quantity,
        bool purchased)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x12, 2);
        SetWord(slot, 0x20, 40);
        SetWord(slot, 0x24, coin);
        SetWord(slot, 0x26, experience);
        SetWord(slot, 0x94, quantity);
        var tiles = OpenSettlement();
        tiles[17 * 38 + 19] = 60;
        var surface = StartSettlement(2, slot, tiles, []);

        surface.StartTransact();
        surface.EnterTradeKey('b');
        var kill = Assert.Single(surface.TradePrompt!.Offers, offer => offer.Key == 'k');
        Assert.Equal((50, 10), (kill.Price, kill.ExperienceCost));
        Assert.DoesNotContain(surface.TradePrompt.Offers, offer => offer.Key != 'k' && offer.ExperienceCost != 0);
        surface.EnterTradeKey('K');

        Assert.Equal(purchased ? Ultima1TradeOutcome.Purchased : Ultima1TradeOutcome.CannotAfford,
            surface.LastTradeResult!.Outcome);
        Assert.Null(surface.TradePrompt);
        Assert.Equal(2u, surface.Turns);
        var saved = surface.CaptureCharacter();
        Assert.Equal(purchased ? coin - 50 : coin, saved.Coin);
        Assert.Equal(purchased ? experience - 10 : experience, saved.Experience);
        Assert.Equal(purchased ? Math.Min(quantity + 1, 255) : quantity, saved.GetSpellQuantity(10));
    }

    [Theory]
    [InlineData("X", 47, 40, 47, 40, Ultima1CastleAudienceOutcome.Cancelled)]
    [InlineData("P0\r", 47, 40, 47, 40, Ultima1CastleAudienceOutcome.Cancelled)]
    [InlineData("p01\r", 47, 40, 46, 41, Ultima1CastleAudienceOutcome.Healed)]
    [InlineData("P47\r", 47, 40, 0, 110, Ultima1CastleAudienceOutcome.Healed)]
    [InlineData("P498\b\u00017\r", 47, 40, 0, 110, Ultima1CastleAudienceOutcome.Healed)]
    [InlineData("P48\r", 47, 40, 47, 40, Ultima1CastleAudienceOutcome.CannotAfford)]
    [InlineData("P9999", 9999, 40, 0, 9999, Ultima1CastleAudienceOutcome.Healed)]
    public void CastlePaymentMatchesRetailAmountsAndSpendsOneLocalTurn(string keys, ushort coin, ushort hp,
        ushort expectedCoin, ushort expectedHp, Ultima1CastleAudienceOutcome outcome)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x16, hp);
        SetWord(slot, 0x24, coin);
        SetWord(slot, 0x38, 1);
        var surface = StartSettlement(33, slot, ThroneSettlement(), []);
        var food = surface.Food;

        surface.TakeAction(Ultima1OutdoorCommand.Transact);
        Assert.Equal(Ultima1CastleAudienceStage.Offer, surface.CastleAudiencePrompt!.Stage);
        for (var i = 0; i < 1500; i++)
            Assert.False(surface.PollIdle());
        Assert.Throws<InvalidOperationException>(() => surface.TakeAction(OverworldAction.West));
        foreach (var key in keys)
            surface.EnterCastleAudienceKey(key);

        var result = surface.LastCastleAudienceResult!;
        Assert.Null(surface.CastleAudiencePrompt);
        Assert.Equal(outcome, result.Outcome);
        Assert.Equal(outcome == Ultima1CastleAudienceOutcome.CannotAfford, result.PlayRejectionSound);
        var saved = surface.CaptureCharacter();
        Assert.Equal((expectedCoin, expectedHp, food, 2u), (saved.Coin, saved.HitPoints, saved.Food, saved.SurfaceTurns));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void CastleServiceSetsOnlyItsRosterFlagAndWaitsForAcknowledgement(int castle)
    {
        var surface = StartSettlement(32 + castle, MakeSlot(), ThroneSettlement(), []);

        surface.StartTransact();
        surface.EnterCastleAudienceKey('S');
        Assert.Equal(Ultima1CastleAudienceStage.Continue, surface.CastleAudiencePrompt!.Stage);
        surface.EnterCastleAudienceKey('x');
        Assert.Equal(1u, surface.Turns);
        for (var i = 1; i <= 8; i++)
            Assert.Equal(i == castle ? -1 : 0, surface.CaptureCharacter().CastleQuest(i));
        surface.EnterCastleAudienceKey(' ');
        Assert.Equal(Ultima1CastleAudienceOutcome.QuestAssigned, surface.LastCastleAudienceResult!.Outcome);
        Assert.Equal(2u, surface.Turns);

        surface.StartTransact();
        surface.EnterCastleAudienceKey('s');
        Assert.Equal(Ultima1CastleAudienceOutcome.QuestActive, surface.LastCastleAudienceResult!.Outcome);
        Assert.Equal(-1, surface.Character.CastleQuest(castle));
        Assert.Equal(3u, surface.Turns);
    }

    [Theory]
    [InlineData(1, 98, 99)]
    [InlineData(3, 99, 99)]
    [InlineData(5, 100, 101)]
    [InlineData(7, 108, 107)]
    public void CompletedSignpostQuestTakesPriorityAndUsesDosStrengthArithmetic(int castle, ushort strength,
        ushort expected)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x18, strength);
        SetWord(slot, 0x3a + 2 * castle, 1);
        var surface = StartSettlement(32 + castle, slot, ThroneSettlement(), []);

        surface.StartTransact();
        Assert.Equal(Ultima1CastleAudienceStage.Continue, surface.CastleAudiencePrompt!.Stage);
        Assert.Equal(expected, surface.Character.Strength);
        Assert.Equal(0, surface.Character.CastleQuest(castle));
        Assert.Equal(1u, surface.Turns);
        surface.EnterCastleAudienceKey('\r');
        Assert.Equal(Ultima1CastleAudienceOutcome.QuestRewarded, surface.LastCastleAudienceResult!.Outcome);
        Assert.Equal(2u, surface.Turns);
    }

    [Theory]
    [InlineData(2, 32, 27, 0, 0)]
    [InlineData(4, 114, 29, 1, 1)]
    [InlineData(6, 30, 126, 2, 0)]
    [InlineData(8, 135, 105, 3, 0)]
    [InlineData(8, 135, 105, 3, 1)]
    public void CompletedDungeonQuestIncrementsTheExteriorQuadrantGem(int castle, byte x, byte y, int gem,
        ushort existingGems)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x3a + 2 * castle, 1);
        for (var i = 0; i < 4; i++)
            SetWord(slot, 0x4c + 2 * i, existingGems);
        var surface = StartSettlement(32 + castle, slot, ThroneSettlement(), [], exterior: (x, y));

        surface.StartTransact();
        surface.EnterCastleAudienceKey(' ');
        Assert.Equal(Ultima1CastleAudienceOutcome.QuestRewarded, surface.LastCastleAudienceResult!.Outcome);
        Assert.Equal(0, surface.Character.CastleQuest(castle));
        for (var i = 0; i < 4; i++)
            Assert.Equal(existingGems + (i == gem ? 1 : 0), surface.CaptureCharacter().GetGemQuantity(i));
        Assert.Equal(gem == 3 ? 9 : 0, surface.CurrentSettlement!.CachePermissions);
    }

    [Fact]
    public void CastleChecksTheThroneAndAlertBeforeRedeemingAQuest()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x18, 40);
        SetWord(slot, 0x1a, 100);
        SetWord(slot, 0x2a, 1);
        SetWord(slot, 0x3c, 1);
        var tiles = OpenSettlement();
        tiles[9 * 38 + 1] = 62;
        var surface = StartSettlement(33, slot, tiles, [new(20, 2, 9, 1)]);

        surface.StartTransact();
        Assert.Equal(Ultima1CastleAudienceOutcome.NoThrone, surface.LastCastleAudienceResult!.Outcome);
        Assert.Equal(1, surface.Character.CastleQuest(1));
        surface.TakeAction(OverworldAction.East);
        Assert.Equal(Ultima1AttackOutcome.Killed, surface.Attack(OverworldAction.East).Outcome);
        surface.StartTransact();
        Assert.Equal(Ultima1CastleAudienceOutcome.GuardsAlerted, surface.LastCastleAudienceResult!.Outcome);
        Assert.Equal(1, surface.Character.CastleQuest(1));
        Assert.Equal(40, surface.Character.Strength);
        Assert.Equal(5u, surface.Turns);
    }

    [Fact]
    public void TownGetRefusesAndAdvancesTheLocalTurn()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x38, 1);
        var tiles = OpenSettlement();
        tiles[17 * 38 + 19] = 55;
        var surface = StartSettlement(1, slot, tiles, []);
        var food = surface.Food;

        Assert.True(surface.TakeAction(Ultima1OutdoorCommand.Get).PlayRejectionSound);
        Assert.Equal(2u, surface.Turns);
        Assert.Equal(food, surface.Food);
        Assert.All(Enumerable.Range(1, 5), i => Assert.Equal(0, surface.Character.GetArmourQuantity(i)));
    }

    [Theory]
    [InlineData(0, 0, 55)]
    [InlineData(0, -1, 55)]
    [InlineData(1, 0, 57)]
    [InlineData(0, 1, 59)]
    [InlineData(-1, 0, 59)]
    [InlineData(1, 1, 0)]
    public void CastleGetUsesTheCurrentTileOrCardinalNeighborAndSpendsOnePermission(int dx, int dy, byte reward)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x3a + 2 * 8, 1);
        var tiles = ThroneSettlement();
        var marker = reward == 0 ? (byte)55 : reward;
        var cachePosition = (X: 2 + dx, Y: 9 + dy);
        tiles[cachePosition.Y * 38 + cachePosition.X] = marker;
        if (dx == 0 && dy == 0)
            tiles[8 * 38 + 2] = 59;
        var surface = StartSettlement(40, slot, tiles, [], exterior: (135, 105));
        surface.StartTransact();
        surface.EnterCastleAudienceKey(' ');
        surface.TakeAction(OverworldAction.East);
        surface.TakeAction(OverworldAction.East);
        var foodBefore = surface.Food;
        var turnsBefore = surface.Turns;

        var response = surface.TakeAction(Ultima1OutdoorCommand.Get);

        var state = surface.CurrentSettlement!;
        Assert.False(response.PlayRejectionSound);
        Assert.Equal(reward == 0 ? 9 : 8, state.CachePermissions);
        Assert.Equal(turnsBefore + 1, surface.Turns);
        Assert.Equal((2, 9), state.Position);
        Assert.True(state.Layout.TryGetTerrain(cachePosition, out var remainingMarker));
        Assert.Equal(marker, remainingMarker);
        Assert.Equal(reward == 55 ? 1 : 0, Enumerable.Range(1, 5).Sum(i => surface.Character.GetArmourQuantity(i)));
        Assert.Equal(reward == 59 ? 1 : 0, Enumerable.Range(1, 15).Sum(i => surface.Character.GetWeaponQuantity(i)));
        if (reward == 57)
            Assert.InRange(surface.Food - foodBefore, 2, 31);
        else
            Assert.Equal(foodBefore, surface.Food);
    }

    [Fact]
    public void CastleGetSpendsPermissionsEvenWhenFoodIsCappedAndRefusesWhenExhausted()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x28, 9999);
        SetWord(slot, 0x38, 1);
        SetWord(slot, 0x3a + 2 * 8, 1);
        var tiles = ThroneSettlement();
        tiles[9 * 38 + 1] = 57;
        var surface = StartSettlement(40, slot, tiles, [], exterior: (135, 105));
        Assert.True(surface.TakeAction(Ultima1OutdoorCommand.Get).PlayRejectionSound);
        surface.StartTransact();
        surface.EnterCastleAudienceKey(' ');

        for (var remaining = 8; remaining >= 0; remaining--)
        {
            Assert.False(surface.TakeAction(Ultima1OutdoorCommand.Get).PlayRejectionSound);
            Assert.Equal(remaining, surface.CurrentSettlement!.CachePermissions);
        }

        Assert.True(surface.TakeAction(Ultima1OutdoorCommand.Get).PlayRejectionSound);
        Assert.Equal(0, surface.CurrentSettlement!.CachePermissions);
        Assert.Equal(9999, surface.Food);
        Assert.Equal(13u, surface.Turns);
    }

    private static byte[] ThroneSettlement()
    {
        var tiles = OpenSettlement();
        tiles[9 * 38] = 62;
        return tiles;
    }

    private static Ultima1Session StartSettlement(int landmark, byte[] slot, byte[] tiles,
        Ultima1SettlementActor[] actors, ushort seed = 49152, OverworldMap<byte>? ground = null,
        (byte X, byte Y)? exterior = null)
    {
        var data = new byte[0x3718];
        var (x, y) = exterior ?? (10, 7);
        PutLandmark(data, landmark, x, y, "Market");
        Encoding.ASCII.GetBytes("Town of ", data.AsSpan(0x0c6b));
        Encoding.ASCII.GetBytes("Quit: ", data.AsSpan(0x0d44));
        Encoding.ASCII.GetBytes("go outside", data.AsSpan(0x0d4c));
        Encoding.ASCII.GetBytes("No selection", data.AsSpan(0x26be));
        var layout = landmark >= 33 ? (landmark - 1) % 2 : 2 + (landmark - 1) % 8;
        for (var i = 0; i < 15; i++)
        {
            var actor = i < actors.Length ? actors[i] : new(-1, 0, 0, 0);
            var offset = 0x31dc + (layout * 15 + i) * 8;
            SetWord(data, offset, unchecked((ushort)actor.Frame));
            SetWord(data, offset + 2, (ushort)actor.X);
            SetWord(data, offset + 4, (ushort)actor.Y);
            SetWord(data, offset + 6, actor.HitPoints);
        }
        SetWord(slot, 0x34, x);
        SetWord(slot, 0x36, y);
        SetWord(slot, 0xb8, x);
        SetWord(slot, 0xba, y);
        SetWord(slot, 0x32, unchecked((ushort)(seed - Ultima1DosSave.ClockSeed(default) % 999)));
        ground ??= exterior is null
            ? new(15, 10, Enumerable.Repeat((byte)1, 150).ToArray())
            : new(168, 156, Enumerable.Repeat((byte)1, 168 * 156).ToArray());
        var surface = new Ultima1Session(ground,
            ReadSlot(slot), _ => { },
            InventoryRules() with { Locations = Ultima1DosLayout.ReadLocations(data), Text = Ultima1DosLayout.ReadText(data) },
            default, _ => (byte[])tiles.Clone());
        surface.Enter();
        return surface;
    }

    private static void PutLandmark(byte[] data, int id, byte x, byte y, string name)
    {
        var nameOffset = 0x100 + 16 * id;
        data[0x18c8 + id - 1] = x;
        data[0x191c + id - 1] = y;
        SetWord(data, 0x307c + 2 * id, (ushort)nameOffset);
        Encoding.ASCII.GetBytes(name, data.AsSpan(nameOffset));
    }

    [Theory]
    [InlineData(3, 0, Ultima1CastOutcome.Exhausted, 0)]
    [InlineData(5, 0, Ultima1CastOutcome.Exhausted, 0)]
    [InlineData(5, 2, Ultima1CastOutcome.DungeonOnly, 1)]
    public void CastChecksInventoryBeforeOutdoorAvailability(ushort spell, ushort quantity,
        Ultima1CastOutcome outcome, ushort remaining)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x2c, spell);
        SetWord(slot, 0x80 + 2 * spell, quantity);
        var surface = Start(new(4, 1, [1, 1, 1, 1]), slot, InventoryRules());

        surface.StartCast();

        Assert.Null(surface.CastPrompt);
        Assert.Equal(outcome, surface.LastCastResult!.Outcome);
        Assert.Equal(remaining, surface.CaptureCharacter().GetSpellQuantity(spell));
        Assert.Equal(1u, surface.Turns);
    }

    [Fact]
    public void CastDirectionPausesTheTurnAndRefundsOnlyAnInvalidKey()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x12, 1);
        SetWord(slot, 0x2c, 10);
        SetWord(slot, 0x94, 2);
        PutObject(slot, 1, 27, x: 1, y: 0, hits: 20);
        var surface = Start(new(4, 1, [1, 1, 1, 1]), slot, InventoryRules());

        surface.StartCast();
        Assert.Equal("Spell10", surface.CastPrompt!.SpellName);
        Assert.Equal(1, surface.Character.GetSpellQuantity(10));
        Assert.Throws<InvalidOperationException>(() => surface.TrySaveAndQuit());
        for (var poll = 0; poll < 1499; poll++)
            Assert.False(surface.PollIdle());
        Assert.Equal(0u, surface.Turns);
        Assert.Equal(Ultima1CastOutcome.InvalidDirection, surface.ChooseCastDirection(null).Outcome);
        Assert.Equal(2, surface.CaptureCharacter().GetSpellQuantity(10));

        surface.StartCast();
        for (var poll = 0; poll < 1499; poll++)
            Assert.False(surface.PollIdle());
        Assert.True(surface.PollIdle());
        Assert.Equal(new Ultima1AttackResult(Ultima1AttackOutcome.Killed, 27, 9999),
            surface.LastCastResult!.Projectile);
        Assert.Single(surface.CaptureCharacter().ReadSurfaceObjects());
        Assert.Equal(1, surface.CaptureCharacter().GetSpellQuantity(10));
        Assert.Equal(2u, surface.Turns);
    }

    [Theory]
    [InlineData(1, 0, 0, Ultima1CastOutcome.Projectile, 34)]
    [InlineData(1, 0, 8, Ultima1CastOutcome.Projectile, 51)]
    [InlineData(1, 0, 9, Ultima1CastOutcome.Projectile, 68)]
    [InlineData(1, 0, 10, Ultima1CastOutcome.Projectile, 102)]
    [InlineData(1, 0, 11, Ultima1CastOutcome.Projectile, 102)]
    [InlineData(0, 7, 11, Ultima1CastOutcome.Failed, 0)]
    [InlineData(0, 8, 11, Ultima1CastOutcome.Projectile, 102)]
    public void MagicMissileRollsDamageBeforeTheNonClericCastingCheck(ushort characterClass, ushort wisdom,
        ushort weapon, Ultima1CastOutcome outcome, int damage)
    {
        var slot = MakeSlot();
        SetWord(slot, 0x12, characterClass);
        SetWord(slot, 0x20, wisdom);
        SetWord(slot, 0x22, 34);
        SetWord(slot, 0x2a, weapon);
        SetWord(slot, 0x2c, 3);
        SetWord(slot, 0x32, 109); // The midnight clock adds 491, giving a damage roll of 34 and a cast roll of 57.
        SetWord(slot, 0x86, 1);
        PutObject(slot, 1, 27, x: 4, y: 0, hits: 180);
        var surface = Start(new(6, 1, [1, 1, 1, 1, 1, 1]), slot, InventoryRules());

        surface.StartCast();
        var result = surface.ChooseCastDirection(OverworldAction.East);

        Assert.Equal(outcome, result.Outcome);
        Assert.Equal(damage, result.Projectile?.Damage ?? 0);
        Assert.Equal(180 - damage, surface.CaptureCharacter().ReadSurfaceObjects()[1].HitPoints);
        Assert.Equal(0, surface.CaptureCharacter().GetSpellQuantity(3));
        Assert.Equal(1u, surface.Turns);
    }

    [Fact]
    public void PrayerRestoresHitPointsBeforeFoodAndSpendsNoCharges()
    {
        var slot = MakeSlot();
        SetWord(slot, 0x80, ushort.MaxValue);
        var surface = Start(new(4, 1, [1, 1, 1, 1]), slot, InventoryRules());

        surface.StartCast();
        Assert.Equal(Ultima1CastOutcome.RestoredHitPoints, surface.LastCastResult!.Outcome);
        Assert.Equal((15, 8), ((int)surface.Character.HitPoints, (int)surface.Food));

        surface.StartCast();
        Assert.Equal(Ultima1CastOutcome.RestoredFood, surface.LastCastResult!.Outcome);
        Assert.Equal((2u, 14, ushort.MaxValue),
            (surface.Turns, (int)surface.Food, surface.CaptureCharacter().GetSpellQuantity(0)));
    }

    [Fact]
    public void PrayerRemovesTheFirstHostileInItsOwnAttackRangeWithoutRewards()
    {
        var slot = MakeSlot();
        SetPosition(slot, 4, 4);
        SetWord(slot, 0x16, 30);
        SetWord(slot, 0x28, 30);
        SetWord(slot, 0x32, unchecked((ushort)(100 - 491)));
        PutObject(slot, 1, 27, 6, 4, 80);
        PutObject(slot, 2, 31, 7, 7, 80);
        PutObject(slot, 3, 29, 4, 5, 80);
        var tiles = Enumerable.Repeat((byte)1, 81).ToArray();
        tiles[5 * 9 + 5] = 3;
        var surface = Start(new(9, 9, tiles), slot, InventoryRules());

        surface.StartCast();

        Assert.Equal(Ultima1CastOutcome.RemovedMonster, surface.LastCastResult!.Outcome);
        Assert.Equal(31, surface.LastCastResult.RemovedObjectFrame);
        Assert.Equal(new ushort[] { 10, 27, 29 }, surface.CaptureCharacter().ReadSurfaceObjects().Select(item => item.Frame));
        Assert.Equal((0, 0, 1u), ((int)surface.Coin, (int)surface.Experience, surface.Turns));
    }

    private static Ultima1Rules InventoryRules()
    {
        var data = new byte[0x3a23];
        var nameOffset = 0x2a00;
        foreach (var (table, count, label) in new[]
        {
            (0x277e, 16, "Weapon"), (0x283c, 4, "Race"), (0x2860, 4, "Class"), (0x28aa, 7, "Attribute"),
            (0x2910, 11, "Spell"), (0x2968, 6, "Armour"), (0x29ae, 8, "Transport"), (0x29e4, 4, "Gem")
        })
        {
            for (var index = 0; index < count; index++)
            {
                SetWord(data, table + 2 * index, (ushort)nameOffset);
                PutText(nameOffset, label + index);
                nameOffset += 16;
            }
        }
        PutText(0x235, "?");
        PutText(0x423, "Discard?");
        PutText(0xc25, "Take");
        PutText(0xc2f, "Warp?");
        PutText(0xcdc, "Ladder");
        PutText(0xd05, "Audio ");
        PutText(0xd0c, "up");
        PutText(0xd0f, "out");
        PutText(0xd13, "Unseal");
        PutText(0xda0, "Pilfer");
        PutText(0x162d, "Trade?");
        PutText(0x1637, "Perspective?");
        PutText(0x16a4, "Release");
        PutText(0x16c6, "Pardon?");
        PutText(0x26be, "No selection");
        PutText(0x3962, "More");
        PutText(0x397b, "Player ");
        PutText(0x3984, "Level ");
        PutText(0x3994, " Female ");
        PutText(0x399d, "Copper");
        PutText(0x39ab, "Silver");
        PutText(0x39b9, "Gold");
        PutText(0x39c7, "Kills");
        PutText(0x39fa, " falls");
        PutText(0x3a0a, "Returning");
        var text = Ultima1DosLayout.ReadText(data);
        return NoSpawns with { Inventory = new Ultima1InventoryRules(text), Text = text };

        void PutText(int offset, string value) => Encoding.ASCII.GetBytes(value, data.AsSpan(offset));
    }

    private static Ultima1Session Start(OverworldMap<byte> map, byte[] slot, Ultima1Rules? rules = null) =>
        new(map, ReadSlot(slot), _ => { }, rules ?? NoSpawns, default);

    private static void SetPosition(byte[] slot, ushort x, ushort y)
    {
        SetWord(slot, 0x34, x);
        SetWord(slot, 0x36, y);
        PutObject(slot, 0, 10, x, y, hits: 0);
    }

    private static void PutObject(byte[] slot, ushort index, ushort frame, ushort x, ushort y, ushort hits)
    {
        SetWord(slot, 0xaa, index);
        var offset = 0xb4 + 16 * index;
        SetWord(slot, offset, frame);
        SetWord(slot, offset + 4, x);
        SetWord(slot, offset + 6, y);
        SetWord(slot, offset + 8, hits);
    }

    private static void SetWord(byte[] slot, int offset, ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(slot.AsSpan(offset), value);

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
