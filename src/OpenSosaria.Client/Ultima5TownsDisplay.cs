using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Shows Ultima V as its English edition for the FM Towns does. The game reports for the DOS edition's screen, and this places it on
/// the machine's: each pixel becomes a square of four, with tiles, letters and pictures of their own. The title, the introduction,
/// the creation of a character and the ending are drawn as this edition has them. See docs/re/ultima5/fmtowns-screen.md.
/// </summary>
internal sealed class Ultima5TownsDisplay : IUltima5Display
{
    /// <summary>The first row of the DOS edition's screen, and that of the title's menu, which stands a line lower.</summary>
    internal const int TextTop = 64, MenuTop = TextTop + Letter;
    private const int Letter = Ultima5TownsScreen.LetterSize, Cell = Ultima5Screen.CellSize, Scale = 2;
    private const int ViewLeft = 16, ViewTop = 80, ShowTop = 112;
    /// <summary>The DOS edition's view, between the lines of its frame.</summary>
    private const int InnerFirst = 8, InnerEnd = 184;
    private const byte Black = Ultima5TownsScreen.Black, Grey = Ultima5TownsScreen.Grey, Blue = Ultima5TownsScreen.Blue, White = Ultima5TownsScreen.White;
    private const string TitlePicture = "ULT5_MEN", LetterA = "A", Production = "PRODUCTI", LastPicture = "ENDSC", LastPage = "U5_64";
    private const byte DosBlue = 1, TopLeftCorner = 0x7B, FrameSide = 0x7F, FirstCursor = 5, CursorFrames = 4;

    private enum Mode
    {
        /// <summary>The DOS edition's screen with this one's letters, where nothing else is known.</summary>
        Plain,
        Opening, Title, Acknowledgements, Name,
        /// <summary>The windows of the transfer from Ultima IV.</summary>
        Transfer,
        /// <summary>A page of the introduction, the creation or the ending: only its turning is taken from the session.</summary>
        Page,
        Certificate, Game
    }

    private readonly Ultima5TownsArt art;
    private readonly Func<string, Ultima5TownsPicture> load;
    private readonly byte[]? machineLetters;
    private readonly Ultima5Display dos;
    private readonly Random random;
    private readonly Dictionary<string, Ultima5TownsPicture> pictures = [];
    private Ultima5TownsScreen screen;
    private Mode mode;
    private byte colour;
    private Ultima5TownsScreen.Pen pen;
    private int flame, cursor;
    private bool drawsFrame, isInDungeon, dungeonTitle, asksSex;
    /// <summary>What the session's next turning of the page shows, and what a key shows before the session gets one.</summary>
    private Action? nextPage;
    private readonly Queue<Action> ownPages = new();

    /// <param name="load">Reads one of the pictures.</param>
    /// <param name="machineLetters">256 characters of 8 by 16 from the machine's own memory, or null.</param>
    internal Ultima5TownsDisplay(Ultima5DosModule module, Ultima5TownsArt art, Func<string, Ultima5TownsPicture> load, byte[]? machineLetters = null, Random? random = null)
    {
        (this.art, this.load, this.machineLetters, this.random) = (art, load, machineLetters, random ?? new Random());
        this.random.Shuffle(pairs);
        dos = new(module, Ultima5PresentationChoice.Dos);
        screen = new(art);
    }

    public int Width => Ultima5TownsScreen.Width;
    public int Height => Ultima5TownsScreen.Height;
    public int RowsAbove => TextTop;
    public Ultima5Adapter Adapter => Ultima5Adapter.Ega;
    public Ultima5Layout Layout => Ultima5Layout.FmTowns;
    public Ultima5Picture Picture(Ultima5PictureFile name, int part) => dos.Picture(name, part);
    public void Paint(Span<uint> pixels) => screen.Paint(pixels);
    internal Ultima5TownsScreen Screen => screen;

    /// <summary>
    /// The cursor behind the text of the ending's pages turns as fast as the program's loop runs (27814), so every picture of the screen shows another
    /// one of its three.
    /// </summary>
    public void Advance(double seconds)
    {
        const double turn = 0.915e-3;
        if (mode != Mode.Page || pageText is null)
            return;
        cursorTime += seconds;
        pageText.ShowCursor(FirstTownsCursor + (int)(cursorTime / turn % TownsCursorFrames));
    }

    private const int FirstTownsCursor = 128, TownsCursorFrames = 3;
    private Ultima5TownsConsole? pageText;
    private double cursorTime;

    public void Reset()
    {
        screen = new(art);
        (mode, colour, drawsFrame, isInDungeon, nextPage) = (Mode.Plain, 0, false, false, null);
        pageText = null;
        ownPages.Clear();
    }

    private Ultima5TownsPicture Picture(string name)
    {
        if (!pictures.TryGetValue(name, out var picture))
            pictures[name] = picture = load(name);
        return picture;
    }

    // What this edition leaves out

