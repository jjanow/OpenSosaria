namespace OpenSosaria.Core;

/// <summary>Drawing operations, the frame of the game screen, the party's window and the titles in the frame.</summary>
public sealed partial class Ultima5Session
{
    private const int ScreenRight = 319, ScreenBottom = 199, PartyLeft = 192, PartyRight = 311;
    /// <summary>Glyphs of the letters' font: corners of the frame, title ends, the active player's mark.</summary>
    private const byte TopLeftCorner = 0x7B, TopRightCorner = 0x7C, BottomLeftCorner = 0x7D, TitleRight = 1, TitleLeft = 2, ActiveMark = 0x1A;
    private int penX, penY;

    private void Draw(Ultima5Drawing operation, params int[] numbers) =>
        Report(new Ultima5DrawEvent(operation, numbers) { IsInShow = State.Location == HoldsShow });

    /// <summary>Routine 0a70.</summary>
    private void SetColour(int colour)
    {
        DrawingColour = colour & (HasFourColours ? 3 : 15);
        Draw(Ultima5Drawing.Colour, DrawingColour);
    }

    private static int ClampX(int x) => Math.Clamp(x, 0, ScreenRight);
    private static int ClampY(int y) => Math.Clamp(y, 0, ScreenBottom);

    /// <summary>Fills a rectangle, or turns its colours over (routines 0aa6, 0b86).</summary>
    private void Fill(int left, int top, int right, int bottom) => Area(left, top, right, bottom, 0);
    private void TurnOver(int left, int top, int right, int bottom) => Area(left, top, right, bottom, 1);
    private void Area(int left, int top, int right, int bottom, int inverts) => Draw(Ultima5Drawing.Area,
        ClampX(Math.Min(left, right)), ClampY(Math.Min(top, bottom)), ClampX(Math.Max(left, right)), ClampY(Math.Max(top, bottom)), inverts);

    /// <summary>Shows a rectangle of a page on the other (routine 0ace).</summary>
    private void CopyArea(int from, int left, int top, int right, int bottom) => Draw(Ultima5Drawing.CopyArea,
        ClampX(left), ClampY(top), ClampX(right), ClampY(bottom), from);

    private void CopyPage(int from, int to) => Draw(Ultima5Drawing.CopyPage, from, to);
    /// <summary>Chooses the page that is drawn on (routine 0c22).</summary>
    private void SelectPage(int page) => Draw(Ultima5Drawing.Page, page);

    /// <summary>A line (routine 0b10), and one from its end (0f90).</summary>
    private void Line(int fromX, int fromY, int toX, int toY)
    {
        (penX, penY) = (toX, toY);
        if (fromY == toY)
        {
            if (fromX == toX)
                Draw(Ultima5Drawing.Point, fromX, fromY);
            else
                Draw(Ultima5Drawing.Row, ClampX(Math.Min(fromX, toX)), ClampY(fromY), ClampX(Math.Max(fromX, toX)));
        }
        else if (fromX == toX)
            Draw(Ultima5Drawing.Column, ClampX(fromX), ClampY(Math.Min(fromY, toY)), ClampY(Math.Max(fromY, toY)));
        else
            Draw(Ultima5Drawing.Line, fromX, fromY, toX, toY);
    }

    private void LineTo(int x, int y) => Line(penX, penY, x, y);

    /// <summary>A level or an upright line that leaves the end of the last line alone (routines 0c9c, 0cf2).</summary>
    private void DrawRow(int left, int row, int right) => Draw(Ultima5Drawing.Row, left, row, right);
    private void DrawColumn(int column, int top, int bottom) =>
        Draw(Ultima5Drawing.Column, column, Math.Min(top, bottom), Math.Max(top, bottom));

    /// <summary>One tile over the view (routine 10e0). <see cref="ObjectTiles"/> is added for the second 256.</summary>
    private void DrawTile(int row, int column, int tile) => Draw(Ultima5Drawing.Tile, (byte)row << 8 | (byte)column, tile);
    internal const int ObjectTiles = 0x100;

    /// <summary>A tile appears bit by bit while the view moves on (routine 1068).</summary>
    private void DissolveTile(int row, int column, int tile)
    {
        const int steps = 0x100, betweenRedraws = 8;
        for (var step = 0; step < steps;)
        {
            Draw(Ultima5Drawing.Dissolve, column, row, tile, step++, 1);
            Draw(Ultima5Drawing.Dissolve, column, row, tile, step++, 1);
            if (step < steps && step % betweenRedraws == 0)
                Redraw();
        }
    }

