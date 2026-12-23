using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Shows Ultima IV as Origin's Amiga edition of 1988 does. The game reports for the DOS edition's screen, and this places
/// it on the Amiga's. See docs/re/ultima4/amiga-screen.md.
/// </summary>
/// <param name="random">The program's own generator, for flags, fields and the like. The rules do not use it.</param>
internal sealed class Ultima4AmigaDisplay : IUltima4Display
{
    /// <summary>
    /// A pass of the program's loop, which moves the water and draws the view again: on the map and in townes, and in a
    /// fight or a dungeon. Measured. What lies in a corridor makes a dungeon's pass longer, which ours does not.
    /// </summary>
    internal const double PassTime = 7 / FrameRate, ShortPassTime = 6 / FrameRate;
    /// <summary>The screens of the NTSC machine a second.</summary>
    internal const double FrameRate = 59.94;
    private const int CellSize = Ultima4AmigaScreen.CellSize, TileSize = Ultima4AmigaScreen.TileSize, ViewSize = Ultima4AmigaScreen.ViewSize;
    private const byte White = Ultima4AmigaScreen.White, Green = Ultima4AmigaScreen.GreenPlane, Red = Ultima4AmigaScreen.Red;
    private const int WindowColumn = 24, PartyRows = 8, StatusRow = 10, WindowRow = 12, FootRow = 23, AuraColumn = 31, PointsColumn = 35;
    private const byte ActiveTile = 0x7D;

    private readonly Ultima4AmigaArt art;
    private readonly Ultima4AmigaScreen screen;
    private readonly Ultima4AmigaDungeon dungeon;
    private readonly Ultima4AmigaGem gem;
    private readonly Func<byte> random;
    private Ultima4AmigaTitle title;
    private double now, nextPass;
    private byte passes;
    private bool isGame, isEnding, drawsParty;
    private byte[]? tiles;
    private Ultima4DungeonSight? sight;
    private (int Row, int Column)? active;
    /// <summary>What the party window shows instead of the party.</summary>
    private Ultima4Page? page;
    private char lastWritten;
    private int? turn;
    /// <summary>Characters whose lines are marked for a hit, a bit each.</summary>
    private int marked;
    private byte[] kept = [], revealed = [];

    internal Ultima4AmigaDisplay(Ultima4AmigaArt art, Func<byte> random)
    {
        (this.art, this.random) = (art, random);
        screen = new(art, random);
        dungeon = new(screen, art, random);
        gem = new(screen, art);
        title = new(screen, art);
    }

    public ReadOnlySpan<byte> Pixels => screen.Pixels;
    public IReadOnlyList<(byte Red, byte Green, byte Blue)> Palette => screen.Palette;
    public int ViewTop => Ultima4AmigaScreen.ViewTop;
    public (int Row, int Column)? Marked { get; private set; }
    public IReadOnlyList<bool> Hiss => title.Hiss;

    public void Clear()
    {
        screen.Clear();
        (isGame, isEnding, turn, marked, active, page) = (false, false, null, 0, null, null);
        Cover();
    }

    public void BeginTitle()
    {
        screen.SetPalette(art.Palette);
        title = new(screen, art);
    }

    public void BeginGame()
    {
        screen.SetPalette(art.Palette);
        screen.Frame();
        isGame = true;
    }

    public void ShowInTitle(Ultima4Event value) => title.Show(value);
    public void Blink() { }

    public void Advance(double seconds)
    {
        now += seconds;
        gem.Advance(seconds);
    }

    /// <summary>What the view shows is drawn over, so that the next one is drawn whole.</summary>
    private void Cover()
    {
        (tiles, sight) = (null, null);
        gem.Close();
    }

    public void Show(Ultima4Event value)
    {
        if (value is Ultima4EndingPageEvent last)
        {
            ShowEnding(last);
            return;
        }
        if (isEnding && value is not Ultima4PictureEvent)
            return;
        switch (value)
        {
            case Ultima4TextEvent text: Write(text); break;
            case Ultima4ScrollEvent: screen.Scroll(); break;
            case Ultima4ClearPartyEvent:
                // The marks go with the lines. The turn is marked again when the party is back.
                screen.ClearParty();
                (marked, turn, page) = (0, null, null);
                break;
            case Ultima4PageEvent begun: BeginPage(begun); break;
            case Ultima4ClearViewEvent:
                Cover();
                screen.ClearView();
                break;
            case Ultima4AnkhEvent ankh:
                // The characters' lines are written next.
                screen.Ankh(ankh.Eighths);
                drawsParty = true;
                for (var i = 0; i < PartyRows; i++)
                    if ((marked >> i & 1) != 0)
                        InvertHurt(i);
                break;
            case Ultima4InvertMemberEvent { IsTurn: true } mark:
                InvertTurn(mark.Member);
                turn = turn == mark.Member ? null : mark.Member;
                active = null;
                break;
            case Ultima4InvertMemberEvent hurt: InvertHurt(hurt.Member); break;
            case Ultima4InvertViewEvent: screen.InvertView(); break;
            case Ultima4ActiveMarkEvent mark:
                active = Marked = (mark.Row, mark.Column);
                break;
            case Ultima4ViewEvent view: ShowView(view); break;
            case Ultima4DungeonViewEvent { Sight: { } seen }: ShowDungeon(seen); break;
            case Ultima4PeerEvent peer:
                Cover();
                gem.Open(peer);
                break;
            case Ultima4PictureEvent picture: ShowPicture(picture.Name); break;
        }
    }

