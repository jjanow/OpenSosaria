using OpenSosaria.Core;

namespace OpenSosaria.Data;

internal readonly record struct Ultima2DosTimeDoor(int X, int Y);

/// <summary>Executes headless on-foot commands from a Sierra DOS Play handoff.</summary>
public sealed class Ultima2DosSurfaceSession
{
    private readonly Ultima2DosStart start;
    private readonly Ultima2DosModule module;
    private readonly Ultima2Surface surface;

    internal Ultima2DosSurfaceSession(Ultima2DosStart start, Ultima2DosModule module,
        Ultima2SurfaceChoices choices, byte randomSeed)
    {
        this.start = start;
        this.module = module;
        var player = start.Character;
        if (player.IsEmpty || player.Planet != 0 || player.Area != 0 || player.World >= Ultima2DosModule.EarthEraCount ||
            start.MapId != new Ultima2DosMapId(Ultima2DosDisk.PlayerMaster, player.World, player.Area))
            throw new InvalidOperationException("Earth surface play needs a populated Player Disk on the Earth surface.");
        if (player.X >= Ultima2SurfaceMap.Width || player.Y >= Ultima2SurfaceMap.Width ||
            player.TimeDoorLocation is not (0 or 2 or 4 or 6))
            throw new InvalidDataException("Invalid position or time-door selector in the Player Disk.");
        if (!module.HasTimeDoors)
            throw new InvalidDataException("Re-import the Sierra DOS module to add the Earth time-door data.");

        var timeDoors = module.TimeDoors().Select(era => era.Select(door => (door.X, door.Y)).ToArray()).ToArray();
        var random = new Ultima2DosRandom(randomSeed);
        surface = new Ultima2Surface(player.World, player.X, player.Y, player.HitPoints, player.FoodHundredths,
            player.Armour, Enumerable.Range(0, 16).Select(player.ItemAmount).ToArray(), player.SpawnCounter,
            player.TimeDoorIndex, player.TimeDoorTicks, player.TimeDoorGround, choices, LoadMap, timeDoors, random.Next);
    }

    public (int X, int Y) Position => (surface.X, surface.Y);
    public int World => surface.World;
    public int HitPoints => surface.HitPoints;
    public int FoodHundredths => surface.Food;
    public bool IsDead => surface.IsDead;
    public Ultima2SurfaceStatus Status => surface.Status;

    public Ultima2SurfaceResult Step(Ultima2SurfaceCommand command) => surface.Step(command);

    /// <summary>Copies the current map, actor table and original-format player record for the caller.</summary>
    public Ultima2DosStart Snapshot()
    {
        var map = surface.Map;
        var actors = map.Actors.Select(actor => new Ultima2DosActor(actor.X, actor.Y, actor.HitPoints,
            actor.Tile, actor.Ground, actor.Selector, actor.DeltaX, actor.DeltaY)).ToArray();
        return new Ultima2DosStart(start.Character.WithSurface(surface), MapId(World),
            new Ultima2DosMap(Ultima2SurfaceMap.Width, Ultima2SurfaceMap.Width, 1, (byte[])map.Cells.Clone()),
            actors) { Module = module };
    }

    private Ultima2SurfaceMap LoadMap(int world)
    {
        var map = world == start.MapId.World ? start.Map : module.Map(MapId(world));
        var actors = world == start.MapId.World ? start.Actors : module.Actors(MapId(world));
        if (actors.Any(actor => actor.IsOccupied &&
                (actor.X >= Ultima2SurfaceMap.Width || actor.Y >= Ultima2SurfaceMap.Width)))
            throw new InvalidDataException("An Earth surface actor is outside the map.");
        return new Ultima2SurfaceMap((byte[])map.Cells.Clone(), actors.Select(actor => new Ultima2SurfaceActor(
            actor.X, actor.Y, actor.HitPoints, actor.TileOrMonster, actor.GroundOrFloor, actor.Selector,
            actor.DeltaOrCandidateX, actor.DeltaOrCandidateY)).ToArray());
    }

    private static Ultima2DosMapId MapId(int world) => new(Ultima2DosDisk.PlayerMaster, world, 0);
}