    /// <summary>Clears the screen and draws the frame of the game (routine 637e).</summary>
    internal void DrawFrame()
    {
        Report(new Ultima5SceneEvent(Ultima5Scene.Frame, 0));
        SetColour(Black);
        Fill(0, 0, ScreenRight, ScreenBottom);
        SetColour(Blue);
        Fill(0, 0, ScreenRight, 6);
        Fill(0, 185, 191, 191);
        Fill(0, 0, 6, 191);
        Fill(185, 0, 191, 191);
        Fill(313, 0, ScreenRight, 87);
        Fill(192, 80, 312, 87);
        Fill(192, 57, 312, 63);
        Current.Colour = Blue;
        MoveCursor(0, 0);
        Put(TopLeftCorner);
        MoveCursor(0, 39);
        Put(TopRightCorner);
        MoveCursor(23, 0);
        Put(BottomLeftCorner);
        SetColour(White);
        Line(7, 7, 7, 184);
        LineTo(184, 184);
        LineTo(184, 7);
        LineTo(7, 7);
        Line(191, 191, 191, 87);
        LineTo(ScreenRight, 87);
        Line(191, 7, 312, 7);
        LineTo(312, 56);
        LineTo(191, 56);
        LineTo(191, 7);
        Line(191, 63, 312, 63);
        LineTo(312, 80);
        LineTo(191, 80);
        LineTo(191, 63);
        Current.Colour = White;
        Report(new Ultima5SceneEvent(Ultima5Scene.Frame, 1));
    }

    /// <summary>The ends of a title in the frame (routines 4c2a, 4cce). They keep the writing colours.</summary>
    private void OpenTitle()
    {
        var (x, y) = PutTitleEnd(TitleLeft, out var restore);
        Line(x, y, x + 5, y + 3);
        Line(x + 5, y + 4, x, y + 7);
        restore();
    }

    private void CloseTitle()
    {
        var (x, y) = PutTitleEnd(TitleRight, out var restore);
        Line(x + 7, y, x + 2, y + 3);
        Line(x + 2, y + 4, x + 7, y + 7);
        restore();
    }

    private (int X, int Y) PutTitleEnd(byte glyph, out Action restore)
    {
        var window = Current;
        var (colour, ground) = (window.Colour, window.Ground);
        restore = () => (window.Colour, window.Ground) = (colour, ground);
        var place = ((window.Left + window.Column) * CellSize, (window.Top + window.Row) * CellSize);
        (window.Colour, window.Ground) = (Blue, Black);
        Put(glyph);
        SetColour(White);
        return place;
    }

    /// <summary>A title in the middle of the party window's upper edge (routine 4e50), and the plain edge (4e20).</summary>
    private void ShowTitle(string title)
    {
        var column = 30 - title.Length / 2;
        var left = column * CellSize;
        var right = (title.Length + column + 2) * CellSize;
        SetColour(Blue);
        Fill(PartyLeft, 0, left, 6);
        Fill(right, 0, PartyRight, 6);
        SetColour(White);
        DrawRow(PartyLeft, 7, left);
        DrawRow(right, 7, PartyRight);
        WriteTitle(0, column, () => Print(title));
    }

    private void ClearTitle()
    {
        SetColour(Blue);
        Fill(PartyLeft, 0, PartyRight, 6);
        SetColour(White);
        DrawRow(PartyLeft, 7, PartyRight);
    }

    private void WriteTitle(int row, int column, Action write)
    {
        var window = WindowNumber;
        SelectWindow(WholeScreen);
        MoveCursor(row, column);
        OpenTitle();
        write();
        CloseTitle();
        SelectWindow(window);
    }

    /// <summary>One character as a title under the party (routine 4dea).</summary>
    private void ShowLowerMark(byte code) => WriteTitle(10, 30, () => Put(code));

    /// <summary>The plain edge under the party's window (routine 4daa).</summary>
    private void ClearLowerMark()
    {
        const int left = 0xF0, right = 0x107;
        SetColour(Blue);
        Fill(left, 81, right, 86);
        SetColour(White);
        DrawRow(left, 80, right);
        DrawRow(left, 87, right);
    }

