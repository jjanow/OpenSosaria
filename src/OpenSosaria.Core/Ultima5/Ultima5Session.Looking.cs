namespace OpenSosaria.Core;

/// <summary>Look: at things, wells, fountains, the sky, clocks and signs (overlay LOOKOBJ). See docs/re/ultima5/looking.md.</summary>
public sealed partial class Ultima5Session
{
    private const byte MarbleCrystalTile = 0x29, TelescopeTile = 0x59, SignTile = 0xA0, WantedTile = 0xA4, GraveTile = 0x89, StoneTile = 0x8A, SignpostTile = 0xF8;
    private const string Descriptions = "LOOK2.DAT", Signs = "SIGNS.DAT";

    /// <summary>The command (routine ac2c).</summary>
    internal async Task Look()
    {
        const int hardest = 30;
        if (!await ChooseDirection())
            return;
        int x = State.X + State.StepX, y = State.Y + State.StepY;
        var tile = State.Cell(y, x);
        var thing = FindObject(x, y, State.Floor);
        if (tile == MarbleCrystalTile)
        {
            var actor = await ChooseActor();
            if (actor == NoMember)
                return;
            if (Random.Next(hardest, 1) < State.Character(actor).Intelligence)
            {
                PrintText("crystal-vision");
                await ViewGem(State.Y, State.X);
                return;
            }
            PrintText("crystal-death");
            Hurt(actor, 1);
            ShowParty();
            return;
        }
        PrintText("look-see");
        if (thing != 0)
        {
            Describe(thing + 0x100);
            if (Current.Column != 0)
                Put(NewLine);
        }
        else if (tile is SignTile or WantedTile or GraveTile or StoneTile or SignpostTile)
        {
            PrintText("look-line");
            await ReadSign(x, y);
        }
        else
            await LookAtCell(x, y, tile);
    }

    /// <summary>The name of a tile, or of a thing from 100 on (routines a290 and a934).</summary>
    private void Describe(int number)
    {
        var file = files.Read(Descriptions);
        Print(TextAt(file, BitConverter.ToUInt16(file, number * 2)));
    }

    private static string TextAt(byte[] file, int offset)
    {
        var end = Array.IndexOf(file, (byte)0, offset);
        return System.Text.Encoding.Latin1.GetString(file, offset, (end < 0 ? file.Length : end) - offset);
    }

    /// <summary>What is in a cell (routine a792). Parts of a large thing lead to the part that says what it is.</summary>
    private async Task LookAtCell(int x, int y, byte tile)
    {
        const byte partBelow = 0xE0, partLeft = 0xE1, partRight = 0xE2, keep = 0xDE, dungeon = 0xDF;
        while (tile is partBelow or partLeft or partRight)
        {
            (x, y) = tile switch
            {
                partBelow => (x, y - 1),
                partLeft => (x + 1, y),
                _ => (x - 1, y)
            };
            tile = State.Cell(y, x);
        }
        switch (tile)
        {
            case TelescopeTile:
                await LookAtSky();
                return;
            case WellTile:
                await WishAtWell();
                return;
            case >= 0xD8 and <= 0xDB:
                await DrinkFromFountain();
                return;
        }
        Describe(tile);
        switch (tile)
        {
            case 0xFA or 0xFB:
                var hour = State.Hour % 12;
                PrintNumber(hour == 0 ? 12 : hour, 1);
                Put((byte)':');
                PrintNumber(State.Minute, 2, '0');
                PrintText(State.Hour < 12 ? "clock-am" : "clock-pm");
                break;
            case keep:
                if (State.Location switch { 0x1E => "keep-truth", 0x1F => "keep-love", 0x20 => "keep-courage", _ => null } is { } principle)
                    PrintText(principle);
                break;
            case dungeon:
                // The dungeons are told by their column alone.
                if (x switch
                {
                    0x3A => "shame", 0x48 => "destard", 0x5B => "despise", 0x7E => "wrong", 0x80 => "doom", 0x9C => "covetous", 0xEF => "hythloth", 0xF0 => "deceit",
                    _ => null
                } is { } name)
                    PrintText("entrance-" + name);
                break;
            default:
                if (Current.Column != 0)
                    Put(NewLine);
                break;
        }
    }

