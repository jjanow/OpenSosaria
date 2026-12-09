using Microsoft.Xna.Framework;
using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;
using static OpenSosaria.Client.Ultima1Canvas;
using static OpenSosaria.Client.Ultima1PreviewText;

namespace OpenSosaria.Client;

internal sealed partial class Ultima1Game
{
    private static readonly SKColor SpaceBackground = new(10, 18, 23);

    // The DOS flight views and chamber draw on black.
    private SKColor OverlayBackground => art.Iigs is null ? SKColors.Black : SpaceBackground;
    private static readonly SKColor Contact = new(224, 129, 104);
    private const int FlightScale = 2;
    private const int FlightWidth = 320 * FlightScale;
    private const int FlightHeight = 152 * FlightScale;

    private void DrawSpace(Ultima1SurfaceClient play, Ultima1SpaceFlight flight, bool changedPage)
    {
        var heading = flight.Stage switch
        {
            Ultima1SpaceStage.LiftOff => "Launch",
            Ultima1SpaceStage.SectorScan => "SectorScan",
            Ultima1SpaceStage.Status => "FlightStatus",
            _ => flight.View == Ultima1SpaceView.Front ? "FrontView" : "TopView"
        };
        Header(Ui(heading), flight.Character.Name);
        var plot = new Rectangle((Sidebar - FlightWidth) / 2, MapTop, FlightWidth, FlightHeight);
        var vessel = flight.Ship;
        var flightLine = Ui("FlightReadout", Ui(vessel.Ship.ToString()), vessel.Fuel, vessel.Shields,
            flight.SectorPosition.X + 1, flight.SectorPosition.Y + 1);
        if (flight.ZtatsPage is not null)
        {
            DrawMessages(play.PromptLines(), new(Margin, MapTop, MapWidth, 506), changedPage, fromTop: true);
            view.Text(flightLine, Margin + 11, 648, Brass);
            DrawOptions(play.Choices());
            DrawFlightStatus(flight, new(Sidebar, 213, SidebarWidth, 186));
            return;
        }

        view.Frame(plot, OverlayBackground);
        if (flight.Stage == Ultima1SpaceStage.SectorScan)
            DrawSectorScan(flight, plot);
        else if (flight.Stage == Ultima1SpaceStage.LiftOff)
            view.Text(Ui("Countdown", flight.Countdown), plot.X + 24, plot.Center.Y, Brass, title: true);
        else
            DrawFlightPlot(flight, plot);

        view.Text(flightLine, Margin + 11, 448, Brass);
        string? prompt = flight.Stage == Ultima1SpaceStage.ShipChoice ? Ui("ChooseBerth") : null;
        var lines = new[] { play.SpaceEvent == Ultima1SpaceEvent.None ? null : Ui("SpaceEvent" + play.SpaceEvent), prompt };
        DrawMessages(lines.OfType<string>(), new(Margin, 473, MapWidth, 153), changedPage, fromTop: true);
        DrawOptions(play.Choices());
        if (play.UsesDirections)
            DrawDirectionButtons();
    }

    private void DrawFlightPlot(Ultima1SpaceFlight flight, Rectangle plot)
    {
        if (flight.View == Ultima1SpaceView.Front)
        {
            var reticle = Project(flight.Reticle);
            foreach (var (dx, dy) in flight.StarOffsets)
            {
                var x = flight.Reticle.X + dx;
                var y = flight.Reticle.Y + dy;
                if (x is > 20 and < 300 && y is > 20 and < 140)
                {
                    // The DOS cockpit plots each star as one white pixel.
                    var dot = Project((x, y));
                    if (art.Iigs is null)
                        view.Fill(new(dot.X, dot.Y, FlightScale, FlightScale), SKColors.White);
                    else
                        view.Disc(dot, 1.5f, Muted);
                }
            }
            if (flight.Target is { } target)
                view.FlightTarget(target, SpriteOrigin(target.Position), FlightScale);
            if (art.Iigs is null)
            {
                // The DOS reticle is a white plus three pixels across.
                view.Fill(new(reticle.X - FlightScale, reticle.Y, FlightScale * 3, FlightScale), SKColors.White);
                view.Fill(new(reticle.X, reticle.Y - FlightScale, FlightScale, FlightScale * 3), SKColors.White);
            }
            else
            {
                view.Line(reticle.X - 13, reticle.Y, reticle.X + 13, reticle.Y, Brass);
                view.Line(reticle.X, reticle.Y - 13, reticle.X, reticle.Y + 13, Brass);
            }
            view.Text(Ui("SetSpeed", flight.Speed), plot.X + 12, plot.Y + 23, Brass);
            return;
        }

        var images = art.Flight ?? throw new InvalidDataException("Missing Ultima I flight artwork.");
        var (column, rowIndex) = flight.SectorPosition;
        var sector = flight.InspectSector(column, rowIndex);
        if (flight.PlanetPosition is { } planet)
            view.FlightPlanet(Project(planet), FlightScale);
        if (sector.Star is { } star)
            view.FlightStar(Project(star), FlightScale, IigsStarPhase);
        if (sector.Station is { } station)
            view.FlightStation(Project(station), FlightScale, IigsStationLit);
        foreach (var ship in sector.Vessels)
            view.FlightShip(ship, SpriteOrigin(ship.Position), FlightScale, IigsFlame(flight, ship));
        Label(flight.PlanetPosition, "Planet", images.Planet);
        Label(sector.Star, "Star", images.Star);
        Label(sector.Station, "Station", images.Station);

        Point Project((int X, int Y) point) =>
            new(plot.X + point.X * FlightScale, plot.Y + point.Y * FlightScale);

        Point SpriteOrigin((int X, int Y) point) =>
            Project((point.X - point.X % Ultima1DosFlightArt.Alignment, point.Y));

        void Label((int X, int Y)? item, string name, Ultima1IndexedArt image)
        {
            if (item is { } coordinates)
            {
                var position = Project(coordinates);
                view.Text(Ui(name), position.X + image.Width * FlightScale + 7, position.Y + 15, Muted);
            }
        }
    }

