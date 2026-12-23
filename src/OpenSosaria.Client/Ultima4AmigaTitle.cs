using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Shows the title, the menu and the story as the Amiga edition does, from what the title session reports for the DOS
/// edition's pictures. See docs/re/ultima4/amiga-title.md.
/// </summary>
internal sealed class Ultima4AmigaTitle
{
    private const int CellSize = Ultima4AmigaScreen.CellSize, Width = Ultima4AmigaScreen.Width;
    private const byte Red = Ultima4AmigaScreen.Red;
    private const string TitleFile = "TITLE.EGA", FigureFile = "ANIMATE.EGA", AbacusFile = "ABACUS.EGA";
    /// <summary>The box below the title begins here, and stands eight rows lower than in the DOS edition, in the picture too.</summary>
    private const int BoxTop = 0x60, BoxShift = CellSize;
    private const int StoryRows = Ultima4AmigaArt.StoryRows;

    /// <summary>The pictures of the story by the names of the DOS edition's files.</summary>
    private static readonly Dictionary<string, string> storyPictures = new()
    {
        ["TREE.EGA"] = "TREE", ["PORTAL.EGA"] = "PRTL", ["OUTSIDE.EGA"] = "LOOK", ["INSIDE.EGA"] = "FAIR", ["WAGON.EGA"] = "WAGN",
        ["GYPSY.EGA"] = "GYPS"
    };
    private static readonly string[] cardFiles = ["HONCOM.EGA", "VALJUS.EGA", "SACHONOR.EGA", "SPIRHUM.EGA"];

    private readonly Ultima4AmigaArt art;
    private readonly Ultima4AmigaScreen screen;
    private readonly byte[] ground, parts, figures;
    private bool tellsStory, hasSlots, menuCleared, showsMenu, sinks;
    private int lastStep = -1;
    // The dissolve has a generator of its own, which starts from these.
    private byte dissolveLow = 0x35, dissolveHigh = 0x9B;

    internal Ultima4AmigaTitle(Ultima4AmigaScreen screen, Ultima4AmigaArt art)
    {
        (this.screen, this.art) = (screen, art);
        parts = art.Pictures["ANIM"].Pixels;
        figures = [.. parts];
        // The abacus stands between the figures and is taken out, so that nothing of it goes with them.
        for (var y = 0; y < StoryRows; y++)
            figures.AsSpan(y * Width + AbacusLeft, AbacusWidth).Clear();
        ground = [.. art.Pictures["BGND"].Pixels];
        // The sheet has a line to the left of the name, which this edition never shows.
        for (var y = 0; y < GuideRows; y++)
            ground[y * Width + GuideColumn] = 0;
        // The names of the cards stand in the title picture, where the view will be.
        for (var y = CaptionTop; y < CaptionTop + CaptionRows; y++)
            ground.AsSpan(y * Width + CaptionLeft, CaptionsWidth).Clear();
    }

    private const int GuideColumn = 48, GuideRows = 80;
    private const int AbacusLeft = 136, AbacusWidth = 45;
    private const int CaptionLeft = 8, CaptionTop = 112, CaptionsWidth = 160, CaptionRows = 64;

    /// <summary>For each byte of the last dissolve, whether it was drawn with a sound, or was empty.</summary>
    internal List<bool> Hiss { get; } = [];

    internal void Show(Ultima4Event value)
    {
        switch (value)
        {
            case Ultima4TextEvent text: Write(text); break;
            case Ultima4FlowTileEvent { Tile: 0 }: screen.Animate(withFlags: true); break;
            case Ultima4TitlePictureEvent picture:
                sinks = false;
                tellsStory |= storyPictures.ContainsKey(picture.File);
                break;
            case Ultima4TitleCopyEvent copy: Copy(copy); break;
            case Ultima4TitleDissolveEvent copy: Dissolve(copy); break;
            case Ultima4TitlePointEvent point: Point(point); break;
            case Ultima4TitleViewEvent view: ShowView(view); break;
            case Ultima4TitleClearEvent clear: Clear(clear); break;
        }
    }

    // Title

    private void Point(Ultima4TitlePointEvent point)
    {
        const int line = 2, lineEnd = 240, lastPoint = 0xED;
        // The line under the first words is part of the picture. The points of the signature are added.
        if (point.Colour == line)
        {
            // This edition's line is two pixels longer.
            for (var x = point.Column + 1; x <= (point.Column == lastPoint ? lineEnd : point.Column + 1); x++)
                screen[x, point.Row] = ground[point.Row * Width + x];
        }
        else
            screen[point.Column, point.Row] |= Red;
    }

