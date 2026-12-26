namespace OpenSosaria.Core;

/// <summary>What the player sees, for the map. See docs/automap.md.</summary>
public sealed partial class Ultima3Session
{
    /// <summary>The map of what is seen, or null when the player does without. It changes nothing in the game.</summary>
    public Automap? Automap { get; private set; }

    /// <summary>Takes a map to record on from here on, with what was kept beside the saved game, or none.</summary>
    public void UseAutomap(Automap? map)
    {
        Automap = map;
        LoadAutomap();
    }

    /// <summary>One of them is enough to know the party by, as its members can change.</summary>
    internal static string[] AutomapOwners(Ultima3Party party) => [.. party.Members.Select(member => member.Name).Where(name => name.Length > 0)];

    private void LoadAutomap() => Automap?.Load("", AutomapOwners(Party), Party.Moves);
    private void SaveAutomap() => Automap?.Save("", AutomapOwners(Party), Party.Moves);
    /// <summary>The map of this moment for a copy of the saved game (<see cref="SaveCopy"/>), or null without one.</summary>
    public byte[]? CopyAutomap() => Automap?.Copy("", AutomapOwners(Party), Party.Moves);

    /// <summary>A towne, castle or dungeon goes by its place in Sosaria.</summary>
    private string PlaceName => Place switch
    {
        Ultima3Place.Sosaria => "sosaria",
        Ultima3Place.Ambrosia => "ambrosia",
        _ => FormattableString.Invariant($"place {Party.SosariaX},{Party.SosariaY}")
    };

    /// <summary>The view has been built around the party.</summary>
    private void ObserveView()
    {
        if (Automap is null || Place is not (Ultima3Place.Sosaria or Ultima3Place.Ambrosia or Ultima3Place.Towne or Ultima3Place.Castle))
            return;
        var place = new AutomapPlace(PlaceName, Ultima3Map.Width, Ultima3Map.Width);
        for (var cell = 0; cell < view.Length; cell++)
        {
            if (view[cell] == VoidTile)
                continue;
            var (x, y) = ((byte)(X - ViewMiddle + cell % ViewSize), (byte)(Y - ViewMiddle + cell / ViewSize));
            if (edgeless)
                (x, y) = ((byte)(x % Ultima3Map.Width), (byte)(y % Ultima3Map.Width));
            if (!place.Contains(x, y))
                continue;
            // Creatures and people stand in the map itself, on a ground that is kept beside it.
            var slot = map.FindCreature(x, y);
            switch ((byte)((slot >= 0 && map[x, y] == map.CreatureTiles[slot] ? map.CreatureGrounds[slot] : map[x, y]) >> 2))
            {
                // What passes in a moment is not of the land.
                case Explosion: break;
                case MoonGateTile: Automap.SeeTile(place, x, y, GrassTile); break;
                case (byte)Ultima3Transport.Whirlpool: Automap.SeeTile(place, x, y, WaterTile); break;
                case var tile: Automap.SeeTile(place, x, y, tile); break;
            }
        }
        Automap.Arrive(place, X, Y);
    }

    private AutomapPlace DungeonPlace => new($"{PlaceName}/{Level}", Ultima3Dungeon.Size, Ultima3Dungeon.Size, Level: Level + 1);

    /// <summary>The corridor has been drawn, or stays dark.</summary>
    private void ObserveDungeon()
    {
        if (Automap is null)
            return;
        var place = DungeonPlace;
        Automap.Arrive(place, X, Y, Facing);
        if (torchTurns == 0)
        {
            Automap.Stand(place, X, Y);
            return;
        }
        dungeonArt!.View(Dungeon, Level, X, Y, Facing, (x, y, content, showsThings) =>
        {
            (x, y) = (x & Ultima3Dungeon.Size - 1, y & Ultima3Dungeon.Size - 1);
            if (content >= DungeonContent.Wall)
                Automap.See(place, x, y, content >= DungeonContent.Door ? AutomapCell.Door : AutomapCell.Wall);
            else if (showsThings)
                Automap.See(place, x, y, AutomapCell.Floor | ((content & DungeonContent.LadderUp) != 0 ? AutomapCell.LadderUp : 0) |
                    ((content & DungeonContent.LadderDown) != 0 ? AutomapCell.LadderDown : 0) | ((content & DungeonContent.Chest) != 0 ? AutomapCell.Chest : 0));
            else
                Automap.Glimpse(place, x, y);
        });
    }

    /// <summary>A fountain is seen only by who comes to it.</summary>
    private void ObserveFountain()
    {
        if (Automap is null)
            return;
        Automap.See(DungeonPlace, X, Y, AutomapCell.Floor | AutomapCell.Fountain);
    }
}
