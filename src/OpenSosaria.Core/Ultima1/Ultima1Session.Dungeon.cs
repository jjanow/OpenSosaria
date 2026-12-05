using System.Globalization;
using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

public sealed partial class Ultima1Session
{
    private int dungeonCreatureTypes;

    private Ultima1DungeonEntry BuildDungeonFloor(Ultima1Landmark landmark, Ultima1NearbyTerrain nearby,
        (int X, int Y) position, OverworldAction facing, int depth, bool ascending = false, ushort exitAward = 0)
    {
        var (x, y) = Position;
        var now = clock.GetLocalNow();
        var floorClock = new Ultima1DosClock((byte)now.Hour, (byte)now.Minute, (byte)now.Second,
            (byte)(now.Millisecond / 10));
        var built = rules.DungeonFloors?.Invoke(Character.Seed, (x, y), depth, position, floorClock) ??
            Ultima1DungeonFloor.Build(Character.Seed, (x, y), depth, position, floorClock, rules.DungeonObstacles);
        var cells = built.Cells.ToArray();
        dungeonCreatureTypes = 0;
        foreach (var cell in cells)
        {
            if (cell.CreatureIndex != Ultima1DungeonFloor.NoCreature)
                dungeonCreatureTypes |= 1 << (cell.CreatureIndex % Ultima1DungeonFloor.CreatureTypesPerBand);
        }

        // An upward climb clears the creature on the arrival cell after the floor is built.
        if (ascending)
        {
            var arrival = Ultima1DungeonFloor.Side * position.Y + position.X;
            cells[arrival] = cells[arrival] with { CreatureIndex = Ultima1DungeonFloor.NoCreature };
        }

        var floor = new OverworldMap<Ultima1DungeonCell>(Ultima1DungeonFloor.Side, Ultima1DungeonFloor.Side, cells);
        random.SetEncounterState(built.RandomState);
        var floorSeed = unchecked((ushort)(Character.Seed + 5 * x + 3 * y + 17 * depth));
        return new(landmark, position, nearby, depth, facing, floorSeed, floor) { ExitHitPointAward = exitAward };
    }

    private OverworldOutcome MoveInDungeon(Ultima1DungeonEntry dungeon, OverworldAction action)
    {
        BeginDungeonCommand();
        OverworldOutcome outcome;
        if (action == OverworldAction.North)
        {
            var (dx, dy) = DirectionStep(dungeon.Facing);
            var target = (dungeon.Position.X + dx, dungeon.Position.Y + dy);
            outcome = DungeonStepOutcome(dungeon, target);
            if (outcome == OverworldOutcome.Moved)
                AreaEntry = dungeon with { Position = target };
        }
        else
        {
            // The cardinal actions are in clockwise order from North.
            var rotation = action switch
            {
                OverworldAction.East => 1,
                OverworldAction.South => 2,
                OverworldAction.West => 3,
                _ => throw new ArgumentOutOfRangeException(nameof(action))
            };
            AreaEntry = dungeon with { Facing = (OverworldAction)(((int)dungeon.Facing + rotation) % 4) };
            outcome = OverworldOutcome.Turned;
        }

        session.TakeAction(OverworldAction.Wait);
        return outcome;
    }

    private static OverworldOutcome DungeonStepOutcome(Ultima1DungeonEntry dungeon, (int X, int Y) target)
    {
        if (!dungeon.Floor.TryGetTerrain(target, out var destination) ||
            Ultima1DungeonFloor.BlocksContents(destination.Geometry))
            return OverworldOutcome.ImpassableTerrain;

        dungeon.Floor.TryGetTerrain(dungeon.Position, out var origin);
        if (destination.Geometry == Ultima1DungeonFloor.Doorway && origin.Geometry == Ultima1DungeonFloor.Doorway)
            return OverworldOutcome.ImpassableTerrain;

        return destination.CreatureIndex == Ultima1DungeonFloor.NoCreature
            ? OverworldOutcome.Moved : OverworldOutcome.Occupied;
    }

    private Ultima1OutdoorResponse Klimb(Ultima1DungeonEntry dungeon)
    {
        BeginDungeonCommand();
        var text = RequireText();
        var label = text.Read(KlimbCommand);
        dungeon.Floor.TryGetTerrain(dungeon.Position, out var cell);
        var rejection = cell.Geometry switch
        {
            not (Ultima1DungeonFloor.UpLadder or Ultima1DungeonFloor.DownLadder) => label + text.Read(KlimbNoLadder),
            _ when dungeon.Facing is OverworldAction.West or OverworldAction.East => label + "\n" + text.Read(KlimbWrongFacing),
            _ => null
        };
        if (rejection is not null)
        {
            session.TakeAction(OverworldAction.Wait);
            return new(rejection, Character.SoundEnabled);
        }

        var ascending = cell.Geometry == Ultima1DungeonFloor.UpLadder;
        var depth = dungeon.Depth + (ascending ? -1 : 1);
        var response = label + text.Read(ascending ? KlimbUp : KlimbDown) + depth.ToString(CultureInfo.InvariantCulture);
        if (depth == 0)
        {
            var award = ExitHitPointAward(Character.HitPoints, dungeon.ExitHitPointAward);
            if (award != 0)
            {
                response += "\n" + text.Read(DungeonExitAwardPrefix) + award.ToString(CultureInfo.InvariantCulture) +
                    text.Read(DungeonExitAwardUnit) + text.Read(DungeonExitAwardSuffix);
                Character = Character.WithHitPoints(unchecked((ushort)(Character.HitPoints + award)));
            }
            AreaEntry = null;
        }
        else
        {
            AreaEntry = BuildDungeonFloor(dungeon.Landmark, dungeon.NearbyTerrain, dungeon.Position, dungeon.Facing,
                depth, ascending, dungeon.ExitHitPointAward);
        }

        session.TakeAction(OverworldAction.Wait);
        return new(response, false);
    }

    internal static short ExitHitPointAward(ushort hitPoints, ushort accumulated)
    {
        var total = unchecked((short)(hitPoints + accumulated));
        return total > Ultima1World.CounterCap
            ? unchecked((short)(Ultima1World.CounterCap - hitPoints)) : unchecked((short)accumulated);
    }

    private void BeginDungeonCommand() => BeginMainPrompt();
}