    private void Copy(Ultima4TitleCopyEvent copy)
    {
        if (tellsStory)
        {
            TellStory(copy);
            return;
        }
        const int subtitleTop = 0x50, subtitleEnd = 0x5D;
        if (copy.File == FigureFile)
        {
            screen.Copy(figures, FigureLeft(copy.FromColumn), copy.FromRow, FigureWidth, copy.Rows, copy.Column * CellSize, copy.Row);
            return;
        }
        var isBox = copy.File == TitleFile && copy.Row >= BoxTop;
        var shift = isBox ? BoxShift : copy.Row >= subtitleTop && copy.FromRow < subtitleEnd ? 1 : 0;
        screen.Copy(ground, copy.FromColumn * CellSize, copy.FromRow + (isBox ? BoxShift : 0), copy.Width * CellSize, copy.Rows,
            copy.Column * CellSize, copy.Row + shift);
    }

    private const int FigureWidth = 48;

    /// <summary>
    /// The six poses of a column of the sheet stand in the same order in both editions, but the columns stand elsewhere: 0, 7 and
    /// 14 there for the left figure, and 34, 28 and 22 for the right one.
    /// </summary>
    private static int FigureLeft(int fromColumn)
    {
        const int leftSpacing = 7, rightColumn = 0x22, rightSpacing = 6, firstRight = 0x16, rightLeft = 0xB0;
        return fromColumn < firstRight ? fromColumn / leftSpacing * FigureWidth :
            rightLeft + (rightColumn - fromColumn) / rightSpacing * FigureWidth;
    }

    private void Dissolve(Ultima4TitleDissolveEvent copy)
    {
        // The picture has lines beside the title that this edition leaves out.
        const int step = 0x1D, choices = 8, firstColumn = 7, lastColumn = 32;
        // The DOS edition draws each step twice on a fast machine.
        if (copy.Step == lastStep)
            return;
        if (copy.Step == 0)
            (dissolveLow, dissolveHigh) = (0x35, 0x9B);
        lastStep = copy.Step;
        Hiss.Clear();
        for (var row = 0; row < copy.Rows; row++)
            for (var column = firstColumn - copy.FromColumn; column <= lastColumn - copy.FromColumn; column++)
            {
                var from = ground.AsSpan((copy.FromRow + row) * Width + (copy.FromColumn + column) * CellSize, CellSize);
                if (from.IndexOfAnyExcept((byte)0) < 0)
                {
                    Hiss.Add(false);
                    continue;
                }
                var sum = (byte)(dissolveLow + step);
                (dissolveLow, dissolveHigh) = ((byte)(sum + dissolveHigh), sum);
                Hiss.Add(dissolveLow + copy.Step < 256);
                var mask = art.Dissolve[copy.Step + dissolveLow % choices];
                for (var x = 0; x < CellSize; x++)
                    screen[(copy.Column + column) * CellSize + x, copy.Row + row] = (mask << x & 0x80) != 0 ? from[x] : (byte)0;
            }
    }

    private void ShowView(Ultima4TitleViewEvent view)
    {
        const int top = 104, across = 19, size = Ultima4AmigaScreen.TileSize;
        for (var i = 0; i < view.Tiles.Length; i++)
        {
            var (x, y) = (CellSize + i % across * size, top + i / across * size);
            if (view.IntoPicture is null)
            {
                screen.Tile(x, y + BoxShift, view.Tiles[i]);
                continue;
            }
            var points = screen.TilePixels(view.Tiles[i]);
            for (var row = 0; row < size; row++)
                points.Slice(row * size, size).CopyTo(ground.AsSpan((y + BoxShift + row) * Width + x));
        }
    }

    private void Clear(Ultima4TitleClearEvent clear)
    {
        var edge = clear.InsideFrame ? CellSize : 0;
        var shift = clear.InsideFrame ? BoxShift : 0;
        (menuCleared, showsMenu) = (clear.InsideFrame, false);
        screen.Clear(edge, clear.FirstRow + shift, Width - 2 * edge, clear.EndRow - clear.FirstRow);
    }

    // Text

    /// <summary>The lines of the menu that this edition has. The last of the Amiga's makes a disk to play from.</summary>
    private static readonly (int Row, int Column)[] menuPlaces = [(15, 2), (17, 15), (19, 11), (20, 13), (21, 11)];

    private void Write(Ultima4TextEvent text)
    {
        const int firstMenuRow = 14, cursorRow = 16, cursorColumn = 24, amigaCursorRow = 17, amigaCursorColumn = 23;
        if (menuCleared && text.Row == firstMenuRow)
        {
            showsMenu = true;
            for (var i = 0; i < menuPlaces.Length; i++)
                Write(menuPlaces[i].Row, menuPlaces[i].Column, art.Menu[i]);
        }
        menuCleared = false;
        if (!showsMenu)
            Write(tellsStory ? text.Row : text.Row + 1, text.Column, text.Text);
        else if ((text.Row, text.Column) == (cursorRow, cursorColumn))
            Write(amigaCursorRow, amigaCursorColumn, text.Text);
    }