    // Text

    private void Write(Ultima4TextEvent text)
    {
        for (var i = 0; i < text.Text.Length; i++)
        {
            Write(text.Row, text.Column + i, text.Text[i], text.MapCell);
            lastWritten = text.Text[i];
        }
    }

    private void Write(int row, int column, char character, int? cell)
    {
        const int partySign = '*', signTop = 4, mapCells = 16, inkBytes = 4;
        if (cell is { } kind)
        {
            // Signs in the view's cells, which stand four rows lower than the text's.
            var (sign, ink) = kind == Ultima4TextEvent.PartyCell ? (partySign, Red) :
                (art.LevelSigns[kind], InkOf(art.LevelSigns.AsSpan(mapCells + kind * inkBytes, inkBytes)));
            screen.CharacterAt(column * CellSize, row * CellSize + signTop, sign, ink);
            return;
        }
        var glyph = Glyph(character);
        if (!isGame)
        {
            screen.Character(row, column, glyph);
            return;
        }
        if (row == StatusRow)
            drawsParty = false;
        if (row == 0)
            WriteAbove(column, character, glyph);
        else if (row <= PartyRows && column >= WindowColumn && page is { } shown)
            WriteOnPage(shown, row, column, character, glyph);
        else if (character is LeftCap or RightCap)
            screen.Piece(Shifted(), column, character == LeftCap ? 9 : 10);
        else if (row <= PartyRows && drawsParty && column >= WindowColumn)
            // Points have three digits here.
            screen.CharacterAt(column * CellSize, row * CellSize, character == ' ' && column >= PointsColumn ? '0' : glyph, Green, Green);
        else if (column < WindowColumn && row == FootRow)
            // The foot of the frame has capitals.
            screen.Character(Shifted(), column, char.ToUpperInvariant((char)glyph));
        else
            screen.Character(Shifted(), column, glyph, (row, column) == (StatusRow, AuraColumn) ? Red : White);

        // The message window and the foot are a line lower than in the DOS edition.
        int Shifted() => row >= WindowRow ? row + 1 : row;
    }

    private const char LeftCap = '\u0010', RightCap = '\u0011';

    /// <summary>
    /// The title is in the frame, between pieces of its line. A character's page has the number there and the name and the
    /// profession in the window's first two lines.
    /// </summary>
    private void BeginPage(Ultima4PageEvent begun)
    {
        const int titleColumn = 26, titleWidth = 11, linePiece = 3, leftCap = 9, rightCap = 10;
        (page, drawsParty) = (begun.Page, false);
        var title = begun.Page == Ultima4Page.Member ? art.MemberTitle + (begun.Member + 1) : begun.Title.ToUpperInvariant();
        var first = titleColumn + Math.Max(0, (titleWidth - 2 - title.Length) / 2);
        for (var column = titleColumn; column < titleColumn + titleWidth; column++)
            screen.Piece(0, column, linePiece);
        screen.Piece(0, first, leftCap);
        for (var i = 0; i < title.Length; i++)
            screen.Character(0, first + 1 + i, Glyph(title[i]));
        screen.Piece(0, first + 1 + title.Length, rightCap);
        if (begun.Page != Ultima4Page.Member)
            return;
        Center(1, begun.Title);
        Center(2, begun.Profession);

        void Center(int row, string line)
        {
            const int width = 15;
            var column = WindowColumn + (width - line.Length) / 2;
            foreach (var letter in line)
                screen.Character(row, column++, Glyph(letter));
        }
    }

    private void WriteOnPage(Ultima4Page shown, int row, int column, char character, int glyph)
    {
        const int statusColumn = 38, numberColumn = WindowColumn;
        if (shown == Ultima4Page.Member && row == 1)
        {
            // The profession is there already. The sex and the condition stand beside it.
            if (column is not (WindowColumn or statusColumn))
                return;
            row++;
        }
        if (shown == Ultima4Page.Equipment)
        {
            // Two digits and a hyphen before each kind.
            if (column == numberColumn + 1 && lastWritten == ' ' && char.IsAsciiDigit(character))
                screen.Character(row, numberColumn, '0');
            else if (column == numberColumn + 2 && character == ' ' && char.IsAsciiDigit(lastWritten))
                glyph = '-';
        }
        screen.Character(row, column, glyph);
    }