    /// <summary>
    /// Measured in Tsugaru: docs/re/ultima5/fmtowns-audio.md. The title and its show keep the pace at which they were compared; the speaker's sweeps take no
    /// time there either, but none is heard.
    /// </summary>
    private static readonly Ultima5DrawnPace drawnPace = new(View: 0.2165, TurnedOver: 0.0765, Arrival: 0.518, Falls: 1.860);
    public Ultima5DrawnPace? DrawnPace => mode == Mode.Game ? drawnPace : null;

    public bool LeavesOut(Ultima5Event value) => mode switch
    {
        Mode.Page or Mode.Acknowledgements => value is Ultima5DrawEvent or Ultima5CharacterEvent or Ultima5PauseEvent or Ultima5WorkEvent,
        // There is no logo that turns, and words are not burnt into the flames.
        Mode.Opening => value is Ultima5DrawEvent { Operation: Ultima5Drawing.Spin },
        Mode.Title => value is Ultima5DrawEvent { Operation: Ultima5Drawing.Flames, Numbers: [not 0, ..] } or
            // A figure of the show goes in the time of the turns that it takes.
            Ultima5DrawEvent { Operation: Ultima5Drawing.Dissolve, Numbers: [_, _, _, _, not 0] },
        Mode.Game => value is Ultima5DrawEvent { Operation: Ultima5Drawing.Dissolve, Numbers: [_, _, _, _, 0] },
        _ => false
    };

    public bool TakesKey()
    {
        if (!ownPages.TryDequeue(out var page))
            return false;
        page();
        return true;
    }

    // Scenes

    public void Show(Ultima5Event value)
    {
        if (value is Ultima5SceneEvent scene)
        {
            Begin(scene);
            return;
        }
        if (drawsFrame)
            return;
        switch (mode)
        {
            case Mode.Acknowledgements:
                break;
            case Mode.Page:
                if (value is Ultima5DrawEvent { Operation: Ultima5Drawing.CopyPage, Numbers: [1, 0] } && nextPage is { } turn)
                {
                    nextPage = null;
                    turn();
                }
                break;
            default:
                switch (value)
                {
                    case Ultima5CharacterEvent character: Write(character); break;
                    case Ultima5ViewEvent view: ShowView(view); break;
                    case Ultima5DrawEvent drawing: Draw(drawing); break;
                    case Ultima5FlightEvent flight: pen = flight.Begins ? Ultima5TownsScreen.Pen.Square : Ultima5TownsScreen.Pen.Fine; break;
                    case Ultima5SightEvent sight: DrawSight(sight.X, sight.Y); break;
                }
                break;
        }
    }

    private void Begin(Ultima5SceneEvent scene)
    {
        const int acknowledgements = 1, menu = 2, transfer = 3, name = 0, gypsy = 1, question = 2;
        switch (scene.Scene)
        {
            case Ultima5Scene.Title when scene.Details is [acknowledgements]: ShowAcknowledgements(); break;
            case Ultima5Scene.Title when scene.Details is [menu]:
                mode = Mode.Title;
                screen.ClearPicture();
                ownPages.Clear();
                break;
            case Ultima5Scene.Title when scene.Details is [transfer]:
                mode = Mode.Transfer;
                screen.Page = 0;
                screen.Clear(0);
                break;
            case Ultima5Scene.Title:
                mode = Mode.Opening;
                screen.Clear(0);
                screen.Draw(Picture(LetterA), 305, 70);
                break;
            case Ultima5Scene.Creation when scene.Details is [name]:
                (mode, asksSex) = (Mode.Name, false);
                screen.Page = 0;
                break;
            case Ultima5Scene.Creation when scene.Details is [gypsy]: TurnTo(() => ShowCreationPage(1, "U5_26")); break;
            case Ultima5Scene.Creation when scene.Details is [question, var first, var second]: TurnTo(() => ShowQuestion(first, second)); break;
            case Ultima5Scene.Creation:
                TurnTo(() =>
                {
                    ShowCreationPage(2, LastPage);
                    ownPages.Enqueue(() => ShowCreationPage(3, LastPage));
                });
                break;
            case Ultima5Scene.Introduction: TurnTo(() => ShowStory(scene.Details[0])); break;
            case Ultima5Scene.Ending when scene.Details[0] < Ultima5TownsArt.EndingPictures.Count: TurnTo(() => ShowEnding(scene.Details[0])); break;
            case Ultima5Scene.Ending:
                TurnTo(() =>
                {
                    mode = Mode.Certificate;
                    ClearAll();
                    // The program takes the halves of its bytes in the other order than the file has them, and so shows each two pixels exchanged.
                    screen.Draw(Picture(LastPicture), 80, 40, scale: Scale, exchangesPairs: true);
                });
                break;
            case Ultima5Scene.Frame:
                drawsFrame = scene.Details[0] == 0;
                if (drawsFrame)
                    DrawFrame();
                break;
            case Ultima5Scene.View:
                mode = Mode.Game;
                break;
            case Ultima5Scene.Dungeon:
                isInDungeon = true;
                break;
        }
    }