    private void Write(int row, int column, string text)
    {
        foreach (var letter in text)
            screen.Character(row, column++, Ultima4AmigaDisplay.Glyph(letter));
    }

    // Story

    private void TellStory(Ultima4TitleCopyEvent copy)
    {
        const int portalWidth = 3, cardWidth = 12;
        if (Array.IndexOf(cardFiles, copy.File) is >= 0 and var sheet)
            ShowCard(sheet * 2 + (copy.FromColumn == RightCardColumn ? 1 : 0), copy.Column == RightCardColumn);
        else if (copy.File == AbacusFile)
        {
            if (copy.Width >= cardWidth)
                ShowAbacus();
            else
                ShowBead(copy);
        }
        else if (copy.Width == portalWidth)
            MovePortal(copy);
        else if (storyPictures.TryGetValue(copy.File, out var name))
        {
            var picture = art.Pictures[name];
            screen.SetPalette(picture.Palette!);
            screen.Copy(picture.Pixels, 0, 0, Width, StoryRows, 0, 0);
        }
    }

    /// <summary>
    /// The portal grows from the ground in every second column, and goes when the picture is put back from the top. The
    /// DOS edition reports 24 heights, which stand for the 31 and 60 of this one.
    /// </summary>
    private void MovePortal(Ultima4TitleCopyEvent copy)
    {
        const int steps = 24, sinkingColumn = 3, bottom = 90, height = 31, left = 73, right = 99, goneTop = 46, goneRows = 60, goneWidth = 181;
        if (copy.FromRow != StoryRows)
            return;
        var tree = art.Pictures["TREE"].Pixels;
        if (copy.FromColumn == sinkingColumn)
        {
            sinks = true;
            screen.Copy(tree, 0, goneTop, goneWidth, goneRows * copy.Rows / steps, 0, goneTop);
            return;
        }
        if (sinks)
            return;
        for (var i = 0; i < (height * copy.Rows + steps - 1) / steps; i++)
            for (var x = left; x <= right; x += 2)
                screen[x, bottom - i] = tree[0];
    }

    // Abacus and cards

    private const int RightCardColumn = 0x1B;

    /// <summary>A part of the sheet whose end is then drawn again a pixel further each time, which stretches it.</summary>
    private void Stretch(int from, int width, int rows, int x, int y, int end, int firstX, int lastX)
    {
        screen.Copy(parts, from, 0, width, rows, x, y);
        for (var at = firstX; at <= lastX; at++)
            screen.Copy(parts, end, 0, from + width - end, rows, at, y);
    }

    private void ShowAbacus()
    {
        hasSlots = false;
        screen.SetPalette(art.Pictures["CRDS"].Palette!);
        Stretch(166, 15, StoryRows, 0, 0, 173, 8, 312);
        Stretch(136, 19, 126, 114, SlotTop, 145, 124, 200);
    }

    private const int SlotTop = 16;

    /// <summary>The places of the two cards, which appear with the first of them.</summary>
    private void ShowSlots()
    {
        const int slotLeft = 15, slotWidth = 88, slotRows = 122, rightSlot = 218;
        hasSlots = true;
        Stretch(155, 11, slotRows, slotLeft, SlotTop, 160, 21, 97);
        screen.Copy(screen.Snapshot(), slotLeft, SlotTop, slotWidth, slotRows, rightSlot, SlotTop);
    }

    private void ShowCard(int virtue, bool isRight)
    {
        const int cardWidth = 80, cardRows = 95, captionRows = 16, left = 19, right = 222, top = 20, captionTop = 118, inRow = 4;
        if (!hasSlots)
            ShowSlots();
        var x = isRight ? right : left;
        screen.Copy(art.Pictures["CRDS"].Pixels, cardWidth * (virtue % inRow), cardRows * (virtue / inRow), cardWidth, cardRows, x, top);
        screen.Copy(art.Pictures["BGND"].Pixels, CaptionLeft + cardWidth * (virtue / inRow), CaptionTop + captionRows * (virtue % inRow), cardWidth,
            captionRows, x, captionTop);
    }

    private void ShowBead(Ultima4TitleCopyEvent copy)
    {
        const int lostColumn = 3, firstColumn = 16, firstRow = 0x18, spacing = 14;
        const int chosen = 136, other = 145, beadTop = 126, width = 9, rows = 13, left = 126, top = 30;
        var (virtue, answer) = (copy.Column - firstColumn, (copy.Row - firstRow) / spacing);
        screen.Copy(parts, copy.FromColumn == lostColumn ? other : chosen, beadTop, width, rows, left + width * virtue, top + spacing * answer);
    }
}
