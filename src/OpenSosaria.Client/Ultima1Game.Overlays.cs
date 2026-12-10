using System.Globalization;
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
        // The Vitesse Ztats and scan pages appear once drawn; the flight view stays meanwhile.
        var stage = play.VitessePageDrawing ? Ultima1SpaceStage.Flight : flight.Stage;
        var heading = stage switch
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
        if (flight.ZtatsPage is not null && !play.VitessePageDrawing)
        {
            DrawMessages(play.PromptLines(), new(Margin, MapTop, MapWidth, 506), changedPage, fromTop: true);
            view.Text(flightLine, Margin + 11, 648, Brass);
            DrawOptions(play.Choices());
            DrawFlightStatus(flight, new(Sidebar, 213, SidebarWidth, 186));
            return;
        }

        view.Frame(Outside(plot), OverlayBackground);
        if (stage == Ultima1SpaceStage.SectorScan)
            DrawSectorScan(flight, plot);
        else if (flight.Stage == Ultima1SpaceStage.LiftOff)
            view.Text(Ui("Countdown", flight.Countdown), plot.X + 24, plot.Center.Y, Brass, title: true);
        else
            DrawFlightPlot(flight, plot);
        if (play.SpaceAcePanel is { } panel)
            DrawSpaceAcePanel(panel, plot);

        if (art.Iigs is null)
            DrawDosFlightStatus(flight);
        else
            view.Text(flightLine, Margin + 11, 448, Brass);
        var prompt = play.FlightPromptLine(flight);
        var countdown = flight.Stage == Ultima1SpaceStage.LiftOff ? play.CountdownLine(flight.Countdown) : null;
        // The DOS message window keeps the board line, the countdown, the lift-off line and each event (SPACE 5b4c
        // scrolls it), and so does the Vitesse one (b11f). With an older Vitesse import the panel shows only the
        // current countdown or event.
        var log = art.Iigs is null || play.UsesFlightLines;
        var lines = log
            ? [.. play.Messages, countdown, prompt]
            : new[] { countdown, play.SpaceEventLine(play.SpaceEvent), prompt };
        DrawMessages(lines.OfType<string>(), new(Margin, 473, MapWidth, 153), changedPage, fromTop: !log);
        DrawOptions(play.Choices());
        if (play.UsesDirections)
            DrawDirectionButtons();
    }

    // SPACE frames the Space Ace panel over the view (21fc: 0fbc) and prints its lines at text columns 11, 14 and 15
    // of rows 6, 8 and 10 (0fe1).
    private static readonly (int Column, int Row)[] SpaceAcePanelCells = [(11, 6), (14, 8), (15, 10)];

    // The Vitesse program draws the panel's outline in palette colour 12 from pixel (36, 34) to (284, 125) without
    // clearing inside it (0ac2c) and prints its lines at text columns 10, 13 and 14 of rows 7, 9 and 11 (07ebc).
    private static readonly (int Column, int Row)[] VitesseSpaceAcePanelCells = [(10, 7), (13, 9), (14, 11)];
    private static readonly SKColor VitesseSpaceAceOutline = new(51, 51, 255);

    private void DrawSpaceAcePanel(IReadOnlyList<string> panel, Rectangle plot)
    {
        const int cell = 8 * FlightScale;
        if (art.Iigs is not null)
        {
            float Px(int x) => plot.X + x * FlightScale;
            float Py(int y) => plot.Y + y * FlightScale;
            view.Line(Px(36), Py(34), Px(284), Py(34), VitesseSpaceAceOutline);
            view.Line(Px(284), Py(34), Px(284), Py(125), VitesseSpaceAceOutline);
            view.Line(Px(284), Py(125), Px(36), Py(125), VitesseSpaceAceOutline);
            view.Line(Px(36), Py(125), Px(36), Py(34), VitesseSpaceAceOutline);
            for (var i = 0; i < panel.Count; i++)
                view.Text(panel[i], plot.X + VitesseSpaceAcePanelCells[i].Column * cell,
                    plot.Y + (VitesseSpaceAcePanelCells[i].Row + 1) * cell, Brass);
            return;
        }
        view.Frame(new(plot.X + 9 * cell, plot.Y + 5 * cell, 13 * cell, 7 * cell), SKColors.Black);
        for (var i = 0; i < panel.Count; i++)
            view.Text(panel[i], plot.X + SpaceAcePanelCells[i].Column * cell,
                plot.Y + (SpaceAcePanelCells[i].Row + 1) * cell, Brass);
    }

    /// <summary>
    /// The DOS flight status: SPACE prints shields (06fb) and fuel (0682) in place of hits and food, light red below
    /// 100, beside experience and coin. The vessel and sector move to the sidebar.
    /// </summary>
    private void DrawDosFlightStatus(Ultima1SpaceFlight flight)
    {
        var vessel = flight.Ship;
        var character = flight.Character;
        // During the jump the counter still shows the fuel before it: SPACE spends the jump's fuel after the last frame.
        var fuel = surface?.JumpFilm?.Fuel ?? vessel.Fuel;
        DrawCounters([
            (Ui("Shields"), unchecked((ushort)vessel.Shields), true), (Ui("Fuel"), unchecked((ushort)fuel), true),
            (Ui("Experience"), character.Experience, false), (Ui("Coin"), character.Coin, false)
        ], FlightStatusTop, FlightStatusHeight);
        var sector = surface?.JumpFilm?.Sector ?? flight.SectorPosition;
        view.Text(Ui("FlightPosition", Ui(vessel.Ship.ToString()), sector.X + 1, sector.Y + 1), Sidebar, 118, Brass);
    }

    // Below the 304-pixel flight plot and its frame, above the message panel.
    private const int FlightStatusTop = MapTop + FlightHeight + 5;
    private const int FlightStatusHeight = 36;

    private void DrawFlightPlot(Ultima1SpaceFlight flight, Rectangle plot)
    {
        if (flight.View == Ultima1SpaceView.Front)
        {
            var reticle = Project(flight.Reticle);
            if (art.Iigs is null && surface?.JumpFilm is not null)
            {
                DrawDosJump(plot);
                view.Text(Ui("SetSpeed", flight.Speed), plot.X + 12, plot.Y + 23, Brass);
                return;
            }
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
                // The DOS reticle is a white cross of two five-pixel lines (1be9).
                view.Fill(new(reticle.X - 2 * FlightScale, reticle.Y, FlightScale * 5, FlightScale), SKColors.White);
                view.Fill(new(reticle.X, reticle.Y - 2 * FlightScale, FlightScale, FlightScale * 5), SKColors.White);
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
            if (art.Iigs is null)
                DrawDosEnding(encounter.SceneLines);
            else
            {
                // A Vitesse pack without its own ending shows the DOS picture in the Client layout.
                var textTop = DrawIigsEnding() ?? DrawDosEndingPicture();
                DrawText(string.Join("\n", encounter.SceneLines.Select(line => line.Text)), Margin, textTop, MapWidth);
            }
            if (scene == Ultima1MondainStage.Complete)
                Add(new(Sidebar + 24, 157, 240, 42), Ui("ClosePreview"), Exit, pad ? null : Ui("EscapeKey"));
            return;
        }

        var panel = new Rectangle(Margin, MapTop, MapWidth, MapHeight);
        if (art.Iigs is null && play.ZtatsPage is null &&
            scene is Ultima1MondainStage.Arrival or Ultima1MondainStage.Defeat or Ultima1MondainStage.Victory)
        {
            DrawDosChamberNotice(play, encounter, panel, changedPage);
            return;
        }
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

        DrawChamber(encounter, panel);
        DrawStatus(character.HitPoints, character.Food, character.Experience, character.Coin);
        var messageBox = new Rectangle(Margin, 473, MapWidth, 153);
        if (scene == Ultima1MondainStage.Victory)
            DrawMessages(encounter.SceneLines.Select(line => line.Text), messageBox, changedPage, fromTop: true);
        else
            DrawPlayMessages(play, messageBox, changedPage);
        if (play.UsesDirections)
            DrawDirectionButtons();
    }

    // The frame sits one pixel outside the 608 by 288 view, as for the outdoor map, so it never covers art.
    private void DrawChamber(Ultima1MondainEncounter encounter, Rectangle panel)
    {
        view.Frame(Outside(panel), OverlayBackground);
        const int tile = 32;
        for (var row = 0; row < Ultima1MondainEncounter.Height; row++)
        for (var col = 0; col < Ultima1MondainEncounter.Width; col++)
            if (encounter.TryGetFrame((col, row), out var frame))
                view.ChamberTile(frame, new(panel.X + col * tile, panel.Y + row * tile, tile, tile));
    }

    /// <summary>
    /// The DOS time-machine panels, defeat and victory notices: MONDAIN clears a box over what the view shows
    /// (the outdoor map before the chamber, the chamber after) and prints each line at its text cell.
    /// </summary>
    private void DrawDosChamberNotice(Ultima1SurfaceClient play, Ultima1MondainEncounter encounter, Rectangle panel,
        bool changedPage)
    {
        var arrival = encounter.Stage == Ultima1MondainStage.Arrival;
        if (arrival)
            DrawSurfaceMap(play, play.Session, panel);
        else
            DrawChamber(encounter, panel);

        var (screen, scale) = DosScreen(panel);
        view.DosTextBox(screen, scale, arrival ? Ultima1DosChamberScreen.PanelBox : Ultima1DosChamberScreen.NoticeBox,
            Ultima1DosChamberScreen.OutlineColor);
        foreach (var line in encounter.SceneLines)
            view.DosCells(screen, scale, line.Column, line.Row, line.Text, Ultima1DosChamberScreen.TextColor);
        if (encounter.ShowArrivalGems)
            for (var gem = 0; gem < Ultima1DosChamberScreen.GemColors.Length; gem++)
                view.DosDiamond(screen, scale, Ultima1DosChamberScreen.GemColumn(gem), Ultima1DosChamberScreen.GemRow,
                    Ultima1DosChamberScreen.GemColors[gem]);

        var character = encounter.Character;
        DrawStatus(character.HitPoints, character.Food, character.Experience, character.Coin);
        var messageBox = new Rectangle(Margin, 473, MapWidth, 153);
        // The original keeps the command lines (and the defeat announcement) in its message window under the box.
        if (encounter.ContinuePrompt is { } prompt)
            DrawMessages([.. play.Messages, prompt], messageBox, changedPage, fromTop: false);
        else
            DrawMessages(play.Messages, messageBox, changedPage, fromTop: false);
    }

    /// <summary>The Client position of the DOS screen's top-left pixel when the view (8, 8) fills the panel.</summary>
    internal static (Point Screen, int Scale) DosScreen(Rectangle view)
    {
        var scale = view.Width / DosViewWidth;
        return (new(view.X - DosViewLeft * scale, view.Y - DosViewTop * scale), scale);
    }

    private const int DosViewLeft = 8;
    private const int DosViewTop = 8;
    private const int DosViewWidth = 304;

    internal static Rectangle Outside(Rectangle art) => new(art.X - 1, art.Y - 1, art.Width + 2, art.Height + 2);
}