    /// <summary>Joins the two parts of the party's window for a page or a list (routine 4efc).</summary>
    private void OpenMiddleEdge()
    {
        SetColour(White);
        DrawColumn(PartyLeft - 1, 56, 63);
        DrawColumn(PartyRight + 1, 56, 63);
        SetColour(Black);
        Fill(PartyLeft, 56, PartyRight, 63);
    }

    /// <summary>The plain edge between the party's names and its goods (routine 4f3c).</summary>
    private void DrawMiddleEdge()
    {
        SetColour(Blue);
        Fill(191, 57, 312, 62);
        SetColour(White);
        DrawRow(PartyLeft, 56, PartyRight);
        DrawRow(PartyLeft, 63, PartyRight);
    }

    /// <summary>Turns a member's line over (routine 2a28).</summary>
    private void TurnMemberOver(int member)
    {
        SetColour(White);
        TurnOver(PartyLeft, member * CellSize + 8, PartyRight, member * CellSize + 15);
    }

    private void FillLine(int upTo)
    {
        while (Current.Column < upTo)
            Put((byte)' ');
    }

    /// <summary>A member's line (routine 2726): name, mark of the active player, hit points and status.</summary>
    private void ShowMember(int index)
    {
        const int nameWidth = 9, lineWidth = 15;
        MoveCursor(index, 0);
        if (index >= State.PartyCount)
        {
            for (var i = 0; i < lineWidth; i++)
                Put((byte)' ');
            return;
        }
        var character = State.Character(index);
        var isActing = State.Acting != None && IsMember(Actor(State.Acting), index);
        if (State.IsInFight && isActing)
            Put(Invert);
        Print(character.Name);
        for (var i = character.Name.Length; i < nameWidth; i++)
            Put((byte)' ');
        if (index != State.ActivePlayer)
            Put((byte)' ');
        else if (character.Status is Ultima5Character.Dead or Ultima5Character.Asleep)
        {
            Put((byte)' ');
            State.ActivePlayer = None;
        }
        else
            Put(ActiveMark);
        PrintNumber(character.HitPoints, 4);
        if (!State.IsInFight)
        {
            Put(character.Status);
            return;
        }
        // The letter C is for one that is charmed.
        const Ultima5ActorFlags mask = Ultima5ActorFlags.Member | Ultima5ActorFlags.Foe | Ultima5ActorFlags.Gone | Ultima5ActorFlags.Charmed;
        var own = Actor(index);
        Put((own.Flags & mask) == (Ultima5ActorFlags.Member | Ultima5ActorFlags.Charmed) && own.Number == index ? (byte)'C' : character.Status);
        if (isActing)
            Put(Invert);
    }

    internal const byte None = 0xFF;
    internal Ultima5Actor Actor(int index) => State.Actor(index);
    private static bool IsMember(Ultima5Actor actor, int member) => actor.IsMember && actor.Number == member;

    /// <summary>The gold (routine 2884).</summary>
    private void ShowGold()
    {
        var window = WindowNumber;
        SelectWindow(PartyWindow);
        MoveCursor(7, 8);
        foreach (var limit in (ReadOnlySpan<int>)[1000, 100, 10])
            if (State.Gold < limit)
                Put((byte)' ');
        PrintText("gold");
        PrintNumber(State.Gold, 1);
        FillLine(15);
        SelectWindow(window);
    }

    /// <summary>The party, its goods, the date and the spell at work (routine 2900).</summary>
    internal void ShowParty()
    {
        SelectWindow(PartyWindow);
        for (var i = 0; i < Ultima5State.PartySize; i++)
            ShowMember(i);
        MoveCursor(7, 0);
        PrintText("food");
        PrintNumber(State.Food, 1);
        FillLine(8);
        if (!State.IsInFight && IsShip(State.Vehicle))
        {
            PrintText("hull");
            PrintNumber(State.Object(0).Quality, 1);
            if (State.Object(0).Quality < 10)
                Put((byte)' ');
        }
        else
            ShowGold();
        PrintText("date");
        if (State.Month < 10 && State.Day < 10)
            Put((byte)' ');
        PrintNumber(State.Month, 1);
        Put((byte)'-');
        PrintNumber(State.Day, 1);
        Put((byte)'-');
        PrintNumber(State.Year, 3, '0');
        FillLine(15);
        MoveCursor(6, 6);
        if (State.Aura == 0)
            DrawMiddleEdge();
        else
        {
            OpenTitle();
            Put(State.Aura);
            CloseTitle();
        }
        SelectWindow(MessageWindow);
        Report(new Ultima5WorkEvent(Ultima5Work.Party));
    }