    /// <summary>
    /// In the frame above the view: the moons at both ends of the gap, or a dungeon's level. Above the party window only
    /// the line itself: a page has its title already.
    /// </summary>
    private void WriteAbove(int column, char character, int glyph)
    {
        const char newMoon = '\u0014', lastMoon = '\u001b', line = '\r';
        const int leftColumn = 11, leftPlace = 10, rightPlace = 13, linePiece = 3, phases = 8;
        if (column >= WindowColumn)
        {
            if (character == line)
                screen.Piece(0, column, linePiece);
            return;
        }
        var place = column == leftColumn ? leftPlace : rightPlace;
        if (character is >= newMoon and <= lastMoon)
            screen.Moon(place, (character - newMoon + 1) % phases);
        else
            screen.Character(0, place, glyph);
    }

    private static byte InkOf(ReadOnlySpan<byte> planes)
    {
        byte ink = 0;
        for (var plane = 0; plane < planes.Length; plane++)
            ink |= (byte)((planes[plane] & 1) << plane);
        return ink;
    }

    /// <summary>The character of the Amiga's font for one of the DOS edition's.</summary>
    internal static int Glyph(char character) => character switch
    {
        '\0' => 0x2F,
        '\u0001' => 0x5F,
        '\u0007' => Ultima4AmigaScreen.PartialAnkh,
        '\u000b' => 0x5C,
        '\u000c' => 0x7B,
        // The prompts end with this one, which is empty in the DOS edition.
        '\u0012' => ' ',
        >= '\u001c' and <= '\u001f' => character - 0x1C + 0x7C,
        _ => character & 0x7F
    };

    // Characters

    /// <summary>Only the number of the character whose turn it is.</summary>
    private void InvertTurn(int member) => screen.Toggle(WindowColumn * CellSize, (member + 1) * CellSize, CellSize, CellSize, Red);

    /// <summary>The rest of the line, for a hit.</summary>
    private void InvertHurt(int member)
    {
        const int columns = 14;
        marked ^= 1 << member;
        screen.Toggle((WindowColumn + 1) * CellSize, (member + 1) * CellSize, columns * CellSize, CellSize, Red);
    }

    // View

    /// <summary>
    /// A new view is drawn at once. While the same one is shown, it is drawn again with each pass of the program's loop,
    /// which is slower than the DOS edition's.
    /// </summary>
    private void ShowView(Ultima4ViewEvent view)
    {
        screen.SetPalette(view.IsUnderground ? art.DungeonPalette : art.Palette);
        if (!view.IsFight && turn is { } member)
        {
            InvertTurn(member);
            turn = null;
        }
        if (!view.IsFight)
            active = null;
        var isNew = tiles is null || !tiles.Select(Still).SequenceEqual(view.Tiles.Select(Still));
        if (!Passes(view.IsFight ? ShortPassTime : PassTime) && !isNew)
            return;
        if (isNew && tiles is null)
            Cover();
        tiles = view.Tiles;
        for (var i = 0; i < tiles.Length; i++)
        {
            var (row, column) = (i / ViewSize, i % ViewSize);
            var tile = active == (row, column) && passes % 4 == 0 ? ActiveTile : tiles[i];
            screen.Tile(Ultima4AmigaScreen.ViewLeft + column * TileSize, ViewTop + row * TileSize, tile);
        }
    }

    /// <summary>A tile without the pose of the moment.</summary>
    private static int Still(byte tile) => tile switch
    {
        >= 0x90 => tile & ~3,
        >= 0x84 or (>= 0x20 and < 0x30) or (>= 0x50 and < 0x60) => tile & ~1,
        _ => tile
    };

    private bool Passes(double time)
    {
        const double longestDebt = 1.0 / 30;
        if (now < nextPass)
            return false;
        nextPass = Math.Max(nextPass, now - longestDebt) + time;
        passes++;
        screen.Animate(withFlags: sight is null);
        return true;
    }

    private void ShowDungeon(Ultima4DungeonSight seen)
    {
        screen.SetPalette(art.DungeonPalette);
        var isNew = sight is null || (sight.Lit, sight.Facing) != (seen.Lit, seen.Facing) || !sight.Ahead.SequenceEqual(seen.Ahead) ||
            !sight.Left.SequenceEqual(seen.Left) || !sight.Right.SequenceEqual(seen.Right);
        if (isNew)
            Cover();
        sight = seen;
        var passes = Passes(seen.Lit ? ShortPassTime : PassTime);
        if (isNew)
            dungeon.Draw(seen);
        else if (passes)
            dungeon.Redraw();
    }

    // Pictures

