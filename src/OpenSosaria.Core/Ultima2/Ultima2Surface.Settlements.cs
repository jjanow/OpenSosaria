using System.Globalization;

namespace OpenSosaria.Core;

internal enum Ultima2SettlementMessage
{
    NoResponse, Guard, Jester, Merchant, Fighter, Cleric, Wizard, Thief,
    TributeGreeting, TributeRequest, TributeAward, NoDoor, NoKeys, TransactPrompt
}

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
    private const int GuardSlots = 8;
    private const byte ApproachingActor = 2;
    private const byte FirstWanderingActor = 3;
    private const byte FirstDialogueActor = 128;
    private const byte RingQuestActor = FirstDialogueActor + 1;
    private const byte GuardTile = 0x60;
    private const byte JesterTile = 0x64;
    private const byte RulerTile = 0x6C;
    private const byte FighterTile = 0xF0;
    private const byte ClericTile = 0xF4;
    private const byte WizardTile = 0xF8;
    private const int TributePrice = 50;
    private const byte LockedDoorTile = 0xA0;
    private const int WanderMargin = 4;
    private const byte MinaxTile = 0x40;
    private const int MinaxRange = 4;
    private const int MinaxDamage = 100;

    private Ultima2SurfaceMap? settlement;
    private (int X, int Y) entrySquare;

    /// <summary>Whether the last Transact reply is someone's own words: an actor's text from the location's dialogue
    /// table, or the answer bought from a clue seller or barkeep.</summary>
    public bool IsActorDialogue { get; private set; }

    private Ultima2SurfaceResult Enter(byte centerTile)
    {
        LastDialogue = sharedText?.Invoke(Ultima2SharedMessage.Enter);
        if (Area != Ultima2EarthArea.Surface)
            return SharedReply(Ultima2SurfaceResult.Blocked, Ultima2SharedMessage.EnterWhat);
        if (IsMounted)
            return SharedReply(Ultima2SurfaceResult.Blocked, Ultima2SharedMessage.EnterFoot);

        var terrain = DisplayCode(centerTile);
        var destination = terrain switch
        {
            VillageDisplayCode => Ultima2EarthArea.Village,
            TownDisplayCode => Ultima2EarthArea.Town,
            CastleDisplayCode => Ultima2EarthArea.Castle,
            TowerDisplayCode => Ultima2EarthArea.Tower,
            DungeonDisplayCode => Ultima2EarthArea.Dungeon,
            _ => Ultima2EarthArea.Surface
        };
        if (destination == Ultima2EarthArea.Surface)
        {
            if (terrain != SignDisplayCode)
                return SharedReply(Ultima2SurfaceResult.Blocked, Ultima2SharedMessage.EnterWhat);
            SharedReply(Ultima2SurfaceResult.ReadSign, Ultima2SharedMessage.Sign);
            return SharedReply(Ultima2SurfaceResult.ReadSign, World switch
            {
                0 => Ultima2SharedMessage.SignLegends,
                1 => Ultima2SharedMessage.SignPrehistoric,
                2 => Ultima2SharedMessage.SignAncient,
                3 => Ultima2SharedMessage.SignPresent,
                _ => Ultima2SharedMessage.SignFuture
            });
        }
        SharedReply(Ultima2SurfaceResult.Entered, destination switch
        {
            Ultima2EarthArea.Village => Ultima2SharedMessage.EnterVillage,
            Ultima2EarthArea.Town => Ultima2SharedMessage.EnterTown,
            Ultima2EarthArea.Castle => Ultima2SharedMessage.EnterCastle,
            Ultima2EarthArea.Tower => Ultima2SharedMessage.EnterTower,
            _ => Ultima2SharedMessage.EnterDungeon
        });
        if (destination is Ultima2EarthArea.Tower or Ultima2EarthArea.Dungeon)
            return EnterInterior(destination);

        var location = LoadArea(Planet, World, destination);
        WriteEarthPlayerDisk(includeMap: true);
        settlement = location;
        entrySquare = (X, Y);
        Area = destination;
        (X, Y) = (SettlementEntryX, SettlementEntryY);
        return Ultima2SurfaceResult.Entered;
    }

    private Ultima2SurfaceResult LeaveSettlement()
    {
        if (Planet != Earth)
            maps[(Planet, World)] = PrepareSurfaceMap(LoadArea(Planet, World, Ultima2EarthArea.Surface), ParkedRocket, RocketX, RocketY);
        settlement = null;
        Area = Ultima2EarthArea.Surface;
        (X, Y) = entrySquare;
        WriteEarthPlayerDisk(includeMap: false);
        return Ultima2SurfaceResult.Left;
    }

    private Ultima2SurfaceResult ResolveTransact(int dx, int dy)
    {
        IsActorDialogue = false;
        if (Area == Ultima2EarthArea.Surface)
            return NoResponse();

        var x = X + dx;
        var y = Y + dy;
        var actors = Map.Actors;
        var slot = Array.FindLastIndex(actors, actor => actor.Tile != 0 && actor.X == x && actor.Y == y);
        // The DOS settlement lookup reserves slot zero as the no-target sentinel.
        if (slot <= 0)
            return MerchantAtCounter(dx, dy) is { } merchant ? BeginMerchant(merchant) : NoResponse();

        var actor = actors[slot];
        if (actor.Selector >= FirstDialogueActor)
        {
            var blessed = false;
            if (Planet == PlanetX && Area == Ultima2EarthArea.Castle && actor.Selector == RingQuestActor)
            {
                RingQuestFlag = 1;
                blessed = true;
            }
            if (actor.Dialogue is not { } dialogue)
                return NoResponse();
            LastDialogue = dialogue;
            if (blessed)
                report?.Invoke(Ultima2TurnEvent.Blessing);
            IsActorDialogue = true;
            return Ultima2SurfaceResult.Dialogue;
        }

        if (actor.Tile == RulerTile)
            return CollectTribute();

        Ultima2SettlementMessage? reply = actor.Tile switch
        {
            GuardTile => Ultima2SettlementMessage.Guard,
            JesterTile => Ultima2SettlementMessage.Jester,
            MerchantTile => Ultima2SettlementMessage.Merchant,
            FighterTile => Ultima2SettlementMessage.Fighter,
            ClericTile => Ultima2SettlementMessage.Cleric,
            WizardTile => Ultima2SettlementMessage.Wizard,
            ThiefTile => Ultima2SettlementMessage.Thief,
            _ => null
        };
        if (reply is not { } message)
            return NoResponse();
        LastDialogue = settlementText?.Invoke(message);
        return Ultima2SurfaceResult.Dialogue;
    }

    private Ultima2SurfaceResult NoResponse()
    {
        LastDialogue = settlementText?.Invoke(Ultima2SettlementMessage.NoResponse);
        return Ultima2SurfaceResult.NoResponse;
    }

    private Ultima2SurfaceResult ResolveUnlock(int dx, byte centerTile)
    {
        var cells = Map.Cells;
        var index = Y * Ultima2SurfaceMap.Width + unchecked((byte)(X + dx));
        if (dx == 0 || index >= cells.Length || cells[index] != LockedDoorTile)
        {
            LastDialogue = settlementText?.Invoke(Ultima2SettlementMessage.NoDoor);
            return Ultima2SurfaceResult.NoDoor;
        }
        if (Keys == 0)
        {
            LastDialogue = settlementText?.Invoke(Ultima2SettlementMessage.NoKeys);
            return Ultima2SurfaceResult.NoKeys;
        }

        Keys--;
        cells[index] = (byte)(DisplayCode(centerTile) * 2);
        return Ultima2SurfaceResult.Unlocked;
    }

    private Ultima2SurfaceResult CollectTribute()
    {
        if (settlementText is not null)
            LastDialogue = settlementText(Ultima2SettlementMessage.TributeGreeting) + playerName +
                settlementText(Ultima2SettlementMessage.TributeRequest);
        if (Trade.Gold < TributePrice)
        {
            if (merchantText is not null)
                LastDialogue += merchantText(Ultima2MerchantMessage.InsufficientGold, 0);
            DosSound(Ultima2SoundCue.Refused);
            return Ultima2SurfaceResult.Dialogue;
        }

        Trade.Gold -= TributePrice;
        var healthHundreds = PackedHealth >> 8;
        var award = healthHundreds switch
        {
            < 0x50 => 300,
            < 0x75 => 200,
            < 0x99 => 100,
            _ => 0
        };
        PackedHealth = (ushort)(PackDecimalByte(PackedAmount(healthHundreds) + award / 100) << 8 | (PackedHealth & 255));
        if (settlementText is not null)
            LastDialogue += settlementText(Ultima2SettlementMessage.TributeAward) +
                award.ToString("D4", CultureInfo.InvariantCulture);
        return Ultima2SurfaceResult.Dialogue;
    }

    private int UpdateSettlementActors(bool forest)
    {
        var damage = 0;
        for (var slot = Map.Actors.Length - 1; slot >= 0 && !IsDead; slot--)
        {
            var actor = Map.Actors[slot];
            if (actor.Tile == 0 || IsNegated(actor.X, actor.Y))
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
            {
                AppendEventMessage(Ultima2EventMessage.MinaxAttack);
                report?.Invoke(Ultima2TurnEvent.MinaxAttacks);
                DosSound(Ultima2SoundCue.Damage, Ultima2EffectPicture.HitMark);
                Damage(MinaxDamage);
            }
        }
        return damage;
    }

    private void AlertGuards(int slot)
    {
        var actors = Map.Actors;
        for (var guard = 0; guard < GuardSlots; guard++)
            actors[guard] = actors[guard] with { Selector = PursuingActor };
        if ((uint)slot < actors.Length)
            actors[slot] = actors[slot] with { Selector = PursuingActor };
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
