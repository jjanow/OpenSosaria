using OpenSosaria.Core;

namespace OpenSosaria.Data;

public enum Ultima1AttackOutcome
{
    UnavailableWeapon,
    InvalidDirection,
    NoTarget,
    Missed,
    Hit,
    Killed
}

public readonly record struct Ultima1AttackResult(Ultima1AttackOutcome Outcome, ushort Frame = 0, int Damage = 0);

public readonly record struct Ultima1HostileAttack(Ultima1DosSurfaceObject Attacker, bool ReachedPlayer);

public enum Ultima1BoardOutcome
{
    AlreadyMounted,
    NoTransport,
    Boarded,
    MissingGems,
    SpaceTransferRequired,
    TimeTravelTransferRequired
}

public enum Ultima1ExitTransportOutcome
{
    OnFoot,
    CannotExitHere,
    Exited
}

/// <summary>Headless outdoor turns and slot saving over the imported DOS ground grid.</summary>
public sealed class Ultima1SurfaceSession
{
    private const int ViewportWidth = 19;
    private const int ViewportHeight = 9;
    private const int IdlePollLimit = 1500;

    private readonly OverworldSession<byte, SurfaceTravel> session;
    private readonly Action<Ultima1DosSave> writeSlot;
    private readonly Ultima1SurfaceObjects objects;
    private readonly Ultima1SurfaceRules rules;
    private readonly Ultima1SurfaceRandom random;
    private readonly List<Ultima1HostileAttack> hostileAttacks = [];
    private int hostileCount;
    private int idlePolls;

    internal Ultima1SurfaceSession(OverworldMap<byte> map, Ultima1DosSave character, Action<Ultima1DosSave> writeSlot,
        Ultima1SurfaceRules rules, DateTimeOffset localTime)
    {
        if (character.TransportIndex >= rules.FoodIntervals.Length ||
            character.TransportIndex >= rules.PursuitThresholds.Length)
            throw new InvalidDataException("The surface transport index has no outdoor rules.");

        Character = character;
        this.writeSlot = writeSlot;
        this.rules = rules;
        objects = character.LoadSurfaceObjects();
        for (var i = 0; i < objects.Count; i++)
        {
            if ((short)objects[i].Frame >= 19)
                hostileCount++;
        }

        random = new(unchecked((ushort)(character.Seed + Ultima1DosSave.ClockSeed(localTime) % 999)));
        Coin = character.Coin;
        Experience = character.Experience;
        LastHostileAttacks = hostileAttacks.AsReadOnly();
        session = new(map,
            new((character.SurfaceX, character.SurfaceY), character.SurfaceTurns,
                new(character.Food, 1, character.TransportIndex)),
            (state, _, _) => AdvanceTurn(state),
            (destination, travel) => ResolveMove(destination, travel.TransportIndex),
            blockedMovementAdvancesTurn: true);
    }

    public Ultima1DosSave Character { get; }
    public OverworldMap<byte> Map => session.Map;
    public (int X, int Y) Position => session.State.Position;
    public uint Turns => unchecked((uint)session.State.Turns);
    public ushort Food => session.State.Player.Food;
    public ushort TransportIndex => session.State.Player.TransportIndex;
    public ushort Coin { get; private set; }
    public ushort Experience { get; private set; }
    public bool IsAlive => unchecked((short)Character.HitPoints) > 0 && unchecked((short)Food) > 0;
    public IReadOnlyList<Ultima1HostileAttack> LastHostileAttacks { get; }
    public bool HasQuit { get; private set; }
    public Exception? SaveError { get; private set; }

    public bool TryGetGroundFrame((int X, int Y) position, out byte frame)
    {
        if (!Map.TryGetTerrain(position, out var ground))
        {
            frame = 0;
            return false;
        }

        frame = (byte)(ground switch
        {
            <= 4 => ground,
            7 => 9,
            _ => ground + 1
        });
        return true;
    }

    /// <summary>Looks up the first object frame at a map cell, falling back to its ground frame.</summary>
    public bool TryGetSurfaceFrame((int X, int Y) position, out ushort frame)
    {
        if (!TryGetGroundFrame(position, out _))
        {
            frame = 0;
            return false;
        }

        frame = SurfaceFrame(position, firstSlot: 0);
        return true;
    }

    /// <summary>Copies the visible frames into a northwest-origin grid centered on the player.</summary>
    public OverworldMap<ushort> CaptureViewport()
    {
        Span<ushort> frames = stackalloc ushort[ViewportWidth * ViewportHeight];
        var (x, y) = Position;
        for (var row = 0; row < ViewportHeight; row++)
        {
            for (var column = 0; column < ViewportWidth; column++)
            {
                var cell = Wrap((x + column - ViewportWidth / 2, y + row - ViewportHeight / 2));
                frames[row * ViewportWidth + column] = SurfaceFrame(cell, firstSlot: 0);
            }
        }
        return new(ViewportWidth, ViewportHeight, frames);
    }