    /// <summary>A coin for a wish (routine a2d2). In two towns a wish for a horse, or for what has horses under its hood, comes true.</summary>
    private async Task WishAtWell()
    {
        const byte paws = 0x16, empathAbbey = 0x1F, horse = 0x10;
        const int longest = 12, wishes = 6;
        PrintText("well");
        if (!await AskYesNo("well-yes", "well-no") || State.Gold == 0)
            return;
        PrintText("well-wish");
        State.Gold--;
        var wish = await ReadLine(longest);
        if (wish == "")
            PrintText("well-nothing");
        else if (!Enumerable.Range(0, wishes).Any(number => FindText(wish, text[$"wish-{number}"]) >= 0))
            PrintText("well-unknown");
        else if (State.Location is not (paws or empathAbbey))
            PrintText("well-denied");
        else
        {
            PrintText("well-granted");
            Noise(2000, 3000, 10);
            SetObject(FindFreeObject(), horse, horse, (byte)(State.X + 1), State.Y, State.Floor, 0);
        }
    }

    /// <summary>A fountain refreshes, and no more (routine a3f2).</summary>
    private async Task DrinkFromFountain()
    {
        PrintText("fountain");
        PrintText("fountain-who");
        var member = await ChooseMember();
        PrintText(member == NoMember ? "fountain-nobody"
            : State.Character(member).Status is Ultima5Character.Dead or Ultima5Character.Asleep ? "fountain-unable"
            : "fountain-drinks");
    }

    /// <summary>
    /// The telescope (routine a5f6). By day the sun hurts. By night it shows the stars, the planets, and over which of them the
    /// Shadowlords are.
    /// </summary>
    private async Task LookAtSky()
    {
        const int sunrise = 6, sunset = 17, stars = 80, telescopeCell = 10 * 32 + 5, rows = 11, planets = 8, shadowlords = 3;
        if (State.Hour is >= sunrise and <= sunset)
        {
            PrintText("telescope-sun");
            if (State.ActivePlayer == None && FindFirstAble() == 0)
                State.ActivePlayer = (byte)State.StepX;
            // [?] With nobody able to look the program hurts what is behind the last member in memory.
            if (State.ActivePlayer != None)
                Hurt(State.ActivePlayer, 1);
            ShowParty();
            return;
        }
        SightChanged = 1;
        for (var row = 0; row < rows; row++)
            State.View.Slice(row * 32, rows).Fill(None);
        State.View[telescopeCell] = TelescopeTile;
        ReportView();
        SetColour(BrightBlue);
        for (var star = 0; star < stars; star++)
        {
            var x = Random.Next(0xB6, 9);
            Draw(Ultima5Drawing.Point, x, Random.Next(0xAC, 9));
        }
        for (var planet = 0; planet < planets; planet++)
        {
            var column = PlanetColumn(planet);
            DrawPlanet(rules.PlanetRows[planet], column + 1);
            for (var lord = 0; lord < shadowlords; lord++)
                if (ShadowlordPlace(lord) == planet + 1)
                    DrawFlame(rules.PlanetRows[planet], column);
        }
        PrintText("telescope-night");
        while (await ReadKey() == 0)
        {
        }
    }

    /// <summary>Planets move by a column of their orbit each day since the fifth of the fourth month of 139.</summary>
    private int PlanetColumn(int planet)
    {
        const int firstYear = 39, firstMonth = 4, firstDay = 5, months = 13, days = 28, columns = 22;
        int year = State.Year % 100, month = State.Month, day = State.Day, column = rules.PlanetStarts[planet];
        while ((year, month, day).CompareTo((firstYear, firstMonth, firstDay)) > 0)
        {
            if (--day == 0)
                (day, month) = (days, month - 1);
            if (month == 0)
                (month, year) = (months, year - 1);
            do
                column = column == 0 ? columns - 1 : column - 1;
            while (!rules.IsOnOrbit(planet, column));
        }
        return column;
    }

    private const int LastViewColumn = 0xB0;

    /// <summary>A small disc (routine a43c). What would be beyond the view is left out.</summary>
    private void DrawPlanet(int row, int column)
    {
        SetColour(White);
        int x = column * CellSize, y = row * CellSize;
        Draw(Ultima5Drawing.Point, x + 6, y + 8);
        for (var down = 7; down < 10; down++)
            for (var right = 0; right < 3; right++)
                if (x + right <= LastViewColumn)
                    Draw(Ultima5Drawing.Point, x + right + 7, y + down);
        if (x < 0xAE)
            Draw(Ultima5Drawing.Point, x + 10, y + 8);
    }

