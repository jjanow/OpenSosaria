using System.Globalization;
using OpenSosaria.Core;
using static OpenSosaria.Data.Ultima1DungeonRules;

namespace OpenSosaria.Data;

public sealed partial class Ultima1SurfaceSession
{
    private Ultima1DungeonEntry BuildDungeonFloor(Ultima1Landmark landmark, Ultima1NearbyTerrain nearby,
        (int X, int Y) position, OverworldAction facing, int depth, bool ascending = false, ushort exitAward = 0)
    {
        var dungeon = rules.Dungeon ?? throw new InvalidOperationException("No dungeon floor rules are available.");
        var (x, y) = Position;
        var (floor, randomState) = dungeon.BuildFloor((x, y), Character.Seed, depth, position, clock.GetLocalNow,
            clearArrivalCreature: ascending);
        var floorSeed = unchecked((ushort)(Character.Seed + 5 * x + 3 * y + 17 * depth));
        random.SetEncounterState(randomState);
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
            destination.Geometry is 1 or 2 or 8)
            return OverworldOutcome.ImpassableTerrain;

        dungeon.Floor.TryGetTerrain(dungeon.Position, out var origin);
        if (destination.Geometry == 3 && origin.Geometry == 3)
            return OverworldOutcome.ImpassableTerrain;

        return destination.CreatureIndex == -1 ? OverworldOutcome.Moved : OverworldOutcome.Occupied;
    }

    private Ultima1OutdoorResponse Klimb(Ultima1DungeonEntry dungeon)
    {
        BeginDungeonCommand();
        var text = RequireText();
        var label = text.Read(0xcdc);
        dungeon.Floor.TryGetTerrain(dungeon.Position, out var cell);
        var rejection = cell.Geometry switch
        {
            not (UpLadder or DownLadder) => label + text.Read(0xce3),
            _ when dungeon.Facing is OverworldAction.West or OverworldAction.East => label + "\n" + text.Read(0xcea),
            _ => null
        };
        if (rejection is not null)
        {
            session.TakeAction(OverworldAction.Wait);
            return new(rejection, Character.SoundEnabled);
        }

        var ascending = cell.Geometry == UpLadder;
        var depth = dungeon.Depth + (ascending ? -1 : 1);
        var response = label + text.Read(ascending ? 0xcb1 : 0xccc) + depth.ToString(CultureInfo.InvariantCulture);
        if (depth == 0)
        {
            var award = ExitHitPointAward(Character.HitPoints, dungeon.ExitHitPointAward);
            if (award != 0)
            {
                response += "\n" + text.Read(0xb8d) + award.ToString(CultureInfo.InvariantCulture) +
                    text.Read(0xcbf) + text.Read(0xcc5);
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
        return total > 9999 ? unchecked((short)(9999 - hitPoints)) : unchecked((short)accumulated);
    }

    private void BeginDungeonCommand()
    {
        if (!IsAlive || HasQuit)
            throw new InvalidOperationException("The dungeon session has ended.");

        idlePolls = 0;
    }
}