    private void TurnTo(Action page) => (mode, nextPage) = (Mode.Page, page);

    private void ClearAll()
    {
        screen.Page = 0;
        screen.Clear(0);
        screen.ClearPicture();
        pageText = null;
    }

    // The title

    private const int LogoTop = 15, LogoFirst = 50, LogoRows = 145, MenuFirst = 300, MenuBottomFirst = 395, FrameTop = 312;

    /// <summary>
    /// The logo's rows of the picture on the hidden page, where the DOS edition gets its own ready.
    /// </summary>
    private void PrepareLogo() => screen.Draw(Picture(TitlePicture), 0, LogoTop, LogoFirst, LogoRows);

    /// <summary>The empty frame of the menu, in two pieces of the picture.</summary>
    private void DrawMenuFrame()
    {
        screen.Draw(Picture(TitlePicture), 0, FrameTop, MenuFirst, 89);
        screen.Draw(Picture(TitlePicture), 0, 401, MenuBottomFirst, 79);
    }

    private void ClearMenu() => screen.Fill(24, 335, 620, 450, Black);

    private void MoveFlames()
    {
        const int left = 56, top = 170, rows = 135, pictures = 4;
        flame = (flame + 1) % pictures;
        var page = screen.Page;
        screen.Page = 0;
        screen.Draw(Picture($"FIRE{flame + 1}"), left, top, 0, rows);
        screen.Page = page;
    }

    private void ShowAcknowledgements()
    {
        mode = Mode.Acknowledgements;
        screen.Page = 0;
        ClearMenu();
        var console = new Ultima5TownsConsole(screen, 2, 18, 37, 23);
        console.Print(art.Acknowledgements[0]);
        ownPages.Clear();
        foreach (var page in art.Acknowledgements.Skip(1))
            ownPages.Enqueue(() => console.Print(page));
    }

    // Pages of their own

    private void WriteLine(string line, int column, int row)
    {
        for (var i = 0; i < line.Length; i++)
            screen.Write(line[i], (column + i) * Letter, TextTop + row * Letter);
    }

    /// <summary>A page of the script: the lines after a mark, its place and an empty line, up to the next mark.</summary>
    private void ShowCreationPage(int number, string picture)
    {
        const string mark = ":TT";
        ClearAll();
        screen.DrawBehind(Picture(picture), 0, 0, Ultima5TownsScreen.PictureHeight);
        // Between two texts there is an empty one, which only takes the cursor back.
        var start = -1;
        for (var found = 0; found < number;)
        {
            start = Array.IndexOf(art.CreationText, mark, start + 1);
            if (start < 0)
                throw new InvalidDataException("The module's FM Towns script of the creation is damaged.");
            if (!IsMark(start + 3))
                found++;
        }
        int column = int.Parse(art.CreationText[start + 1], System.Globalization.CultureInfo.InvariantCulture),
            row = int.Parse(art.CreationText[start + 2], System.Globalization.CultureInfo.InvariantCulture);
        for (var line = start + 3; !IsMark(line); line++)
            WriteLine(art.CreationText[line], column, row++);

        bool IsMark(int line) => line >= art.CreationText.Length || art.CreationText[line].StartsWith(':');
    }

    private void ShowQuestion(int first, int second)
    {
        const int firstLeft = 60, secondLeft = 230, top = 27, rows = 51, textRow = 17;
        ClearAll();
        screen.DrawBehind(Picture("U5_27"), 0, 0, Ultima5TownsScreen.PictureHeight);
        screen.DrawBehind(Picture(Ultima5TownsArt.VirtuePictures[first]), firstLeft, top, rows);
        screen.DrawBehind(Picture(Ultima5TownsArt.VirtuePictures[second]), secondLeft, top, rows);
        var lines = art.Questions[first * (Ultima5TownsArt.Virtues - 1) + second];
        for (var i = 0; i < lines.Length; i++)
            WriteLine(lines[i], 1, textRow + i);
    }

    private void ShowStory(int page)
    {
        const int lineHeight = 17, narrow = 8, digits = 2, firstText = 3;
        ClearAll();
        screen.DrawBehind(Picture(Ultima5TownsArt.StoryPictures[page]), 0, 0, Ultima5TownsScreen.PictureHeight);
        for (var i = 0; i < Ultima5TownsArt.StoryLines; i++)
        {
            var line = art.StoryText[page * Ultima5TownsArt.StoryLines + i];
            if (line.Length <= firstText)
                continue;
            var column = int.Parse(line.AsSpan(0, digits), System.Globalization.CultureInfo.InvariantCulture);
            for (var place = firstText; place < line.Length; place++)
                screen.WriteNarrow(line[place], (column + place - firstText) * narrow, i * lineHeight + 1, machineLetters);
        }
        switch (page)
        {
            case 0: screen.Draw(Picture("SUMMONIN"), 374, 100); break;
            case 7: screen.Draw(Picture("ARRIVAL"), 380, 100); break;
            case 14: screen.Draw(Picture("STORY"), 332, 32); break;
        }
    }