    private void DrawSectorScan(Ultima1SpaceFlight flight, Rectangle plot)
    {
        const int pitch = 36;
        for (var row = 0; row < Ultima1SpaceFlight.SectorCount; row++)
        for (var column = 0; column < Ultima1SpaceFlight.SectorCount; column++)
        {
            var sector = flight.InspectSector(column, row);
            var cell = new Rectangle(plot.X + 22 + pitch * column, plot.Y + 18 + pitch * row, pitch - 2, pitch - 2);
            var current = (column, row) == flight.SectorPosition;
            view.Frame(cell, Panel);
            if (current)
                Outline(cell, Brass);
            var symbol = sector.Enemies > 0 ? sector.Enemies.ToString() :
                sector.Station is not null ? "□" : sector.Star is not null ? "●" : "·";
            view.Text(symbol, cell.Center.X - view.Measure(symbol) / 2, cell.Center.Y + 5,
                sector.Enemies > 0 ? Contact : Ink);
        }
        DrawText(Ui("ScanLegend"), plot.X + 307, plot.Y + 50, 268);
    }

    private void DrawFlightStatus(Ultima1SpaceFlight flight, Rectangle plot)
    {
        view.Frame(plot, Panel);
        string[] lines =
        [
            Ui("EnemiesDestroyed", flight.Character.EnemyVesselsDestroyed),
            Ui("SpaceRank", Ui(flight.IsSpaceAce ? "SpaceAce" : "Pilot")),
            Ui("Experience") + "  " + (short)flight.Character.Experience,
            Ui("Coin") + "  " + (short)flight.Character.Coin,
            Ui("FlightDrift", flight.Drift.X, flight.Drift.Y)
        ];
        for (var line = 0; line < lines.Length; line++)
            view.Text(lines[line], plot.X + 12, plot.Y + 29 + line * 29);
    }

    private void DrawMondain(Ultima1SurfaceClient play, Ultima1MondainEncounter encounter, bool changedPage)
    {
        Header(Ui(encounter.Stage switch
        {
            Ultima1MondainStage.Arrival => "TimeTravel",
            Ultima1MondainStage.EndingImage or Ultima1MondainStage.Complete => "Ending",
            _ => "Chamber"
        }), encounter.Character.Name);

        var character = encounter.Character;
        var scene = encounter.Stage;
        DrawOptions(play.Choices());
        if (scene is Ultima1MondainStage.EndingImage or Ultima1MondainStage.Complete)
        {
            var textTop = DrawIigsEnding() ?? DrawDosEnding();
            DrawText(string.Join("\n", encounter.SceneLines.Select(line => line.Text)), Margin, textTop, MapWidth);
            if (scene == Ultima1MondainStage.Complete)
                Add(new(Sidebar + 24, 157, 240, 42), Ui("ClosePreview"), Exit, pad ? null : Ui("EscapeKey"));
            return;
        }

        var panel = new Rectangle(Margin, MapTop, MapWidth, MapHeight);
        if (scene is Ultima1MondainStage.Arrival or Ultima1MondainStage.Defeat)
        {
            var lines = encounter.SceneLines.Select(line => line.Text).ToList();
            if (encounter.ContinuePrompt is { } prompt)
                lines.Add(prompt);
            DrawMessages(lines, panel, changedPage, fromTop: true);
            if (encounter.ShowArrivalGems)
            {
                SKColor[] gems = [Contact, new(115, 192, 144), new(111, 160, 227), Ink];
                for (var i = 0; i < gems.Length; i++)
                    view.Disc(new(panel.X + 23 + 25 * i, panel.Bottom + 20), 6, gems[i]);
            }
            return;
        }

        if (play.ZtatsPage is not null)
        {
            DrawMessages(play.PromptLines(), new(Margin, MapTop, MapWidth, 506), changedPage, fromTop: true);
            return;
        }

        view.Frame(panel, OverlayBackground);
        const int tile = 32;
        for (var row = 0; row < Ultima1MondainEncounter.Height; row++)
        for (var col = 0; col < Ultima1MondainEncounter.Width; col++)
            if (encounter.TryGetFrame((col, row), out var frame))
                view.ChamberTile(frame, new(panel.X + col * tile, panel.Y + row * tile, tile, tile));

        DrawStatus(character.HitPoints, character.Food, character.Experience, character.Coin);
        var messageBox = new Rectangle(Margin, 473, MapWidth, 153);
        if (scene == Ultima1MondainStage.Victory)
            DrawMessages(encounter.SceneLines.Select(line => line.Text), messageBox, changedPage, fromTop: true);
        else
            DrawPlayMessages(play, messageBox, changedPage);
        if (play.UsesDirections)
            DrawDirectionButtons();
    }
}