    public OverworldOutcome TakeAction(OverworldAction action)
    {
        BeginCommand();
        return session.TakeAction(action);
    }

    /// <summary>Records an empty prompt poll. Returns true when the deadline spends a turn as Pass.</summary>
    public bool PollIdle()
    {
        if (HasQuit || !IsAlive || ++idlePolls < IdlePollLimit)
            return false;

        TakeAction(OverworldAction.Wait);
        return true;
    }

    /// <summary>Attacks with the equipped weapon and spends a turn. Wait represents an expired direction
    /// prompt, and null represents an invalid direction key.</summary>
    public Ultima1AttackResult Attack(OverworldAction? direction)
    {
        BeginCommand();
        var outcome = AttackWithWeapon(direction);
        session.TakeAction(OverworldAction.Wait);
        return outcome;
    }

    /// <summary>Boards the first transport under the player and spends a turn on overworld branches.</summary>
    public Ultima1BoardOutcome Board()
    {
        BeginCommand();
        if (TransportIndex != 0)
        {
            session.TakeAction(OverworldAction.Wait);
            return Ultima1BoardOutcome.AlreadyMounted;
        }

        var index = objects.Find(Position, start: 1);
        var frame = index >= 0 ? objects[index].Frame : 0;
        var transport = frame switch
        {
            >= 11 and <= 14 => frame - 10,
            >= 15 and <= 18 => frame - 11,
            _ => 0
        };
        if (transport == 6)
            return Ultima1BoardOutcome.SpaceTransferRequired;
        if (transport == 7 && Character.HasTimeMachineGems)
            return Ultima1BoardOutcome.TimeTravelTransferRequired;

        session.TakeStationaryTurn(session.State.Player with { TransportIndex = (ushort)transport });
        return transport switch
        {
            0 => Ultima1BoardOutcome.NoTransport,
            7 => Ultima1BoardOutcome.MissingGems,
            _ => Ultima1BoardOutcome.Boarded
        };
    }

    /// <summary>Attempts to dismount the current craft and spends an overworld turn.</summary>
    public Ultima1ExitTransportOutcome ExitTransport()
    {
        BeginCommand();
        var outcome = TransportIndex == 0 ? Ultima1ExitTransportOutcome.OnFoot
            : CanExitTransport() ? Ultima1ExitTransportOutcome.Exited
            : Ultima1ExitTransportOutcome.CannotExitHere;

        var player = session.State.Player;
        if (outcome == Ultima1ExitTransportOutcome.Exited)
            player = player with { TransportIndex = 0 };
        session.TakeStationaryTurn(player);
        return outcome;
    }

    /// <summary>Writes the current turn's state and quits when the write succeeds.</summary>
    public bool TrySaveAndQuit()
    {
        BeginCommand();
        try
        {
            writeSlot(Character.WithSurfaceProgress(Position, Turns, Food, Coin, Experience, TransportIndex, objects));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SaveError = exception;
            return false;
        }

        SaveError = null;
        HasQuit = true;
        return true;
    }

    private ((int X, int Y) Position, OverworldOutcome? Blocked) ResolveMove(
        (int X, int Y) destination, ushort transportIndex)
    {
        var probe = Wrap(destination);
        var frame = SurfaceFrame(probe, firstSlot: 1);
        if (IsHostile(frame))
            return (Position, OverworldOutcome.Occupied);
        var canEnter = transportIndex switch
        {
            <= 2 => frame is not (0 or 3),
            3 or 4 => frame == 0,
            5 => frame is not (2 or 3),
            _ => false
        };
        if (!canEnter)
            return (Position, OverworldOutcome.ImpassableTerrain);

        if (destination.X != probe.X && Map.Width == 168 && Map.Height == 156)
            probe.Y += probe.Y >= 77 ? -77 : 77;
        return (probe, null);
    }

    private SurfaceTravel AdvanceTurn(OverworldState<SurfaceTravel> state)
    {
        var position = state.Position;
        var transportIndex = state.Player.TransportIndex;
        if (transportIndex != TransportIndex)
            UpdateTransportObjects(transportIndex);

        if (position != Position)
        {
            objects[0] = objects[0] with { X = (ushort)position.X, Y = (ushort)position.Y };
            var oldContinent = Continent(Position);
            if (oldContinent != Continent(position))
                RemoveHostiles(oldContinent);
        }

        if (hostileCount <= 10)
            TrySpawn(position);

        Span<int> attackers = stackalloc int[Ultima1SurfaceObjects.Capacity];
        var count = 0;
        for (var i = 1; i < objects.Count; i++)
        {
            var monster = objects[i];
            if (!IsHostile(monster.Frame))
                continue;

            var distance = Math.Max(Math.Abs(position.X - monster.X), Math.Abs(position.Y - monster.Y));
            if (distance <= AttackRange(monster.Frame))
                attackers[count++] = i;
            else
                Pursue(i, position, rules.PursuitThresholds[transportIndex]);
        }

        hostileAttacks.Clear();
        while (count > 0)
            AttackPlayer(objects[attackers[--count]], position);

        return state.Player.SpendTurn(rules.FoodIntervals[transportIndex]);
    }