    private void ShowEnding(int page)
    {
        const int dream = 3, firstHigh = 4;
        ClearAll();
        screen.DrawBehind(Picture(Ultima5TownsArt.EndingPictures[page]), 0, 0, Ultima5TownsScreen.PictureHeight);
        if (page == dream)
            screen.Draw(Picture("DREAM"), 350, 0);
        // The last two begin two lines higher and have two more.
        pageText = new(screen, 0, 0, 39, page < firstHigh ? 24 : 26, page < firstHigh ? 0 : 2);
        pageText.Print(art.EndingPages[page]);
    }

    // Letters

    private void Write(Ultima5CharacterEvent character)
    {
        int code = character.Code, column = character.Column, row = character.Row;
        var isRune = character.Font != 0;
        if (!isRune && code is >= FirstCursor and < FirstCursor + CursorFrames)
        {
            // Three pictures, where the DOS edition has four.
            code = FirstTownsCursor + cursor;
            cursor = (cursor + 1) % TownsCursorFrames;
        }
        switch (mode)
        {
            case Mode.Title when code is >= TopLeftCorner and <= FrameSide:
                if (code == TopLeftCorner)
                    DrawMenuFrame();
                return;
            case Mode.Name when row == 17:
                return;
            case Mode.Name when row == 21:
                WriteSexPrompt(code);
                return;
            case Mode.Name:
                column++;
                break;
        }
        var isInverse = character.Style.HasFlag(Ultima5Style.Inverse);
        if (mode == Mode.Title)
        {
            WriteInMenu(code, column, row, isInverse);
            return;
        }
        screen.Write(code, column * Letter, TextTop + row * Letter, isRune, isInverse);
    }

    /// <summary>
    /// The mark on a line of the menu is an area turned over, a little wider than the words. It comes when the session has written the last
    /// character of the marked line. The titles below stand in the middle, where the DOS edition's stand more to the left.
    /// </summary>
    private void WriteInMenu(int code, int column, int row, bool isInverse)
    {
        const int firstLine = 17, before = 3, behind = 5;
        ReadOnlySpan<int> ends = [27, 30, 32, 31, 28, 29], lengths = [14, 20, 23, 21, 16, 18];
        if (row == bottomRow)
            column += bottomShift;
        var top = MenuTop + row * Letter;
        screen.Write(code, column * Letter, top);
        if (!isInverse || row < firstLine || row >= firstLine + ends.Length || column != ends[row - firstLine])
            return;
        var width = lengths[row - firstLine] * Letter;
        var left = (Width - width) / 2;
        screen.Invert(left - before, top, left + width + behind, top + Letter - 1, White);
    }

    private const int bottomRow = 24;
    /// <summary>The column of the title in the lower frame, and how far to the right this edition writes it.</summary>
    private int bottomColumn, bottomShift;

    /// <summary>The question for the sex in this edition's words. Only the cursor behind it is taken from the session.</summary>
    private void WriteSexPrompt(int code)
    {
        const string mark = ":SELmf";
        const int left = 5, row = 21, cursorCode = 128;
        var prompt = art.CreationText[Array.IndexOf(art.CreationText, mark) + 1];
        if (!asksSex)
            WriteLine(prompt, left, row);
        asksSex = true;
        if (code >= cursorCode)
            screen.Write(code, (left + prompt.Length) * Letter, TextTop + row * Letter);
    }

    // The view

    private void ShowView(Ultima5ViewEvent view)
    {
        isInDungeon = false;
        for (var cell = 0; cell < view.Cells.Length; cell++)
        {
            var (row, column) = Math.DivRem(cell, Ultima5ViewEvent.Size);
            var tile = view.Cells[cell];
            if (tile == Ultima5ViewEvent.Hidden)
                continue;
            var (left, top) = PlaceOf(column, row, isInShow: false);
            if (tile >= Ultima5ViewEvent.Rising)
                screen.DrawGate((tile & 0xFF) * Scale, left, top);
            else
                screen.DrawTile(tile, left, top);
        }
    }

    private static (int Left, int Top) PlaceOf(int column, int row, bool isInShow) =>
        (ViewLeft + column * Ultima5TownsScreen.TileSize, (isInShow ? ShowTop : ViewTop) + row * Ultima5TownsScreen.TileSize);

    // Drawing