    private static readonly string[] codexNames =
        ["honesty", "compassn", "valor", "justice", "sacrific", "honor", "spirit", "humility", "truth", "love", "courage", "key7", "rune-5"];
    /// <summary>The visions of the DOS edition, by the virtue whose place in the Amiga's picture is the same.</summary>
    private static readonly string[] visionNames = ["rune-1", "rune-2", "rune-0", "rune-1", "rune-2", "rune-1", "rune-3", "rune-4"];
    private const string StonesName = "stoncrcl", StonesPicture = "PRTL", VisionPicture = "RUNI";

    private void ShowPicture(string name)
    {
        const int visionWidth = 80, visionRows = 59, visionLeft = 56, visionTop = 60;
        Cover();
        name = Path.GetFileNameWithoutExtension(name).ToLowerInvariant();
        if (Array.IndexOf(codexNames, name) is >= 0 and var codex)
        {
            const int size = Ultima4AmigaArt.CodexSize;
            for (var i = 0; i < size * size; i++)
                screen[Ultima4AmigaScreen.ViewLeft + i % size, ViewTop + i / size] |= art.Codex[codex][i];
        }
        else if (Array.IndexOf(visionNames, name) is >= 0 and var virtue)
            screen.Copy(art.Pictures[VisionPicture].Pixels, art.Runes[virtue * 2], art.Runes[virtue * 2 + 1], visionWidth, visionRows, visionLeft,
                visionTop);
        else if (name == StonesName)
        {
            screen.SetPalette(art.EndingPalette);
            screen.Copy(art.Pictures[StonesPicture].Pixels, 0, 0, Ultima4AmigaScreen.Width, Ultima4AmigaArt.StoryRows, 0, 0);
        }
    }

    /// <summary>The ending leaves the frame: a picture, and pages of text below it.</summary>
    private void ShowEnding(Ultima4EndingPageEvent page)
    {
        const int textRow = 19;
        if (!isEnding)
        {
            isEnding = true;
            Cover();
            screen.Clear();
        }
        screen.Clear(0, Ultima4AmigaArt.StoryRows, Ultima4AmigaScreen.Width, Ultima4AmigaScreen.Height - Ultima4AmigaArt.StoryRows);
        var last = art.EndingPages.Length - 2;
        var text = page.Page < last ? art.EndingPages[page.Page] : art.EndingPages[last] + page.Turns + art.EndingPages[last + 1];
        var (row, column) = (textRow, 0);
        foreach (var letter in text)
            if (letter == '\n')
                (row, column) = (row + 1, 0);
            else
                screen.Character(row, column++, letter);
    }

    // Movement

    /// <summary>Seventeen screens in turn: the view four rows higher and four rows lower. The view is then as it was.</summary>
    public int ShakeSteps => 18;
    /// <summary>The first screen starts the sound, the last one and the view after it stand for a pass each. Measured.</summary>
    public double ShakeStepTime(int step) => (step == 0 || step >= ShakeSteps - 2 ? 8 : 4) / FrameRate;
    public double ShakePreparation => 7 / FrameRate;

    public void Shake(int step)
    {
        const int distance = 4, rows = 180, top = 8, left = Ultima4AmigaScreen.ViewLeft, width = Ultima4AmigaScreen.ViewPixels;
        if (step == 0)
            kept = screen.Snapshot();
        screen.Copy(kept, left, top, width, rows + distance, left, top);
        if (step == ShakeSteps - 1)
            return;
        if (step % 2 == 0)
            screen.Copy(kept, left, top + distance, width, rows, left, top);
        else
            screen.Copy(kept, left, top, width, rows, left, top + distance);
    }

    /// <summary>The two halves of the view move a pixel to their sides in each step.</summary>
    public int RevealSteps => 88;
    /// <summary>A copy of the whole screen and two of its parts; before the last step only the copy. Measured.</summary>
    public double RevealStepTime(int step) => (step == RevealSteps - 1 ? 3 : 5) / FrameRate;
    /// <summary>The program first draws the picture where it is not seen.</summary>
    public double RevealPreparation => 43 / FrameRate;

    public void Reveal(string picture, int step)
    {
        const int left = Ultima4AmigaScreen.ViewLeft, half = Ultima4AmigaScreen.ViewPixels / 2, rows = 171;
        if (step == 1)
        {
            kept = screen.Snapshot();
            screen.ClearView();
            ShowPicture(picture);
            revealed = screen.Snapshot();
        }
        screen.Copy(revealed, 0, 0, Ultima4AmigaScreen.Width, Ultima4AmigaScreen.Height, 0, 0);
        if (step >= half)
            return;
        screen.Copy(kept, left + step, ViewTop, half - step, rows, left, ViewTop);
        screen.Copy(kept, left + half, ViewTop, half - step, rows, left + half + step, ViewTop);
    }
}