    private bool CanExitTransport()
    {
        if (unchecked((short)SurfaceFrame(Position, firstSlot: 1)) > 2)
            return false;

        var (x, y) = Position;
        for (var dx = -2; dx <= 2; dx++)
        {
            for (var dy = -2; dy <= 2; dy++)
            {
                if (LinearGroundFrame((x + dx, y + dy)) != 0)
                    return true;
            }
        }
        return false;
    }

    private void UpdateTransportObjects(ushort transportIndex)
    {
        var marker = objects[0];
        if (transportIndex != 0)
        {
            var index = objects.Find(Position, start: 1);
            objects[0] = marker with { Frame = objects[index].Frame };
            objects.RemoveAt(index);
            return;
        }

        var (x, y) = Position;
        var viewportFrame = unchecked((byte)SurfaceFrame(Position, firstSlot: 0));
        objects.Append(new(marker.Frame, viewportFrame, (ushort)x, (ushort)y, 0));
        objects[0] = marker with { Frame = 10, GroundFrame = marker.Frame };
    }

    private void TrySpawn((int X, int Y) player)
    {
        var level = Math.Clamp((short)Experience / 1000, 0, rules.SpawnThresholds.Length - 1);
        if (random.Roll(1, 255) >= rules.SpawnThresholds[level])
            return;

        random.Roll(1, 8); // The original draws a temporary weight before selecting the monster.
        var monster = random.Roll(0, 149) / 10;
        var frame = (ushort)(19 + 2 * monster);
        var required = (ushort)(monster < 4 ? 0 : monster < 9 ? 2 : 1);
        var hits = (ushort)(10 * rules.MonsterWeights[monster] + level + 2);
        while (true)
        {
            var x = random.Roll(10, 15);
            var y = random.Roll(5, 15);
            if ((random.Roll(1, 16) & 1) != 0)
                x = -x;
            if ((random.Roll(1, 16) & 1) != 0)
                y = -y;

            var candidate = Wrap((player.X + x, player.Y + y));
            var frameMatches = SurfaceFrame(candidate, firstSlot: 1) == required;
            var coordinatesMatch = AllowsMonster(candidate);
            if (frameMatches && coordinatesMatch)
            {
                objects.Append(new(frame, required, (ushort)candidate.X, (ushort)candidate.Y, hits));
                hostileCount++;
            }
            if (frameMatches || coordinatesMatch)
                return;
        }
    }

    private void Pursue(int index, (int X, int Y) player, ushort threshold)
    {
        var monster = objects[index];
        var dx = Math.Sign(player.X - monster.X);
        var dy = Math.Sign(player.Y - monster.Y);
        var verticalFirst = random.TryVerticalFirst();
        var first = verticalFirst ? (0, dy) : (dx, 0);
        var second = verticalFirst ? (dx, 0) : (0, dy);
        if (!TryStep(first))
            TryStep(second);

        bool TryStep((int X, int Y) step)
        {
            if (step == (0, 0))
                return false;

            if (random.Roll(1, 100) > threshold)
                return false;
            var probe = Wrap((monster.X + step.X, monster.Y + step.Y));
            var frame = SurfaceFrame(probe, firstSlot: 0);
            var canEnter = monster.Frame switch
            {
                <= 25 => frame == 0 && AllowsMonster(probe),
                31 or 35 => frame == 2 && AllowsMonster(probe),
                _ => frame is >= 4 and <= 9 || (frame is 1 or 2 && AllowsMonster(probe))
            };
            if (!canEnter)
                return false;

            TryGetGroundFrame(probe, out var ground);
            objects[index] = monster with { X = (ushort)probe.X, Y = (ushort)probe.Y, GroundFrame = ground };
            return true;
        }
    }

    private void AttackPlayer(Ultima1DosSurfaceObject monster, (int X, int Y) player)
    {
        var projectile = ((int X, int Y))(monster.X, monster.Y);
        var dx = Math.Sign(player.X - projectile.X);
        var dy = Math.Sign(player.Y - projectile.Y);
        for (var step = 0; step < AttackRange(monster.Frame); step++)
        {
            projectile = (projectile.X + dx, projectile.Y + dy);
            if (projectile == player || SurfaceFrame(projectile, firstSlot: 0) == 3)
                break;
        }

        random.Roll(1, 255);
        // [U] The IBM card and DOS use different defence attributes. Leave reached shots unresolved.
        hostileAttacks.Add(new(monster, projectile == player));
    }

