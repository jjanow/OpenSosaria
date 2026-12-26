namespace OpenSosaria.Core;

/// <summary>What the player sees, for the map. See docs/automap.md.</summary>
public sealed partial class Ultima5Session
{
    private const int WorldSide = 256;

    /// <summary>The map of what is seen, or null when the player does without. It changes nothing in the game.</summary>
    public Automap? Automap { get; private set; }

    private bool isLoaded;
    /// <summary>Takes a map to record on from here on, with what was kept beside the saved game, or none.</summary>
    public void UseAutomap(Automap? map)
    {
        Automap = map;
        if (isLoaded)
            LoadAutomap();
    }

    /// <summary>The game's own date, in minutes.</summary>
    private long AutomapTime => (((State.Year * 13L + State.Month) * 28 + State.Day) * 24 + State.Hour) * 60 + State.Minute;
    private string[] AutomapOwners => [State.Character(0).Name];
    private void LoadAutomap()
    {
        isLoaded = true;
        Automap?.Load("", AutomapOwners, AutomapTime);
    }
    private void SaveAutomap() => Automap?.Save("", AutomapOwners, AutomapTime);
    /// <summary>The map of this moment for a copy of the saved game (<see cref="SaveCopy"/>), or null without one.</summary>
    public byte[]? CopyAutomap() => Automap?.Copy("", AutomapOwners, AutomapTime);
    private void BeginAutomap() => Automap?.Begin("", AutomapOwners);

    /// <summary>The creatures and things stand in the view, and it will be shown.</summary>
    private void ObserveView()
    {
        const byte nothing = 0x16;
        // The title shows places of its own before a game is loaded.
        if (Automap is not { IsRunning: true } || State.Location >= HoldsPictures || State.IsInDungeon)
            return;
        var place = State.IsOutdoors ? new AutomapPlace(State.Floor == 0 ? "britannia" : "underworld", WorldSide, WorldSide) :
            new($"place {State.Location}/{State.Floor}", Ultima5State.MapSide, Ultima5State.MapSide);
        for (var row = 0; row < ViewSide; row++)
            for (var column = 0; column < ViewSide; column++)
            {
                var seen = State.View[row * ViewStride + column];
                if (seen == Unseen || seen == 0 && State.Shown[row * ShownStride + column] == nothing)
                    continue;
                var (x, y) = (State.X - ViewMiddle + column, State.Y - ViewMiddle + row);
                if (State.IsOutdoors)
                    (x, y) = ((byte)x, (byte)y);
                if (!place.Contains(x, y))
                    continue;
                // The ground under whoever and whatever stands there. A moongate is gone in the morning.
                var tile = State.Cell(State.Y - ViewMiddle + row, State.X - ViewMiddle + column);
                Automap.SeeTile(place, x, y, tile == GateTile ? GrassTile : tile);
            }
        Automap.Arrive(place, State.X, State.Y);
    }

    /// <summary>The corridor has been drawn.</summary>
    private void ObserveCorridor()
    {
        const int kinds = 0xF0, chest = 0x40, openChest = 0x70, side = 8;
        // The spell of sight takes the walls away for a moment and shows none of them.
        if (Automap is not { IsRunning: true } || !State.IsInDungeon || seesThroughWalls)
            return;
        var place = new AutomapPlace($"place {State.Location}/{State.Floor}", side, side, Level: State.Floor + 1);
        Automap.Arrive(place, State.X & side - 1, State.Y & side - 1, Facing & 3);
        if (State.SpellLight == 0 && State.TorchLight == 0)
        {
            Automap.Stand(place, State.X & side - 1, State.Y & side - 1);
            return;
        }
        var ahead = StepTo(Facing);
        for (var distance = 0; distance < Sight; distance++)
        {
            var (x, y) = (State.X + ahead.X * distance, State.Y + ahead.Y * distance);
            int cell = DungeonCell(State.Floor, y, x);
            if (cell >= OpenRoom)
            {
                See(x, y, Solid(cell));
                // In a doorway one sees on, but not to the sides.
                if (distance != 0 || (cell & kinds) != DoorwayCell)
                    return;
                if (cell == DoorwayCell)
                    continue;
            }
            else
                See(x, y, AutomapCell.Floor | (cell < OddCell && (cell & CeilingLadder) != 0 ? AutomapCell.HoleAbove : 0) | (cell & kinds) switch
                {
                    UpLadder => AutomapCell.LadderUp,
                    DownLadder => AutomapCell.LadderDown,
                    TwoWayLadder => AutomapCell.LadderUp | AutomapCell.LadderDown,
                    chest or openChest => AutomapCell.Chest,
                    FountainCell => AutomapCell.Fountain,
                    // A trapdoor and a bomb are not drawn.
                    PitCell when (cell & 7) == 0 => AutomapCell.HoleBelow,
                    FieldCell => AutomapCell.Field,
                    _ => AutomapCell.None
                });
            foreach (var turn in (ReadOnlySpan<int>)[3, 1])
            {
                var aside = StepTo(Facing + turn);
                int beside = DungeonCell(State.Floor, y + aside.Y, x + aside.X);
                if (beside >= OpenRoom)
                    See(x + aside.X, y + aside.Y, Solid(beside));
                else
                    Automap.Glimpse(place, x + aside.X & side - 1, y + aside.Y & side - 1);
            }
        }

        void See(int x, int y, AutomapCell cell) => Automap.See(place, x & side - 1, y & side - 1, cell);

        // A hidden door looks like a wall.
        static AutomapCell Solid(int cell) => (cell & kinds) is OpenRoom or DoorwayCell or RoomCell ? AutomapCell.Door : AutomapCell.Wall;
    }
}
