using static OpenSosaria.Core.Ultima1OutdoorLocations;

namespace OpenSosaria.Core;

public readonly record struct Ultima1HostileAttack(Ultima1DosSurfaceObject Attacker, bool ReachedPlayer)
{
    public int Damage { get; init; }
}

/// <summary>
/// The craft a Board command found under the player: its imported name, and whether OUT's Board calls it mounting
/// (OUT 1224: the horse and cart) rather than boarding.
/// </summary>
public readonly record struct Ultima1BoardedCraft(string Name, bool Mounted);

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

public sealed partial class Ultima1Session
{
    private const int ViewportWidth = 19;
    private const int ViewportHeight = 9;
    private const int SpawnHostileLimit = 10;
    private const int ExperiencePerLevel = 1000;
    private const int WaterMonsterCount = 4;
    private const int WoodsMonsterCount = 5;
    private const int RangedAttackRange = 3;
    private const int EdgeCrossingRowShift = Ultima1World.ContinentHeight - 1;
    private static readonly (int X, int Y) CastleEntrance = (0, 9);
    private static readonly (int X, int Y) TownEntrance = (19, 17);

    private readonly List<Ultima1HostileAttack> hostileAttacks = [];
    private int hostileCount;

    public IReadOnlyList<Ultima1HostileAttack> LastHostileAttacks { get; }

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

    /// <summary>Identifies the overworld location or searches ahead underground, then spends an area turn.</summary>
    public Ultima1SurfaceInformation InformAndSearch()
    {
        if (AreaEntry is Ultima1DungeonEntry dungeon)
            return SearchDungeon(dungeon);

        BeginAreaCommand();
        var locations = RequireLocations();
        var landmark = locations.Find(Position);
        TryGetGroundFrame(Position, out var ground);
        var description = locations.Describe(landmark, ground, Continent(Position));
        areas.TakeAction(OverworldAction.Wait);
        return new(landmark, description);
    }

    /// <summary>Applies the landmark interaction or starts the handoff to an interior area.</summary>
    public Ultima1EnterResult Enter()
    {
        BeginCommand();
        var locations = RequireLocations();
        var landmark = locations.Find(Position);
        Ultima1SignpostVisit? visit = null;
        if (landmark?.Kind == Ultima1LandmarkKind.Signpost)
        {
            var index = landmark.Id - Ultima1LandmarkId.FirstSignpost;
            var inscription = locations.ReadInscription(index);
            var reward = Character.VisitSignpost(index, locations.ReadRewardAttribute(index));
            var name = reward.Effect is Ultima1SignpostEffect.Attribute or Ultima1SignpostEffect.Weapon
                ? locations.ReadRewardName(reward.Effect, reward.RewardIndex) : null;
            Character = reward.Save;
            visit = new(inscription, reward.QuestCompleted, reward.Effect, name, reward.Amount);
        }
        else if (landmark is not null)
        {
            var entry = CreateAreaEntry(landmark, locations);
            if (entry is Ultima1SettlementEntry destination)
            {
                EnterSettlement(destination);
                return new(landmark, Area: destination);
            }
            AreaEntry = entry;
        }

        session.TakeAction(OverworldAction.Wait);
        return new(landmark, visit, AreaEntry);
    }

    /// <summary>The craft the last Board command found, or null when it found none or the module has no names.</summary>
    public Ultima1BoardedCraft? LastBoardedCraft { get; private set; }

    /// <summary>Boards the first transport under the player and spends a turn on overworld branches.</summary>
    public Ultima1BoardOutcome Board()
    {
        BeginCommand();
        LastBoardedCraft = null;
        if (TransportIndex != Ultima1Transport.OnFoot)
        {
            session.TakeAction(OverworldAction.Wait);
            return Ultima1BoardOutcome.AlreadyMounted;
        }

        var index = objects.Find(Position, start: 1);
        var transport = index >= 0 ? Ultima1SurfaceFrame.TransportOf(objects[index].Frame) : Ultima1Transport.OnFoot;
        if (transport != Ultima1Transport.OnFoot && rules.Text is { } text)
            LastBoardedCraft = new(text.ReadName(Ultima1NameList.Transports, transport),
                transport is Ultima1Transport.Horse or Ultima1Transport.Cart);
        if (transport == Ultima1Transport.Shuttle)
        {
            DepartSurface(index, transport, Ultima1Overlay.Space);
            return Ultima1BoardOutcome.SpaceTransferRequired;
        }
        if (transport == Ultima1Transport.TimeMachine && Character.HasTimeMachineGems)
        {
            DepartSurface(index, transport, Ultima1Overlay.TimeMachine);
            return Ultima1BoardOutcome.TimeTravelTransferRequired;
        }

        session.TakeStationaryTurn(session.State.Player with { TransportIndex = (ushort)transport });
        return transport switch
        {
            Ultima1Transport.OnFoot => Ultima1BoardOutcome.NoTransport,
            Ultima1Transport.TimeMachine => Ultima1BoardOutcome.MissingGems,
            _ => Ultima1BoardOutcome.Boarded
        };
    }