    private void Draw(Ultima5DrawEvent drawing)
    {
        var n = drawing.Numbers;
        switch (drawing.Operation)
        {
            case Ultima5Drawing.Page: screen.Page = n[0]; break;
            case Ultima5Drawing.Colour: colour = Swap(n[0]); break;
            case Ultima5Drawing.CopyPage: CopyPage(n[0], n[1]); break;
            case Ultima5Drawing.CopyArea when mode == Mode.Title: screen.CopyArea(n[4], 0, LogoTop, Width - 1, LogoTop + LogoRows - 1); break;
            // The corridor stands a pixel of the DOS edition lower.
            case Ultima5Drawing.CopyArea: screen.CopyArea(n[4], n[0] * Scale, Y(n[1]), n[2] * Scale + 1, Y(n[3]) + (isInDungeon ? 3 : 1)); break;
            case Ultima5Drawing.Scroll when Math.Abs((short)n[4]) == ShakenRows: ShakeView(n[1], (short)n[4] < 0); break;
            case Ultima5Drawing.Scroll: screen.Scroll(n[0] * Scale, Y(n[1]), n[2] * Scale + 1, Math.Min(Y(n[3]) + 1, Height - 1), (short)n[4] * Scale); break;
            case Ultima5Drawing.Point when mode == Mode.Opening: DrawPen(n[0], n[1]); break;
            case Ultima5Drawing.Point: Line(n[0], n[1], n[0], n[1]); break;
            case Ultima5Drawing.Line: Line(n[0], n[1], n[2], n[3]); break;
            case Ultima5Drawing.Row: Line(n[0], n[1], n[2], n[1]); break;
            case Ultima5Drawing.Column: Line(n[0], n[1], n[0], n[2]); break;
            case Ultima5Drawing.Area when n[4] != 0: screen.Invert(n[0] * Scale, Y(n[1]), n[2] * Scale + 1, Y(n[3]) + 1, White); break;
            case Ultima5Drawing.Area: Fill(n[0], n[1], n[2], n[3]); break;
            case Ultima5Drawing.Tile:
                var (left, top) = PlaceOf(n[0] & 0xFF, n[0] >> 8, drawing.IsInShow);
                screen.DrawTile(n[1], left, top);
                break;
            case Ultima5Drawing.Flow when n is [var height, var column, var row, not 0]:
                (left, top) = PlaceOf(column, row, drawing.IsInShow);
                screen.DrawGate(height * Scale, left, top);
                break;
            case Ultima5Drawing.Flow: screen.MoveTiles(random); break;
            case Ultima5Drawing.Dissolve when n[4] != 0: RevealTile(n[0], n[1], n[2], n[3], drawing.IsInShow); break;
            case Ultima5Drawing.Dissolve when n[0] == 0:
                // The game's last picture goes at once.
                screen.Clear(0);
                break;
            case Ultima5Drawing.Dissolve:
                // So does what appears in the view, as this edition has nothing that appears dot by dot: a changed corridor, and death.
                Show(new Ultima5DrawEvent(Ultima5Drawing.CopyArea, n[0], n[1], n[2], n[3], hiddenPage));
                break;
            case Ultima5Drawing.Flames when n[0] == 0: MoveFlames(); break;
            case Ultima5Drawing.Sprite or Ultima5Drawing.Mirrored:
                DrawSprite((Ultima5PictureFile)n[0], n[1], n[3], n[4], drawing.Operation == Ultima5Drawing.Mirrored, isUpsideDown: n[2] != 0);
                break;
            case Ultima5Drawing.Picture when mode == Mode.Opening && n is [(int)Ultima5PictureFile.Title, by, ..]:
                var page = screen.Page;
                screen.Page = 0;
                screen.Draw(Picture(Production), 200, 380);
                screen.Page = page;
                break;
        }
    }

    /// <summary>The same colour here: red and green have each other's bit.</summary>
    private static byte Swap(int colour) => (byte)(colour & 0b1001 | (colour & 2) << 1 | (colour & 4) >> 1);

    private const int hiddenPage = 1;

    /// <summary>The line of the title's pictures that comes under the signature.</summary>
    private const int by = 9;

    private static int Y(int row) => TextTop + row * Scale;

    /// <summary>What the DOS edition prepares for its opening is not shown.</summary>
    private void CopyPage(int from, int to)
    {
        if (mode != Mode.Opening)
            screen.Copy(from, to);
    }

    /// <summary>The signature's pen is a cross of five pixels.</summary>
    private void DrawPen(int x, int y)
    {
        screen.Fill(x * Scale - 1, Y(y), x * Scale + 1, Y(y), White);
        screen.Fill(x * Scale, Y(y) - 1, x * Scale, Y(y) + 1, White);
    }

    private static bool IsInView(int x, int y) => x is >= InnerFirst and < InnerEnd && y is >= InnerFirst and < InnerEnd;

    private void Line(int fromX, int fromY, int toX, int toY)
    {
        const int edgeLeft = 191, edgeRight = 312, edgeTop = 56, edgeBottom = 63, menuTop = 128, menuBottom = 192;
        switch (mode)
        {
            case Mode.Game when fromX == toX && (fromY, toY) == (edgeTop, edgeBottom) && fromX is edgeLeft or edgeRight:
                // The two parts of the party's window become one.
                var left = fromX == edgeLeft ? PartyLeft : PartyRight - 1;
                screen.Fill(left, Y(fromY), left + 1, Y(toY) + 1, Grey);
                return;
            case Mode.Game when !IsInView(fromX, fromY) && !IsInView(toX, toY):
                // The frame has lines of its own.
                return;
            case Mode.Title when fromX == toX || fromY == toY || fromY is < menuTop or >= menuBottom:
                return;
            case Mode.Transfer:
                LineInTransfer(fromX, fromY, toX, toY);
                return;
            case Mode.Plain:
                screen.Line(fromX * Scale, Y(fromY), toX * Scale, Y(toY), colour);
                screen.Line(fromX * Scale + 1, Y(fromY) + 1, toX * Scale + 1, Y(toY) + 1, colour);
                return;
            case Mode.Name or Mode.Opening or Mode.Certificate:
                return;
        }
        screen.Line(fromX * Scale, Y(fromY), toX * Scale, Y(toY), colour, pen);
    }

