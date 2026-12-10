namespace OpenSosaria.Core;

public sealed partial class Ultima1SpaceFlight
{
    private Sector GenerateSector()
    {
        var enemies = random.Roll(0, 240) / 40;
        var sector = new Sector { Enemies = enemies <= 3 ? enemies : 0 };
        if (random.Roll(1, 200) < 77)
            sector.Star = (random.Roll(50, 200), random.Roll(50, 120));

        if (random.Roll(1, 200) >= 77)
            return sector;

        var station = (X: random.Roll(50, 200), Y: random.Roll(50, 100));
        var star = sector.Star.GetValueOrDefault();
        if (Math.Abs(station.X - star.X) < 40 || Math.Abs(station.Y - star.Y) < 40)
            return sector;

        sector.Station = station;
        var occupied = random.Roll(0, 98) % 3;
        if (occupied == 0)
            return sector;

        var port = random.Roll(0, 199) % 4;
        var ship = random.Roll(0, 98) % 3;
        sector.Vessels[0] = CreateDockedShip(station, (Ultima1SpaceHeading)port, (Ultima1SpaceShip)ship);
        if (occupied == 2)
        {
            int secondShip;
            do { secondShip = random.Roll(0, 199) % 3; } while (secondShip == ship);
            int secondPort;
            do { secondPort = random.Roll(0, 98) % 3; } while (secondPort == port);
            sector.Vessels[1] = CreateDockedShip(station, (Ultima1SpaceHeading)secondPort, (Ultima1SpaceShip)secondShip);
        }
        return sector;
    }

    private Vessel CreateDockedShip((int X, int Y) station, Ultima1SpaceHeading port, Ultima1SpaceShip ship)
    {
        var (fuel, shields) = Capacity(ship);
        return new(ship, Opposite(port), BerthPosition(station, port, ship), fuel, shields);
    }

    private (int X, int Y) BerthPosition((int X, int Y) station, Ultima1SpaceHeading port, Ultima1SpaceShip ship)
    {
        var offset = rules.BerthOffsets[(int)port, (int)ship];
        return (station.X + offset.X, station.Y + offset.Y);
    }

    private static Ultima1SpaceHeading Opposite(Ultima1SpaceHeading heading) =>
        (Ultima1SpaceHeading)((int)heading ^ 1);

    private static (int Fuel, int Shields) Capacity(Ultima1SpaceShip ship) => ship switch
    {
        Ultima1SpaceShip.Shuttle => (1000, 1000),
        Ultima1SpaceShip.LargeFighter => (5000, 1000),
        Ultima1SpaceShip.SmallFighter => (2500, 5000),
        _ => throw new ArgumentOutOfRangeException(nameof(ship))
    };

    private void StepTopView()
    {
        var previous = player.Position;
        player.Position = (Wrap(previous.X + Drift.X, 20, 275), Wrap(previous.Y + Drift.Y, 10, 130));
        if (player.Position == previous && Drift == (0, 0) && drawnHeading == player.Heading)
            return;

        drawnHeading = player.Heading;
        if (OverlapsScene())
        {
            if (CurrentSector.Star is { } star && IsNear(star))
                Return(Ultima1SpaceEvent.Incinerated, Character.WithOverlayDefeat());
            else if (SectorPosition == HomeSector && IsNear(HomePlanet))
                ReenterAtmosphere();
            else
                HitObstacle(reverseDrift: true);
        }
        else if (AlignedBerth(player) is not null)
            Dock();

        static int Wrap(int value, int minimum, int maximum) =>
            value > maximum ? minimum : value < minimum ? maximum : value;
    }

    private Ultima1SpaceHeading drawnHeading;

    private bool IsNear((int X, int Y) target) =>
        Math.Abs(player.Position.X - target.X) < 25 && Math.Abs(player.Position.Y - target.Y) < 25;

    private void HitObstacle(bool reverseDrift)
    {
        player.Shields = Math.Max(0, player.Shields - (player.Shields / 4 + 5));
        if (player.Shields == 0)
            Return(Ultima1SpaceEvent.ShieldsDepleted, Character.WithOverlayDefeat());
        else
        {
            LastEvent = Ultima1SpaceEvent.Collision;
            if (reverseDrift)
                Drift = (-Drift.X, -Drift.Y);
        }
    }

