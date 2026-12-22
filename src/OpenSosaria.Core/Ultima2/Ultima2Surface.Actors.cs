namespace OpenSosaria.Core;

internal sealed partial class Ultima2Surface
{
    private const byte WaterTile = 0x00;
    private const byte SwampTile = 0x04;
    private const byte GrassTile = 0x08;
    private const byte ForestTile = 0x0C;
    private const byte MountainTile = 0x10;
    private const byte FirstLocationTile = 0x14;
    private const byte SeaMonsterTile = 0x2C;
    private const byte ThiefTile = 0xFC;
    private const byte FieldTile = 0x5C;
    private const byte PitTile = 0x70;
    private const byte FirstFieldBlockedActorTile = 0x78;
    private const byte LegCasterTile = 0x34;
    private const byte ArmCasterTile = 0x38;
    private const byte SleepCasterTile = 0x3C;
    private const byte MissileCasterTile = 0xF8;
    private const int Boots = 3;
    private const int Cloak = 4;
    private const int Idol = 14;
    private const int CloseRange = 3;
    private const int RetreatHitPoints = 15;
    private const int RecoverHitPoints = 16;
    private const int SurfaceDodgeRolls = 33;
    private const int AgilityPerDodge = 10;
    private const int ArmourRolls = 7;

    private static readonly (byte Ground, byte Tile, byte HitPoints)[] SpawnTypes =
    [
        (GrassTile, 0x30, 16), (GrassTile, ThiefTile, 32), (GrassTile, LegCasterTile, 64),
        (WaterTile, SeaMonsterTile, 64), (GrassTile, 0xF0, 128), (WaterTile, FrigateTile, 160),
        (GrassTile, ArmCasterTile, 192), (GrassTile, MissileCasterTile, 224), (GrassTile, SleepCasterTile, 255)
    ];

    private int UpdateActors(bool forest)
    {
        var damage = 0;
        for (var slot = Map.Actors.Length - 1; slot > 0; slot--)
        {
            var actor = Map.Actors[slot];
            if (actor.Tile != 0 && !IsNegated(actor.X, actor.Y) && (Vehicle != Ultima2Vehicle.Horse || !alternateMovementPhase ||
                actor.Tile is FrigateTile or SleepCasterTile or SeaMonsterTile))
                damage = Pursue(slot, actor, damage, forest);
        }
        return damage;
    }

    private int Pursue(int slot, Ultima2SurfaceActor actor, int damage, bool forest)
    {
        var dx = unchecked((sbyte)(X - actor.X));
        var dy = unchecked((sbyte)(Y - actor.Y));
        if (Math.Abs((int)dx) < CloseRange && Math.Abs((int)dy) < CloseRange && random() < 32)
            damage = ApplySpecialAttack(actor.Tile, damage);

        var (stepX, stepY) = StepToward(actor);
        if (actor.HitPoints < RetreatHitPoints)
            (stepX, stepY) = (-stepX, -stepY);

        if ((Wrap(actor.X + stepX), Wrap(actor.Y + stepY)) == (X, Y))
            return Attack(actor, damage, forest);

        MoveActor(slot, actor, stepX, stepY);
        return damage;
    }

    private (int X, int Y) StepToward(Ultima2SurfaceActor actor) =>
        (Math.Sign(unchecked((sbyte)((X - actor.X) * 4))), Math.Sign(unchecked((sbyte)((Y - actor.Y) * 4))));

    private int Attack(Ultima2SurfaceActor actor, int damage, bool forest)
    {
        incomingAttacks++;
        if (actor.Tile == ThiefTile && random() < 64)
        {
            var item = random() & 15;
            if (items[item] > 0)
            {
                items[item]--;
                AppendEventMessage(Ultima2EventMessage.Theft);
            }
        }
        // The PC-9801 edition tells of the theft before the attack. The DOS edition sounds its attacks later.
        report?.Invoke(Ultima2TurnEvent.ActorAttacks);
        if (DefenceRoll(SurfaceDodgeRolls) < PackedAmount(combat.PackedAgility) / AgilityPerDodge + 1 ||
            random() % ArmourRolls < Armour)
            return damage;
        report?.Invoke(Ultima2TurnEvent.PlayerHit);
        incomingHits++;

        var hit = actor.HitPoints / 4 + 1;
        return (damage + hit) * (forest ? 2 : 1) & 255;
    }