    /// <summary>
    /// The four corners of the sight (29ac0), at every drawing and not only at every second. The lines are the DOS edition's in their order, but the pen is a
    /// cross of five pixels, so that the black ones also cover what lies between the white.
    /// </summary>
    private void DrawSight(int column, int row)
    {
        int left = column * Ultima5Screen.TileSize, top = row * Ultima5Screen.TileSize;
        for (var i = 0; i < 2; i++)
            for (var j = 0; j < 2; j++)
            {
                int cornerX = left + 10 + j * 11, cornerY = top + 10 + i * 11, whiteX = left + 14 + j * 3, whiteY = top + 14 + i * 3,
                    blackX = left + 13 + j * 5, blackY = top + 13 + i * 5;
                Stroke(cornerX, whiteY, whiteX, whiteY, White);
                Stroke(whiteX, whiteY, whiteX, cornerY, White);
                Stroke(cornerX, blackY, blackX, blackY, Black);
                Stroke(blackX, blackY, blackX, cornerY, Black);
                Stroke(cornerX, top + 15 + i, whiteX, top + 15 + i, Black);
                Stroke(left + 15 + j, whiteY, left + 15 + j, cornerY, Black);
            }

        void Stroke(int fromX, int fromY, int toX, int toY, byte ink) =>
            screen.Line(fromX * Scale, Y(fromY), toX * Scale, Y(toY), ink, Ultima5TownsScreen.Pen.Cross);
    }

    private const int ShakenRows = 2;

    /// <summary>
    /// The view trembles (2ac08): where the DOS edition moves its stripes one after the other, the whole view goes up at once by three pixels, then down.
    /// The other page gets the same, so that the stripes that the DOS edition brings back change nothing.
    /// </summary>
    private void ShakeView(int stripe, bool goesUp)
    {
        const int rows = 3, right = 369, bottom = 431, firstUp = 8, firstDown = 0xB3;
        if (stripe != (goesUp ? firstUp : firstDown))
            return;
        var page = screen.Page;
        screen.Page = 0;
        screen.Scroll(ViewLeft, ViewTop, right, bottom, goesUp ? -rows : rows);
        screen.Page = page;
        screen.CopyArea(0, ViewLeft, ViewTop, right, bottom);
    }

    private const int PartyLeft = 382, PartyRight = 625;

    private void Fill(int left, int top, int right, int bottom)
    {
        const int lastColumn = 319, lastRow = 199;
        if (colour == Black && (left, top, right, bottom) == (0, 0, lastColumn, lastRow))
        {
            screen.Clear(screen.Page);
            return;
        }
        switch (mode)
        {
            case Mode.Opening: return;
            // Black empties a window before its next text. Only the frames in colour have places of their own.
            case Mode.Transfer when colour != Black: FillInTransfer(left, top); return;
            case Mode.Title or Mode.Name: FillInTitle(left, top, right); return;
            case Mode.Game when colour == DosBlue && !IsInView(left, top):
                FillFrame(left, top, right, bottom);
                return;
            case Mode.Game when colour != Black && IsInView(left, top):
                // The program doubles the corners, so a pixel's width stays free beside and below.
                screen.Fill(left * Scale, Y(top), right * Scale, Y(bottom), colour);
                return;
        }
        screen.Fill(left * Scale, Y(top), right * Scale + 1, Y(bottom) + 1, colour);
    }

    // The transfer from Ultima IV

    /// <summary>A side or the bottom of a character's window, in bright blue. The openings beside its title are in the letters here.</summary>
    private void FillInTransfer(int left, int top)
    {
        const int secondWindow = 168, leftSide = 0, rightSide = 143, bottom = 7;
        if (colour != DosBlue)
            return;
        var window = left >= secondWindow ? secondWindow : 0;
        (int Left, int Top, int Right, int Bottom)? area = (left - window, top) switch
        {
            (leftSide, 0) => (0, 64, 13, 350),
            (rightSide, 0) => (287, 64, 303, 338),
            (bottom, not 0) => (12, 337, 300, 351),
            _ => null
        };
        if (area is { } place)
            screen.Fill(window * Scale + place.Left, place.Top, window * Scale + place.Right, place.Bottom, Blue);
    }