    private Ultima1AttackResult AttackWithWeapon(OverworldAction? direction)
    {
        var weapon = Character.WeaponIndex;
        if (weapon >= rules.WeaponRanges.Length || rules.WeaponRanges[weapon] == 0)
            return new(Ultima1AttackOutcome.UnavailableWeapon);
        if (direction is null)
            return new(Ultima1AttackOutcome.InvalidDirection);

        var (dx, dy) = direction switch
        {
            OverworldAction.North => (0, -1),
            OverworldAction.East => (1, 0),
            OverworldAction.South => (0, 1),
            OverworldAction.West => (-1, 0),
            OverworldAction.Wait => (0, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };
        var damage = random.Roll(2, (short)Character.Strength + 8 * weapon);
        var cell = Position;
        for (var range = 0; range < rules.WeaponRanges[weapon]; range++)
        {
            cell = (cell.X + dx, cell.Y + dy);
            var frame = SurfaceFrame(cell, firstSlot: 1);
            if (frame == 3)
                break;
            if (!IsHostile(frame))
                continue;

            if (random.Roll(1, 100) > (short)Character.Agility + 50)
                return new(Ultima1AttackOutcome.Missed, frame);

            var index = objects.Find(Wrap(cell), start: 1);
            if (index < 0)
                break;

            var target = objects[index];
            var remaining = unchecked((short)(target.HitPoints - damage));
            if (remaining > 0)
            {
                objects[index] = target with { HitPoints = (ushort)remaining };
                return new(Ultima1AttackOutcome.Hit, frame, damage);
            }

            objects.RemoveAt(index);
            hostileCount--;
            var strength = rules.MonsterDamage[(frame - 19) / 2];
            Coin = (ushort)Math.Min(9999, (short)Coin + 10 + random.Roll(1, 4 * strength));
            Experience = (ushort)Math.Min(9999, (short)Experience + random.Roll(2, 5 * strength));
            return new(Ultima1AttackOutcome.Killed, frame, damage);
        }
        return new(Ultima1AttackOutcome.NoTarget);
    }

    private void RemoveHostiles(int continent)
    {
        for (var i = 1; i < objects.Count; i++)
        {
            var monster = objects[i];
            if ((short)monster.Frame < 19 || Continent((monster.X, monster.Y)) != continent)
                continue;

            objects.RemoveAt(objects.Find((monster.X, monster.Y), start: 1));
            hostileCount--;
            i--;
        }
    }

    private ushort SurfaceFrame((int X, int Y) position, int firstSlot)
    {
        var index = objects.Find(position, firstSlot);
        if (index >= 0)
            return objects[index].Frame;

        return LinearGroundFrame(position);
    }

    private byte LinearGroundFrame((int X, int Y) position)
    {
        // Projectiles and the dismount scan address the ground buffer linearly.
        var cell = (long)position.Y * Map.Width + position.X;
        if (cell >= 0 && cell < (long)Map.Width * Map.Height)
        {
            TryGetGroundFrame(((int)(cell % Map.Width), (int)(cell / Map.Width)), out var ground);
            return ground;
        }
        return 0;
    }

    private (int X, int Y) Wrap((int X, int Y) position) =>
        ((position.X % Map.Width + Map.Width) % Map.Width, (position.Y % Map.Height + Map.Height) % Map.Height);

    private static bool AllowsMonster((int X, int Y) position)
    {
        var x = position.X >= 84 ? position.X - 84 : position.X;
        var y = position.Y >= 78 ? position.Y - 78 : position.Y;
        return x is >= 9 and <= 158 && y is >= 6 and <= 149;
    }

    private static int Continent((int X, int Y) position) =>
        (position.X >= 84 ? 1 : 0) + (position.Y >= 78 ? 2 : 0);

    private static bool IsHostile(ushort frame) => frame is >= 19 and <= 47;

    private static int AttackRange(ushort frame) => frame is 23 or 25 or 31 or 47 ? 3 : 1;

    private void BeginCommand()
    {
        if (HasQuit || !IsAlive)
            throw new InvalidOperationException("The surface session has ended.");

        idlePolls = 0;
    }

    private readonly record struct SurfaceTravel(ushort Food, int FoodCounter, ushort TransportIndex)
    {
        internal SurfaceTravel SpendTurn(int foodInterval) =>
            FoodCounter >= foodInterval
                ? this with { Food = (ushort)(Food - 1), FoodCounter = 1 }
                : this with { FoodCounter = FoodCounter + 1 };
    }
}