    /// <summary>A ship, with its sails up or down.</summary>
    internal static bool IsShip(byte tile) => (tile & 0xF8) == 0x20;

    /// <summary>The wind's name in the lower frame, or the plain frame below the ground (routine 2e96).</summary>
    /// <param name="direction">The new wind, or -1 to show the present one.</param>
    internal void SetWind(int direction)
    {
        if (direction != -1)
            (State.Wind, State.SailTurns) = ((byte)direction, 0);
        if (State.Location is >= FirstDungeon or SunlessPlace)
            return;
        if (State.IsUnderground)
        {
            SetColour(White);
            Line(48, 184, 152, 184);
            SetColour(Blue);
            Fill(48, 185, 152, 191);
            return;
        }
        SelectWindow(WholeScreen);
        MoveCursor(23, 6);
        OpenTitle();
        if (State.Wind <= 4)
            Print(text["wind", State.Wind]);
        PrintText("winds");
        CloseTitle();
        SelectWindow(MessageWindow);
    }

    /// <summary>Ararat in the Underworld, where there is neither sun nor wind.</summary>
    internal const byte SunlessPlace = 0x19;

    /// <summary>The sun and the moons in the upper frame (routine 4a84).</summary>
    internal void ShowSky()
    {
        const int width = 12;
        const byte sun = 0x2A;
        if (State.Location >= FirstDungeon)
            return;
        var sky = new byte[width];
        Array.Fill(sky, (byte)' ');
        var window = WindowNumber;
        SelectWindow(WholeScreen);
        Font = Runes;
        Stand(17 - State.Hour, sun);
        State.Trammel = rules.MoonPhases[State.Day * 2];
        Stand(Wrapped(8 - State.Hour), State.Trammel);
        State.Felucca = rules.MoonPhases[State.Day * 2 + 1];
        Stand(Wrapped(2 - State.Hour), State.Felucca);
        MoveCursor(0, 6);
        if (State.Location == SunlessPlace || State.IsUnderground)
        {
            SetColour(Blue);
            Fill(40, 0, 152, 6);
            SetColour(White);
            Line(40, 7, 152, 7);
        }
        else
        {
            foreach (var body in sky)
            {
                Current.Colour = body == sun ? Yellow : Grey;
                Put(body);
            }
            Current.Colour = White;
        }
        SelectWindow(window);
        Font = Letters;

        static int Wrapped(int place) => place < -width ? place + 24 : place;
        void Stand(int place, byte body)
        {
            if (place is >= 0 and < width)
                sky[place] = body;
        }
    }

    /// <summary>Blanks the wide title of the upper frame (routine 4be8).</summary>
    private void ClearSky()
    {
        if (State.Location != SunlessPlace && !State.IsUnderground)
            WriteTitle(0, 5, () => PrintText("sky-blank"));
    }

    /// <summary>The view trembles and breaks up (routine 3072).</summary>
    internal void ShakeView()
    {
        // The FM Towns display knows the tremor by its two rows, which no other scroll has.
        const int times = 8, left = 8, right = 0xB7, first = 8, end = 0xB4, stripe = 4, between = 3, rows = 2;
        CopyPage(0, 1);
        SelectPage(1);
        for (var i = 0; i < times; i++)
        {
            Cue(Ultima5Cue.Thunder);
            for (var y = first; y < end; y += between)
                Step(() => Draw(Ultima5Drawing.Scroll, left, y, right, y + stripe, -rows));
            for (var y = first; y < end; y += between)
                Step(() => CopyArea(1, left, y, right, y + stripe));
            Cue(Ultima5Cue.Thunder);
            for (var y = end - 1; y >= first; y -= between)
                Step(() => Draw(Ultima5Drawing.Scroll, left, y, right, y + stripe, rows));
            for (var y = end - 1; y >= first; y -= between)
                Step(() => CopyArea(1, left, y, right, y + stripe));
        }
        SelectPage(0);
        EndTone();

        void Step(Action draw)
        {
            draw();
            StartTone(Random.Next(0x96, 0x13));
        }
    }
}