    /// <summary>
    /// A white line, one pixel wide. Around the question it is doubled like others. In a character's window it lies on the edge of the blue.
    /// </summary>
    private void LineInTransfer(int fromX, int fromY, int toX, int toY)
    {
        const int secondWindow = 168, question = 159;
        if (fromY >= question)
            screen.Line(fromX * Scale, Y(fromY), toX * Scale, Y(toY), colour);
        else if (Place(fromX, fromY) is var (left, top) && Place(toX, toY) is var (right, bottom))
            screen.Line(left, top, right, bottom, colour);

        static (int X, int Y)? Place(int x, int y)
        {
            var window = x >= secondWindow ? secondWindow : 0;
            int? column = (x - window) switch { 7 => 14, 24 => 47, 128 => 256, 143 => 287, _ => null }, row = y switch { 7 => 79, 136 => 336, _ => null };
            return column is { } inWindow && row is { } line ? (window * Scale + inWindow, line) : null;
        }
    }

    private void FillInTitle(int left, int top, int right)
    {
        const int menuTitle = 120, menu = 128, bottomTitle = 193, inner = 8, barTop = 464, barLeft = 50, barRight = 590;
        if (colour == Black && top == menu)
        {
            if (mode == Mode.Title)
                DrawMenuFrame();
            else
            {
                ClearMenu();
                WriteLine(art.NamePrompt, 5, 17);
            }
        }
        else if (top == menuTitle && mode == Mode.Title)
            DrawMenuFrame();
        else if (top == bottomTitle && left != inner)
        {
            const int ends = 2, columns = 40;
            bottomShift = (columns - (left / Cell - bottomColumn - ends)) / 2 - bottomColumn;
        }
        else if (top == bottomTitle)
        {
            bottomColumn = right / Cell;
            screen.Fill(barLeft, barTop, barRight, barTop, Grey);
            screen.Fill(barLeft, barTop + 1, barRight, Height - 1, Blue);
        }
    }

    /// <summary>A piece of the game's frame, a line of characters high.</summary>
    private void FillFrame(int left, int top, int right, int bottom)
    {
        const int partyLeft = 192, partyRight = 311, plainLeft = 50, plainRight = 350, dungeonLeft = 20, dungeonRight = 360;
        if (bottom - top > Cell)
            return;
        int from = left <= partyLeft ? PartyLeft : left * Scale, to = right >= partyRight ? PartyRight : right * Scale;
        if (left < partyLeft - 1)
        {
            // Over and under the view the piece is as long whatever stands there. The dungeon's top one is higher by a row.
            dungeonTitle = bottom - top == Cell - 1 || dungeonTitle && top > InnerFirst;
            (from, to) = dungeonTitle ? (dungeonLeft, dungeonRight) : (plainLeft, plainRight);
            dungeonTitle &= top < InnerFirst;
        }
        else if (left > partyLeft && right < partyRight && top > InnerFirst)
            to++;
        DrawBar(top / Cell, from, to);
    }

    private void DrawBar(int row, int left, int right)
    {
        const int edge = 2;
        var top = TextTop + row * Letter;
        screen.Fill(left, top, right, top + Letter - 1, Grey);
        screen.Fill(left, top + edge, right, top + Letter - 1 - edge, Blue);
    }

    /// <summary>
    /// A tile appears in the 256 steps of the DOS edition. In the view it is there at once (25de4). In the show (25e18) pairs of pixels come in any order, a row
    /// higher than the tile will stand, so that its first row stays behind over the picture, until ground that goes the same way covers it.
    /// </summary>
    private void RevealTile(int column, int row, int tile, int step, bool isInShow)
    {
        const int pairsInStep = Ultima5TownsScreen.PairsInTile / 256, steps = 0x100;
        var (left, top) = PlaceOf(column, row, isInShow);
        // The party goes into a moongate pair by pair. Others who arrive were seen to be there from one picture to the next.
        const int gate = 0xDC;
        if (!isInShow && tile != gate)
        {
            if (step == 0)
                screen.DrawTile(tile, left, top);
            return;
        }
        for (var i = 0; i < pairsInStep; i++)
            screen.ShowPairOfTile(tile, left, isInShow ? top - 1 : top, pairs[step * pairsInStep + i]);
        // The next one comes in another order, but one that follows earlier goes on with this.
        if (step == steps - 1)
            random.Shuffle(pairs);
    }

    private readonly int[] pairs = [.. Enumerable.Range(0, Ultima5TownsScreen.PairsInTile)];

    /// <summary>A dot of the title's logo is a square of four, too.</summary>
    public void Reveal(int left, int top, int width, int dot)
    {
        int x = (left + dot % width) * Scale, y = LogoTop + (top + dot / width) * Scale;
        if (y < LogoTop + LogoRows)
            screen.CopyArea(1, x, y, x + 1, Math.Min(y + 1, LogoTop + LogoRows - 1));
    }

    public IEnumerable<int> BurnIn(int file) => [];

    // Pictures