    /// <summary>A red flame over a planet where a Shadowlord is (routine a4dc).</summary>
    private void DrawFlame(int row, int column)
    {
        ReadOnlySpan<(int Right, int Top, int Bottom)> flame = [(5, 10, 12), (6, 10, 12), (7, 8, 12), (8, 8, 12), (9, 6, 10), (10, 6, 10), (11, 5, 8), (12, 5, 7)];
        SetColour(Red);
        int x = column * CellSize, y = row * CellSize;
        foreach (var (right, top, bottom) in flame)
            if (right < 8 ? x > 2 : x + right <= LastViewColumn + 7)
                DrawColumn(x + right, y + top, y + bottom);
    }

    /// <summary>
    /// Reads the sign in a cell (routine aa74), by the list that begins with the location's own signs. The program
    /// does not look at the location, so there a sign of a later one in the same 2000 bytes counts as well.
    /// </summary>
    private async Task ReadSign(int x, int y)
    {
        const byte yew = 4, posterX = 0x11, posterY = 0x15;
        if (State.Location == yew && State.Floor == 0 && x == posterX && y == posterY)
        {
            ShowWantedPoster();
            return;
        }
        const int recordHeader = 4, readAtOnce = 2000;
        var file = files.Read(Signs);
        int at = BitConverter.ToUInt16(file, State.Location * 2);
        if (at == 0)
        {
            ShowPlainSign();
            return;
        }
        var end = Math.Min(at + readAtOnce, file.Length);
        while (file[at + 1] != State.Floor || file[at + 2] != (byte)x || file[at + 3] != (byte)y)
        {
            at += recordHeader;
            while (at < end && file[at] != 0)
                at++;
            // Past what was read the program goes on through other memory. It is taken as the end here.
            if (++at + recordHeader >= end || !rules.PlaysAsProgram && file[at] != State.Location)
            {
                ShowPlainSign();
                return;
            }
        }
        at += recordHeader;
        // A sign that is only a new line has the text of the next sign in the file.
        while (file[at] == NewLine)
            at += recordHeader + 2;
        for (; file[at] != 0; at++)
            await WriteOnSign(file[at]);
        Font = Letters;
        if (Current.Column != 0)
            Put(NewLine);
    }

    /// <summary>One character of a sign (from routine a988): runes below 80, letters above, and marks for borders and for a pause.</summary>
    private async Task WriteOnSign(byte code)
    {
        const byte firstLine = 0x29, lastLine = 0x31, post = 0x26, otherPost = 0x27, postRune = 0x6C, waits = 0x0D;
        Font = code < 0x80 ? Runes : Letters;
        switch (code)
        {
            case post or otherPost:
                Put(postRune);
                break;
            case >= firstLine and <= lastLine:
                foreach (var rune in text["sign-line", code - firstLine])
                    Put((byte)rune);
                break;
            case waits:
                Font = Letters;
                await ReadCommandKey(Ultima5Input.AnyKey);
                break;
            default:
                Put((byte)(code & 0x7F));
                break;
        }
    }

    private void ShowPlainSign()
    {
        Font = Runes;
        PrintText("sign-plain-0");
        PrintText("sign-plain-1");
        Font = Letters;
    }

    /// <summary>The poster with the first three members' names.</summary>
    private void ShowWantedPoster()
    {
        const int names = 3, right = 14, middle = 7;
        InRunes("poster-top");
        PrintText("poster-wanted");
        InRunes("poster-side-0");
        InRunes("poster-side-1", right);
        for (var member = 0; member < names; member++)
        {
            if (member < State.PartyCount)
            {
                var name = State.Character(member).Name;
                Font = Letters;
                MoveCursor(Current.Row, middle - name.Length / 2);
                Print(name);
            }
            InRunes("poster-side-2", right);
        }
        InRunes("poster-side-3", right);
        PrintText("poster-reward");
        InRunes("poster-bottom");

        void InRunes(string name, int column = -1)
        {
            Font = Runes;
            if (column >= 0)
                MoveCursor(Current.Row, column);
            PrintText(name);
            Font = Letters;
        }
    }
}