    /// <summary>Attempts to dismount the current craft and spends an overworld turn.</summary>
    public Ultima1ExitTransportOutcome ExitTransport()
    {
        BeginCommand();
        var outcome = TransportIndex == Ultima1Transport.OnFoot ? Ultima1ExitTransportOutcome.OnFoot
            : CanExitTransport() ? Ultima1ExitTransportOutcome.Exited
            : Ultima1ExitTransportOutcome.CannotExitHere;

        var player = session.State.Player;
        if (outcome == Ultima1ExitTransportOutcome.Exited)
            player = player with { TransportIndex = Ultima1Transport.OnFoot };
        session.TakeStationaryTurn(player);
        return outcome;
    }

    /// <summary>Fires the current vehicle's guns and spends a turn. Wait represents an expired direction
    /// prompt, and null represents an invalid direction key.</summary>
    public Ultima1AttackResult Fire(OverworldAction? direction)
    {
        BeginAreaCommand();
        Ultima1AttackResult outcome = CanAimVehicle
            ? Shoot(direction, range: 3, accuracy: 80, minimumDamage: 1,
                maximumDamage: 10 * TransportIndex, bonusDamage: 30)
            : new(Ultima1AttackOutcome.UnavailableVehicle);
        areas.TakeAction(OverworldAction.Wait);
        return outcome;
    }