    // FM Towns draws a 15-bit integer before reducing it to the requested range.
    // Keep the DOS general random generator as the source for both defence tests.
    private int DefenceRoll(int outcomes) => ((random() << 7) | (random() >> 1)) % outcomes;

    private int ApplySpecialAttack(byte tile, int damage)
    {
        Ultima2EventMessage? spell = tile switch
        {
            LegCasterTile => Ultima2EventMessage.LegMagic,
            ArmCasterTile => Ultima2EventMessage.ArmMagic,
            SleepCasterTile => Ultima2EventMessage.SleepMagic,
            MissileCasterTile => Ultima2EventMessage.MagicMissile,
            _ => null
        };
        if (spell is { } message)
        {
            AppendEventMessage(message);
            report?.Invoke(Ultima2TurnEvent.HostileMagic);
            DosSound(Ultima2SoundCue.Cast, Ultima2EffectPicture.Inverted);
        }
        switch (tile)
        {
            case LegCasterTile:
                if (items[Boots] == 0 || random() < 64)
                    legParalysis = random() & 15;
                else
                    AppendEventMessage(Ultima2EventMessage.LegMagicAverted);
                break;
            case ArmCasterTile:
                if (items[Cloak] == 0 || random() < 64)
                    armParalysis = random() & 15;
                else
                    AppendEventMessage(Ultima2EventMessage.ArmMagicAverted);
                break;
            case SleepCasterTile:
                if (items[Idol] == 0 || random() < 64)
                    sleep = random() & 15;
                else
                    AppendEventMessage(Ultima2EventMessage.SleepMagicAverted);
                break;
            case MissileCasterTile:
                // The missile counts as two attacks that hit.
                incomingAttacks += 2;
                incomingHits += 2;
                return (damage + 64) & 255;
        }
        return damage;
    }

    private void MoveActor(int slot, Ultima2SurfaceActor actor, int dx, int dy)
    {
        if (actor.HitPoints < RecoverHitPoints)
            actor = actor with { HitPoints = (byte)(actor.HitPoints + 1) };

        var x = Wrap(actor.X + dx);
        var y = Wrap(actor.Y + dy);
        if (!CanEnterActorCell(actor.Tile, x, y))
        {
            if (dy != 0 && CanEnterActorCell(actor.Tile, actor.X, y))
                x = actor.X;
            else if (CanEnterActorCell(actor.Tile, x, actor.Y))
                y = actor.Y;
            else
            {
                Map.Actors[slot] = actor;
                return;
            }
        }
        Map.Actors[slot] = (x, y) == (X, Y) ? actor : RelocateActor(actor, x, y);
    }

    private Ultima2SurfaceActor RelocateActor(Ultima2SurfaceActor actor, int x, int y)
    {
        Map.SetCell(actor.X, actor.Y, actor.Ground);
        actor = actor with { X = (byte)x, Y = (byte)y, Ground = Map.Cell(x, y) };
        Map.SetCell(x, y, actor.Tile);
        return actor;
    }

    private bool CanEnterActorCell(byte actor, int x, int y) =>
        (Area == Ultima2EarthArea.Surface || x != 0 && y != 0) && CanEnter(actor, Map.Cell(x, y));

    private static bool CanEnter(byte actor, byte ground) => actor is SeaMonsterTile or FrigateTile
        ? ground == WaterTile
        : ground == PitTile || ground < FirstLocationTile && ground is not (WaterTile or SwampTile or MountainTile) ||
          actor < FirstFieldBlockedActorTile && ground == FieldTile;

    private void SpawnActor()
    {
        var slot = Array.FindLastIndex(Map.Actors, actor => actor.Tile == 0);
        if (slot <= 0)
            return;
        var x = random();
        if (x >= Ultima2SurfaceMap.Width - 1)
            return;

        var actor = Map.Actors[slot] with { X = x };
        var y = random();
        if (y < 128)
        {
            y = (byte)Wrap(y);
            var ground = Map.Cell(x, y);
            actor = actor with { Y = y, Ground = ground };
            var next = unchecked((byte)(SpawnCounter + 1));
            var type = next == 0 ? SpawnTypes.Length - 1 : System.Numerics.BitOperations.TrailingZeroCount((uint)next);
            var (requiredGround, tile, hitPoints) = SpawnTypes[type];
            if (ground == requiredGround)
            {
                SpawnCounter = next;
                actor = actor with { Tile = tile, HitPoints = hitPoints };
                Map.SetCell(x, y, tile);
            }
        }
        Map.Actors[slot] = actor;
    }
}