    private static string? SheetOf(Ultima5PictureFile file) => file switch
    {
        Ultima5PictureFile.Items => "ITEMS.16",
        >= Ultima5PictureFile.DungeonWalls1 and <= Ultima5PictureFile.DungeonWalls3 => $"DNG{file - Ultima5PictureFile.DungeonWalls1 + 1}.16",
        >= Ultima5PictureFile.Monsters0 and <= Ultima5PictureFile.Monsters7 => $"MON{file - Ultima5PictureFile.Monsters0}.16",
        _ => null
    };

    /// <summary>
    /// A picture of the corridor in squares of four. With a mask the ground shows through, but the program goes by bytes of two pixels: one
    /// that is not empty covers both.
    /// </summary>
    private void DrawSprite(Ultima5PictureFile file, int part, int x, int y, bool isMirrored, bool isUpsideDown)
    {
        const int lower = 2;
        if (file == Ultima5PictureFile.Ultima && part == 0 && mode == Mode.Title)
            PrepareLogo();
        if (SheetOf(file) is not { } sheet || part >= art.Sheets[sheet].Length || art.Sheets[sheet][part] is not { } picture)
            return;
        var width = picture.Width;
        for (var row = 0; row < picture.Height; row++)
        {
            var source = (isUpsideDown ? picture.Height - 1 - row : row) * width;
            for (var column = 0; column < width; column += 2)
            {
                var pair = isMirrored ? width - 2 - column : column;
                byte left = picture.Pixels[source + pair], right = picture.Pixels[source + pair + 1];
                bool leftFree = IsFree(source + pair), rightFree = IsFree(source + pair + 1);
                if (picture.Mask is not null && (left | right) != 0)
                    leftFree = rightFree = false;
                if (isMirrored)
                    (left, right, leftFree, rightFree) = (right, left, rightFree, leftFree);
                if (!leftFree)
                    PutSquare(x + column, y + row, left);
                if (!rightFree)
                    PutSquare(x + column + 1, y + row, right);
            }
        }

        bool IsFree(int place) => picture.Mask is { } mask && mask[place] != 0;
        void PutSquare(int column, int row, byte value) =>
            screen.Fill(column * Scale, Y(row) + lower, column * Scale + 1, Y(row) + lower + 1, value);
    }

    // The frame of the game

    /// <summary>The frame as the program draws it on an empty screen: two outlines, blue between them, and a bar at the top.</summary>
    private void DrawFrame()
    {
        ClearAll();
        screen.Fill(16, 0, 624, 18, Grey);
        screen.Fill(17, 1, 623, 17, Ultima5TownsScreen.Magenta);
        // The left part, from the sky round to the wind, and the right one.
        Connect((14, 64), (104, 64), (112, 72), (105, 79), (15, 79), (15, 432), (172, 432), (180, 440), (172, 447), (16, 447));
        Connect((0, 78), (0, 436));
        Connect((626, 64), (280, 64), (272, 72), (279, 79), (368, 79), (368, 432), (212, 432), (204, 440), (212, 447), (383, 447), (383, 239), (639, 239), (639, 78));
        DrawCorner(16, 80, -1, -1);
        DrawCorner(624, 80, 1, -1);
        DrawCorner(15, 430, -1, 1);
        DrawWindow(382, 78, 625, 177);
        DrawWindow(382, 190, 625, 225);
        Connect((15, 65), (104, 65), (111, 72), (105, 78), (14, 78), (14, 433), (172, 433), (179, 440), (172, 446), (16, 446));
        Connect((1, 79), (1, 433));
        Connect((625, 65), (280, 65), (273, 72), (279, 78), (369, 78), (369, 433), (212, 433), (205, 440), (212, 446), (382, 446), (382, 238), (638, 238), (638, 75));
        DrawWindow(383, 79, 624, 176);
        DrawWindow(383, 191, 624, 224);
        screen.Flood(40, 70, Blue, Grey);
        screen.Flood(600, 70, Blue, Grey);

        void Connect(params (int X, int Y)[] points)
        {
            for (var i = 1; i < points.Length; i++)
                screen.Line(points[i - 1].X, points[i - 1].Y, points[i].X, points[i].Y, Grey);
        }

        void DrawWindow(int left, int top, int right, int bottom)
        {
            screen.Fill(left, top, right, bottom, Grey);
            screen.Fill(left + 1, top + 1, right - 1, bottom - 1, Black);
        }

        // A quarter of a circle with a pen of two pixels.
        void DrawCorner(int middleX, int middleY, int right, int down)
        {
            const int radius = 16;
            int x = 0, y = radius, error = 1 - radius;
            while (x <= y)
            {
                Dot(x, y);
                Dot(y, x);
                x++;
                if (error < 0)
                    error += 2 * x + 1;
                else
                {
                    y--;
                    error += 2 * (x - y) + 1;
                }
            }

            void Dot(int across, int along)
            {
                int left = middleX + right * across, top = middleY + down * along;
                screen.Fill(left, top, left + 1, top + 1, Grey);
            }
        }
    }
}
