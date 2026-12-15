namespace OpenSosaria.Core;

internal sealed partial class Ultima2Surface
{
    private const int VillageDisplayCode = 0x0A;
    private const int TownDisplayCode = 0x0C;
    private const int TowerDisplayCode = 0x0E;
    private const int CastleDisplayCode = 0x10;
    private const int DungeonDisplayCode = 0x12;
    private const int SignDisplayCode = 0x14;
    private const int SettlementEntryX = 31;
    private const int SettlementEntryY = 62;
    private const byte PursuingActor = 1;
    private const byte ApproachingActor = 2;
    private const byte FirstWanderingActor = 3;
    private const byte FirstDialogueActor = 128;
    private const int WanderMargin = 4;
    private const byte MinaxTile = 0x40;
    private const int MinaxRange = 4;
    private const int MinaxDamage = 100;

    private Ultima2SurfaceMap? settlement;
    private (int X, int Y) entrySquare;

    private Ultima2SurfaceResult Enter(byte centerTile)
    {
        if (Area != Ultima2EarthArea.Surface)
            return Ultima2SurfaceResult.Blocked;

        var terrain = DisplayCode(centerTile);
        var destination = terrain switch
        {
            VillageDisplayCode => Ultima2EarthArea.Village,
            TownDisplayCode => Ultima2EarthArea.Town,
            CastleDisplayCode => Ultima2EarthArea.Castle,
            TowerDisplayCode or DungeonDisplayCode => throw new NotSupportedException(
                "Headless Earth play currently supports settlement entrances."),
            _ => Ultima2EarthArea.Surface
        };
        if (destination == Ultima2EarthArea.Surface)
            return terrain == SignDisplayCode ? Ultima2SurfaceResult.ReadSign : Ultima2SurfaceResult.Blocked;

        settlement = loadMap(World, destination);
        entrySquare = (X, Y);
        Area = destination;
        (X, Y) = (SettlementEntryX, SettlementEntryY);
        return Ultima2SurfaceResult.Entered;
    }

    private Ultima2SurfaceResult LeaveSettlement()
    {
        settlement = null;
        Area = Ultima2EarthArea.Surface;
        (X, Y) = entrySquare;
        return Ultima2SurfaceResult.Left;
    }

    private Ultima2SurfaceResult ResolveTransact(int dx, int dy)
    {
        var x = X + dx;
        var y = Y + dy;
        var actors = Map.Actors;
        var slot = Array.FindLastIndex(actors, actor => actor.Tile != 0 && actor.X == x && actor.Y == y);
        // The DOS settlement lookup reserves slot zero as the no-target sentinel.
        if (slot <= 0 && MerchantAtCounter(dx, dy) is { } merchant)
            return BeginMerchant(merchant);

        LastDialogue = slot > 0 ? actors[slot].Dialogue : null;

        return LastDialogue is null ? Ultima2SurfaceResult.NoResponse : Ultima2SurfaceResult.Dialogue;
    }

    private int UpdateSettlementActors(bool forest)
    {
        var damage = 0;
        for (var slot = Map.Actors.Length - 1; slot >= 0 && !IsDead; slot--)
        {
            var actor = Map.Actors[slot];
            if (actor.Tile == 0)
                continue;

            switch (actor.Selector)
            {
                case PursuingActor:
                    damage = Pursue(slot, actor, damage, forest);
                    break;
                case ApproachingActor:
                    var (dx, dy) = StepToward(actor);
                    MoveActor(slot, actor, dx, dy);
                    break;
                case >= FirstWanderingActor and < FirstDialogueActor:
                    Wander(slot, actor);
                    break;
            }

            actor = Map.Actors[slot];
            if (actor.Tile == MinaxTile && Math.Abs(X - actor.X) < MinaxRange && Math.Abs(Y - actor.Y) < MinaxRange)
                Damage(MinaxDamage);
        }
        return damage;
    }

    private void Wander(int slot, Ultima2SurfaceActor actor)
    {
        if (random() < 64)
            actor = actor with
            {
                DeltaX = unchecked((byte)Math.Sign((sbyte)random())),
                DeltaY = unchecked((byte)Math.Sign((sbyte)random()))
            };

        var x = Wrap(actor.X + actor.DeltaX);
        var y = Wrap(actor.Y + actor.DeltaY);
        if (x is >= WanderMargin and < Ultima2SurfaceMap.Width - WanderMargin && x != X &&
            y is >= WanderMargin and < Ultima2SurfaceMap.Width - WanderMargin && y != Y &&
            Map.Cell(x, y) is GrassTile or PitTile)
            actor = RelocateActor(actor, x, y);

        Map.Actors[slot] = actor;
    }
}