    private void ReenterAtmosphere()
    {
        if (player.Kind == Ultima1SpaceShip.Shuttle)
            Return(Ultima1SpaceEvent.Landed, Character.WithShuttleSupplies((ushort)player.Fuel, (ushort)player.Shields));
        else
            Return(Ultima1SpaceEvent.ReentryBurned, Character.WithShuttleSupplies(0, 0).WithOverlayDefeat());
    }

    private Ultima1SpaceHeading? AlignedBerth(Vessel ship)
    {
        var port = Opposite(ship.Heading);
        return CurrentSector.Station is { } station && ship.Position == BerthPosition(station, port, ship.Kind)
            ? port : null;
    }

    private void Dock()
    {
        Drift = default;
        if ((short)Character.ArmourIndex < VacuumSafeArmour)
            Return(Ultima1SpaceEvent.NoSpaceSuit, Character.WithOverlayDefeat());
        else if ((short)Character.Coin < DockingFee)
        {
            Stage = Ultima1SpaceStage.DockingFee;
            LastEvent = Ultima1SpaceEvent.CannotPayDockingFee;
        }
        else
        {
            Character = Character.WithCoin((ushort)Math.Min(Character.Coin - DockingFee, 9999));
            (player.Fuel, player.Shields) = Capacity(player.Kind);
            Stage = CurrentSector.Vessels.Count(ship => ship is not null) > 1
                ? Ultima1SpaceStage.ShipChoice : Ultima1SpaceStage.Flight;
            LastEvent = Ultima1SpaceEvent.Docked;
        }
    }

    private void ChooseShip(Ultima1SpaceCommand command)
    {
        if (command <= Ultima1SpaceCommand.Down)
        {
            var port = (Ultima1SpaceHeading)command;
            var station = CurrentSector.Station!.Value;
            foreach (var ship in CurrentSector.Vessels)
            {
                if (ship is null || ship.Position != BerthPosition(station, port, ship.Kind))
                    continue;
                player = ship;
                drawnHeading = player.Heading;
                Stage = Ultima1SpaceStage.Flight;
                return;
            }
        }
        LastEvent = Ultima1SpaceEvent.WrongBerth;
    }

    private bool OverlapsScene()
    {
        var (x, y) = player.Position;
        var origin = x & ~(Ultima1SpaceRules.ShipVariants - 1);
        var pixels = rules.Mask(player.Kind, player.Heading, x - origin);
        for (var row = 0; row < Ultima1SpaceRules.ShipHeight; row++)
        {
            var sceneY = y + row;
            if (sceneY is < 18 or > 141)
                continue;
            for (var column = 0; column < Ultima1SpaceRules.ShipWidth; column++)
            {
                var shipColor = pixels[row * Ultima1SpaceRules.ShipWidth + column];
                if (shipColor != 0 && (shipColor & SceneColor(origin + column, sceneY)) != 0)
                    return true;
            }
        }
        return false;
    }

    private int SceneColor(int x, int y)
    {
        var color = SectorPosition == HomeSector ? ShapeColor(rules.Planet, HomePlanet, x, y) : 0;
        if (CurrentSector.Star is { } star)
            color = PreferShape(color, rules.Star, star);
        if (CurrentSector.Station is { } station)
            color = PreferShape(color, rules.Station, station);
        foreach (var ship in CurrentSector.Vessels)
        {
            if (ship is null || ship == player)
                continue;
            var (shipX, shipY) = ship.Position;
            var origin = shipX & ~(Ultima1SpaceRules.ShipVariants - 1);
            var (column, row) = (x - origin, y - shipY);
            if ((uint)column < Ultima1SpaceRules.ShipWidth && (uint)row < Ultima1SpaceRules.ShipHeight)
            {
                var pixels = rules.Mask(ship.Kind, ship.Heading, shipX - origin);
                color ^= pixels[row * Ultima1SpaceRules.ShipWidth + column];
            }
        }
        return color;

        int PreferShape(int current, Ultima1SpaceShape shape, (int X, int Y) position)
        {
            var next = ShapeColor(shape, position, x, y);
            return next == 0 ? current : next;
        }
    }

    private static int ShapeColor(Ultima1SpaceShape shape, (int X, int Y) origin, int x, int y)
    {
        var (column, row) = (x - origin.X, y - origin.Y);
        return (uint)column < shape.Width && (uint)row < shape.Height
            ? shape.Pixels[row * shape.Width + column] : 0;
    }
}