    private Ultima1AreaEntry CreateAreaEntry(Ultima1Landmark landmark, Ultima1OutdoorLocations locations)
    {
        var (x, y) = Position;
        var water = 0;
        var grass = 0;
        var woods = 0;
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                switch (SurfaceFrame((x + dx, y + dy), firstSlot: 1))
                {
                    case Ultima1SurfaceFrame.Water: water++; break;
                    case Ultima1SurfaceFrame.Grass: grass++; break;
                    case Ultima1SurfaceFrame.Woods: woods++; break;
                }
            }
        }
        var nearby = new Ultima1NearbyTerrain(water, grass, woods);
        if (landmark.Kind == Ultima1LandmarkKind.Dungeon)
            return BuildDungeonFloor(landmark, nearby, (1, 1), OverworldAction.South, depth: 1);

        var castle = landmark.Kind == Ultima1LandmarkKind.Castle;
        var index = castle
            ? (landmark.Id - 1) % Ultima1LandmarkId.CastleLayoutCount
            : Ultima1LandmarkId.CastleLayoutCount + (landmark.Id - 1) % Ultima1LandmarkId.TownLayoutCount;
        var tiles = (readSettlement ?? throw new InvalidOperationException("No settlement layouts are available."))(index);
        var actors = locations.ReadActors(index);
        int? castleKey = null;
        if (castle)
        {
            const byte cellBarrier = 11;
            var row = index == 0 ? 14 : 4;
            tiles[row * SettlementWidth + 31] = tiles[row * SettlementWidth + 35] = cellBarrier;
            castleKey = Ultima1SettlementTile.FirstCastleLock + (random.Roll(1, 255) & 1);
        }
        return new Ultima1SettlementEntry(landmark, castle ? CastleEntrance : TownEntrance, nearby, index,
            new(SettlementWidth, SettlementHeight, tiles), actors, castleKey);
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
            <= Ultima1Transport.Cart => frame is not (Ultima1SurfaceFrame.Water or Ultima1SurfaceFrame.Mountains),
            Ultima1Transport.Raft or Ultima1Transport.Frigate => frame == Ultima1SurfaceFrame.Water,
            Ultima1Transport.Aircar => frame is not (Ultima1SurfaceFrame.Woods or Ultima1SurfaceFrame.Mountains),
            _ => false
        };
        if (!canEnter)
            return (Position, OverworldOutcome.ImpassableTerrain);

        if (destination.X != probe.X && Map.Width == Ultima1World.Width && Map.Height == Ultima1World.Height)
            probe.Y += probe.Y >= EdgeCrossingRowShift ? -EdgeCrossingRowShift : EdgeCrossingRowShift;
        return (probe, null);
    }

    private SurfaceTravel AdvanceTurn(OverworldState<SurfaceTravel> state)
    {
        dungeonAttacks.Clear();
        if (AreaEntry is Ultima1DungeonEntry dungeon)
        {
            hostileAttacks.Clear();
            var food = AdvanceDungeonEncounters(dungeon, state.Player.Food);
            CheckForDeath(food);
            return state.Player with { Food = food };
        }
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

        if (hostileCount <= SpawnHostileLimit)
            TrySpawn(position);

        Span<int> attackers = stackalloc int[Ultima1SurfaceObjects.Capacity];
        var count = 0;
        for (var i = 1; i < objects.Count; i++)
        {
            var monster = objects[i];
            if (!IsHostile(monster.Frame))
                continue;

            if (IsWithinAttackRange(monster, position))
                attackers[count++] = i;
            else
                Pursue(i, position, rules.PursuitThresholds[transportIndex]);
        }

        hostileAttacks.Clear();
        while (count > 0)
            AttackPlayer(objects[attackers[--count]], position);

        var travel = state.Player.SpendTurn(rules.FoodIntervals[transportIndex]);
        CheckForDeath(travel.Food);
        return travel;
    }

    private OverworldSession<byte, SurfaceTravel> CreateTravelSession(OverworldMap<byte> map,
        OverworldState<SurfaceTravel> state) =>
        new(map, state, new((turn, _, _) => AdvanceTurn(turn))
        {
            ResolveMove = (destination, travel) => ResolveMove(destination, travel.TransportIndex),
            BlockedMovementAdvancesTurn = true
        });

    private bool CanExitTransport()
    {
        if (unchecked((short)SurfaceFrame(Position, firstSlot: 1)) > Ultima1SurfaceFrame.Woods)
            return false;

        var (x, y) = Position;
        for (var dx = -2; dx <= 2; dx++)
        {
            for (var dy = -2; dy <= 2; dy++)
            {
                if (LinearGroundFrame((x + dx, y + dy)) != Ultima1SurfaceFrame.Water)
                    return true;
            }
        }
        return false;
    }

    private void UpdateTransportObjects(ushort transportIndex)
    {
        var marker = objects[0];
        if (transportIndex != Ultima1Transport.OnFoot)
        {
            var index = objects.Find(Position, start: 1);
            objects[0] = marker with { Frame = objects[index].Frame };
            objects.RemoveAt(index);
            return;
        }

        var (x, y) = Position;
        var viewportFrame = unchecked((byte)SurfaceFrame(Position, firstSlot: 0));
        objects.Append(new(marker.Frame, viewportFrame, (ushort)x, (ushort)y, 0));
        objects[0] = marker with { Frame = Ultima1SurfaceFrame.Player, GroundFrame = marker.Frame };
    }

    private void TrySpawn((int X, int Y) player)
    {
        var level = Math.Clamp((short)Experience / ExperiencePerLevel, 0, rules.SpawnThresholds.Length - 1);
        if (random.Roll(1, 255) >= rules.SpawnThresholds[level])
            return;

        random.Roll(1, 8); // The original draws a temporary weight before selecting the monster.
        var monster = random.Roll(0, 149) / 10;
        var frame = Ultima1SurfaceFrame.OfMonster(monster);
        var required = monster < WaterMonsterCount ? Ultima1SurfaceFrame.Water
            : monster < WaterMonsterCount + WoodsMonsterCount ? Ultima1SurfaceFrame.Woods
            : Ultima1SurfaceFrame.Grass;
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
                <= Ultima1SurfaceFrame.LastWaterHostile => frame == Ultima1SurfaceFrame.Water && AllowsMonster(probe),
                Ultima1SurfaceFrame.ThirdWoodsHostile or Ultima1SurfaceFrame.LastWoodsHostile =>
                    frame == Ultima1SurfaceFrame.Woods && AllowsMonster(probe),
                _ => frame is >= Ultima1SurfaceFrame.FirstLandmark and <= Ultima1SurfaceFrame.LastLandmark ||
                    (frame is Ultima1SurfaceFrame.Grass or Ultima1SurfaceFrame.Woods && AllowsMonster(probe))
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
            if (projectile == player || SurfaceFrame(projectile, firstSlot: 0) == Ultima1SurfaceFrame.Mountains)
                break;
        }

        var reachedPlayer = projectile == player;
        var roll = random.RollFraction() * 15;
        // The 1981 Apple II evasion check applies the transport bonus on every shot.
        var armour = Character.ArmourIndex <= 3 ? 2 * Character.ArmourIndex : 5;
        var defence = Math.Min(80, Character.Agility * (15 + armour) / 10.0);
        var damage = 0;
        if (reachedPlayer && roll * roll > defence)
        {
            var strength = rules.MonsterDamage[Ultima1SurfaceFrame.MonsterOf(monster.Frame)];
            damage = random.Roll(1, 2 * strength + 1);
            Character = Character.WithHitPoints((ushort)Math.Clamp(Character.HitPoints - damage, 0, Ultima1World.CounterCap));
        }
        hostileAttacks.Add(new(monster, reachedPlayer) { Damage = damage });
    }

    private Ultima1AttackResult TraceShot((int X, int Y) step, int range, int accuracy, int damage)
    {
        var cell = Position;
        for (var distance = 0; distance < range; distance++)
        {
            cell = (cell.X + step.X, cell.Y + step.Y);
            var frame = SurfaceFrame(cell, firstSlot: 1);
            if (frame == Ultima1SurfaceFrame.Mountains)
                break;
            if (!IsHostile(frame))
                continue;

            if (random.Roll(1, 100) > accuracy)
                return new(Ultima1AttackOutcome.Missed, frame);

            var index = objects.Find(Wrap(cell), start: 1);
            if (index < 0)
                break;

            var target = objects[index];
            var remaining = unchecked((short)(target.HitPoints - damage));
            objects[index] = target with { HitPoints = unchecked((ushort)remaining) };
            if (remaining > 0)
                return new(Ultima1AttackOutcome.Hit, frame, damage);

            objects.RemoveAt(index);
            hostileCount--;
            var strength = rules.MonsterDamage[Ultima1SurfaceFrame.MonsterOf(frame)];
            Coin = (ushort)Math.Min(Ultima1World.CounterCap, (short)Coin + 10 + random.Roll(1, 4 * strength));
            Experience = (ushort)Math.Min(Ultima1World.CounterCap, (short)Experience + random.Roll(2, 5 * strength));
            return new(Ultima1AttackOutcome.Killed, frame, damage);
        }
        return new(Ultima1AttackOutcome.NoTarget);
    }

    private void RemoveHostiles(int continent)
    {
        for (var i = 1; i < objects.Count; i++)
        {
            var monster = objects[i];
            if ((short)monster.Frame < Ultima1SurfaceFrame.FirstHostile || Continent((monster.X, monster.Y)) != continent)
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
        var x = position.X >= Ultima1World.ContinentWidth ? position.X - Ultima1World.ContinentWidth : position.X;
        var y = position.Y >= Ultima1World.ContinentHeight ? position.Y - Ultima1World.ContinentHeight : position.Y;
        return x is >= 9 and <= 158 && y is >= 6 and <= 149;
    }

    private static int Continent((int X, int Y) position) =>
        (position.X >= Ultima1World.ContinentWidth ? 1 : 0) + (position.Y >= Ultima1World.ContinentHeight ? 2 : 0);

    private static bool IsHostile(ushort frame) => Ultima1SurfaceFrame.IsHostile(frame);

    private static int AttackRange(ushort frame) =>
        frame is Ultima1SurfaceFrame.ThirdWaterHostile or Ultima1SurfaceFrame.LastWaterHostile or
            Ultima1SurfaceFrame.ThirdWoodsHostile or Ultima1SurfaceFrame.LastHostile ? RangedAttackRange : 1;

    private static bool IsWithinAttackRange(Ultima1DosSurfaceObject monster, (int X, int Y) position) =>
        Math.Max(Math.Abs(position.X - monster.X), Math.Abs(position.Y - monster.Y)) <= AttackRange(monster.Frame);
}
