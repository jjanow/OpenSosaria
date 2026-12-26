namespace OpenSosaria.Core;

/// <summary>A picture file, by its place in the program's list of names (25ea).</summary>
public enum Ultima5PictureFile
{
    Letters = 1, Signature, Title, Tiles, Items, DungeonWalls1, DungeonWalls2, DungeonWalls3,
    Monsters0, Monsters1, Monsters2, Monsters3, Monsters4, Monsters5, Monsters6, Monsters7,
    Creation, StoryTitles, Story1, Story2, Story3, Story4, Story5, Story6, Ending1, Ending2, Ultima, Acknowledgements, EndingScreen,
    /// <summary>The words that the flames burn in. The program names this file apart from the list.</summary>
    BurntWords
}

/// <summary>The opening and the menu (INTRO). See docs/re/ultima5/title.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>
    /// What the program holds in memory while no game is loaded. It keeps this where the saved game has the party's place (5893).
    /// </summary>
    private const byte HoldsPictures = 0x40, HoldsTiles = 0x41, HoldsShow = 0x42;
    private const byte FrameSide = 0x7F, BottomRightCorner = 0x7E;
    private const string NewGameFile = "INIT.GAM", SavedGameFile = "SAVED.GAM", SavedObjectsFile = "SAVED.OOL", BritanniaObjectsFile = "BRIT.OOL",
        UnderworldObjectsFile = "UNDER.OOL";

    /// <summary>Starts the program: the title, the menu, and the game once one is loaded. It ends when the party quits.</summary>
    public void Begin() => Start(async () =>
    {
        await RunTitle();
        await Play();
    });

    /// <summary>Looks for a typed key and goes on at once if there is none (routine 1d5e).</summary>
    private Task<ushort> LookForKey()
    {
        (turnsLeft, showsCursor, idle) = (1, false, null);
        return Wait(Ultima5Wait.Look, Ultima5Input.AnyKey, "");
    }

    /// <summary>A key with nothing on the screen to show the wait.</summary>
    private Task<ushort> ReadAnyKey() => ReadKey(cursor: false);

    /// <summary>Looks for a key at each of a number of ticks (INTRO_8b0e).</summary>
    private async Task<bool> IsLeftAlone(int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            if (await LookForKey() != 0)
                return false;
            Pause(1);
        }
        return true;
    }

    /// <summary>A part of a picture file, without (routine 1044) or with see-through pixels (0d4c).</summary>
    private void DrawPicture(Ultima5PictureFile file, int part, int x, int y) => Draw(Ultima5Drawing.Picture, (int)file, part, x, y);
    private void DrawSprite(Ultima5PictureFile file, int part, int x, int y, int flags = 0) => Draw(Ultima5Drawing.Sprite, (int)file, part, flags, x, y);

    /// <summary>A rectangle of the hidden page appears dot by dot (routine 0f46).</summary>
    private void DissolveArea(int left, int top, int right, int bottom) => Draw(Ultima5Drawing.Dissolve, left, top, right, bottom, 0);

    private void ClearPage(int page)
    {
        SelectPage(page);
        Put(ClearWindow);
    }

    /// <summary>From the start of the program until a saved game is in memory (INTRO_8b46).</summary>
    internal async Task RunTitle()
    {
        DefineWindow(WholeScreen, 0, 0, LastTextColumn, LastTextRow);
        SelectWindow(WholeScreen);
        Font = Letters;
        var goesOn = UpperCased(await LookForKey()) == 'J';
        if (goesOn)
        {
            Put(ClearWindow);
            Put(CentreOn);
            MoveCursor(11, 0);
            PrintText("title-journey");
            Put(CentreOff);
            State.Location = HoldsTiles;
        }
        else
            await ShowOpening();
        Random.State = TimeSeed();
        while (true)
        {
            DefineWindow(WholeScreen, 1, 16, 38, 23);
            SelectWindow(WholeScreen);
            Put(ClearWindow);
            DefineWindow(WholeScreen, 0, 0, LastTextColumn, LastTextRow);
            DefineWindow(PartyWindow, 24, 1, 39, 9);
            DefineWindow(MessageWindow, 24, 11, 39, 23);
            switch (goesOn ? 'J' : await ChooseFromMenu())
            {
                case 'A':
                    State.Location = HoldsPictures;
                    await ShowAcknowledgements();
                    break;
                case 'C':
                    await CreateCharacter();
                    await ReturnToTitle();
                    break;
                case 'J':
                    if (LoadGame())
                        return;
                    PrintText("no-game");
                    PrintText("no-game-create");
                    PrintText("no-game-transfer");
                    await ReadKey();
                    SelectWindow(WholeScreen);
                    Put(ClearWindow);
                    ClearPage(1);
                    SelectPage(0);
                    await ShowTitlePicture(burns: false);
                    goesOn = false;
                    break;
                case 'R':
                    PlayMusic(Ultima5Music.Show);
                    await RunShow();
                    PlayMusic(Ultima5Music.Silence);
                    break;
                case 'T':
                    Put(ClearWindow);
                    await TransferCharacter();
                    await ReturnToTitle();
                    break;
                case 'U':
                    await TellStory();
                    await ShowTitlePicture(burns: false);
                    break;
            }
        }

        async Task ReturnToTitle()
        {
            DefineWindow(WholeScreen, 0, 0, LastTextColumn, LastTextRow);
            SelectWindow(WholeScreen);
            Put(ClearWindow);
            ClearPage(1);
            await ShowTitlePicture(burns: false);
            PrepareFlames();
            SelectPage(0);
        }
    }

    private static byte UpperCased(ushort key) => (byte)Ultima5Keys.UpperCase((byte)key);

    /// <summary>The logo, the maker's signature, the title in flames and the show. A key ends them.</summary>
    private async Task ShowOpening()
    {
        const int titleLine = 7, presents = 8, by = 9, pause = 20;
        Report(new Ultima5SceneEvent(Ultima5Scene.Title));
        // The path of the pen lies where a saved game comes later, as in the program.
        files.Read("BRITISH.PTH").AsSpan().CopyTo(State.Save);
        var isWatched = await SpinLogo();
        SelectPage(1);
        Fill(0, 140, ScreenRight, ScreenBottom);
        DrawPicture(Ultima5PictureFile.Title, titleLine, 108, 140);
        CopyArea(1, 0, 140, ScreenRight, ScreenBottom);
        if (isWatched)
        {
            Pause(18);
            isWatched = await IsLeftAlone(pause);
        }
        if (isWatched)
        {
            Put(ClearWindow);
            DrawPicture(Ultima5PictureFile.Title, presents, 152, 0);
            CopyPage(1, 0);
            isWatched = await IsLeftAlone(pause);
            if (isWatched)
            {
                SelectPage(0);
                isWatched = await WriteSignature();
                SelectPage(1);
            }
            DrawPicture(Ultima5PictureFile.Signature, 0, 24, 66);
            CopyPage(1, 0);
            DrawPicture(Ultima5PictureFile.Title, by, 104, 160);
            CopyPage(1, 0);
            if (isWatched)
                isWatched = await IsLeftAlone(pause);
        }
        State.Location = HoldsPictures;
        Put(ClearWindow);
        SelectPage(0);
        await ShowTitlePicture(isWatched);
        if (!isWatched)
            return;
        PlayMusic(Ultima5Music.Show);
        await RunShow();
        PlayMusic(Ultima5Music.Silence);
    }

    /// <summary>
    /// The seven lines of the logo turn about their middle like cards, one after another (routine 0d72). Each opens over seven
    /// pictures and closes over six; the last one stays.
    /// </summary>
    /// <returns>Whether no key ended it.</returns>
    private async Task<bool> SpinLogo()
    {
        const int lines = 7, opening = 7, frames = 13;
        SelectPage(1);
        SetColour(Black);
        Fill(0, 0, ScreenRight, ScreenBottom);
        var y = 0;
        for (var line = 0; line < lines; line++)
        {
            DrawPicture(Ultima5PictureFile.Title, line, (ScreenRight + 1 - rules.LogoWidth(line)) / 2, y);
            y += rules.LogoHeight(line);
        }
        SelectPage(0);
        for (var line = 0; line < lines; line++)
            for (var frame = 0; frame < (line == lines - 1 ? opening : frames); frame++)
            {
                Draw(Ultima5Drawing.Spin, line, frame);
                if (await LookForKey() == 0)
                    continue;
                Draw(Ultima5Drawing.Spin, lines - 1, opening - 1);
                return false;
            }
        return true;
    }

    /// <summary>The maker's signature is written as with a pen, in four strokes (INTRO_8210).</summary>
    private async Task<bool> WriteSignature()
    {
        var position = 0;
        foreach (var (x, y) in ((int, int)[])[(0x2C, 0x44), (0x40, 0x5E), (0x8F, 0x4E), (0xA7, 0x69)])
            if ((position = await WriteStroke(position, x, y)) == 0)
                return false;
        return true;
    }

    /// <summary>
    /// Each byte moves the pen: the low half down, the high half to the right, each three bits and a sign. A step of more
    /// than two pixels is made with the pen lifted. A zero ends the stroke.
    /// </summary>
    /// <returns>Where the next stroke starts, or 0 after a key.</returns>
    private async Task<int> WriteStroke(int position, int x, int y)
    {
        const int longest = 2, stepsPerTick = 32;
        SetColour(White);
        for (var isDown = true; position < State.Save.Length; position++)
        {
            if (isDown)
                Draw(Ultima5Drawing.Point, x, y);
            var step = State.Save[position];
            int down = step & 7, right = step >> 4 & 7;
            isDown = down <= longest && right <= longest;
            y += (step & 8) != 0 ? -down : down;
            x += (step & 0x80) != 0 ? -right : right;
            if (await LookForKey() != 0)
                return 0;
            if (position % stepsPerTick == 0)
                Pause(1);
            if (step == 0)
                break;
        }
        return position + 1;
    }

    /// <summary>The name of the game over the flames and the empty menu (INTRO_8770).</summary>
    internal async Task ShowTitlePicture(bool burns)
    {
        const int bottom = 100;
        Report(new Ultima5SceneEvent(Ultima5Scene.Title, 2));
        State.Location = HoldsPictures;
        ClearPage(0);
        SelectPage(1);
        DrawSprite(Ultima5PictureFile.Ultima, 0, 0, 0);
        if (burns)
        {
            DissolveArea(0, 0, ScreenRight, bottom);
            burns = await LookForKey() == 0;
        }
        if (!burns)
            CopyArea(1, 0, 0, ScreenRight, bottom);
        PrepareFlames();
        if (burns)
            Draw(Ultima5Drawing.Flames, 1, (int)Ultima5PictureFile.BurntWords);
        SelectPage(0);
        MoveFlames();
        DrawMenuFrame();
    }

    /// <summary>The four pictures of the flames go to the hidden page (INTRO_81d0).</summary>
    private void PrepareFlames()
    {
        const int pictures = 4, height = 50;
        ClearPage(1);
        for (var i = 0; i < pictures; i++)
            DrawSprite(Ultima5PictureFile.Ultima, i + 1, 16, i * height);
    }

    /// <summary>The flames show their next picture (INTRO_a250).</summary>
    private void MoveFlames()
    {
        Pause(1);
        Draw(Ultima5Drawing.Flames, 0);
    }

    /// <summary>The frame of the menu (INTRO_86a0).</summary>
    private void DrawMenuFrame()
    {
        DrawTextFrame(15, 8);
        SetColour(White);
        Line(7, 127, 312, 127);
        LineTo(312, 192);
        LineTo(7, 192);
        LineTo(7, 127);
        Current.Colour = White;
    }

    /// <summary>A blue frame of characters over the width of the screen.</summary>
    private void DrawTextFrame(int top, int rows)
    {
        const int inner = LastTextColumn - 1;
        Current.Colour = Blue;
        MoveCursor(top, 0);
        Put(TopLeftCorner);
        Repeat(FrameSide, inner);
        Put(TopRightCorner);
        for (var i = 0; i < rows; i++)
        {
            Put(FrameSide);
            MoveCursor(Current.Row, LastTextColumn);
            Put(FrameSide);
        }
        Put(BottomLeftCorner);
        Repeat(FrameSide, inner);
        if (top + rows + 1 == LastTextRow)
            PutInPlace(BottomRightCorner);
        else
            Put(BottomRightCorner);
    }

    private void Repeat(byte code, int count)
    {
        for (var i = 0; i < count; i++)
            Put(code);
    }

    /// <summary>The plain edge where the menu's title was.</summary>
    private void ClearMenuTitle(int right)
    {
        SetColour(Blue);
        Fill(120, 120, right, 126);
        SetColour(White);
        Line(120, 127, right, 127);
    }

    /// <summary>A title in the middle of the lower frame (INTRO_85fe).</summary>
    private void ShowBottomTitle(string title)
    {
        var column = 18 - title.Length / 2;
        int left = column * CellSize, right = (title.Length + column + 2) * CellSize;
        SetColour(Blue);
        Fill(8, 193, left, ScreenBottom);
        Fill(right, 193, 311, ScreenBottom);
        SetColour(White);
        Line(8, 192, left, 192);
        Line(right, 192, 311, 192);
        MoveCursor(LastTextRow, column);
        OpenTitle();
        Print(title);
        CloseTitle();
    }

    /// <summary>The letters of the menu's lines (3270) and the columns that they start in.</summary>
    private const string MenuKeys = "JCTUAR";
    private static ReadOnlySpan<byte> MenuColumns => [12, 9, 8, 9, 11, 10];

    /// <summary>The six lines of the menu, one of them marked (INTRO_887c).</summary>
    private void ShowMenu(int marked)
    {
        for (var i = 0; i < MenuKeys.Length; i++)
        {
            if (i == marked)
                Put(Invert);
            MoveCursor(17 + i, MenuColumns[i]);
            Put((byte)' ');
            Print(text["menu", i]);
            Put((byte)' ');
            if (i == marked)
                Put(Invert);
        }
    }

    /// <summary>
    /// The choice from the menu. When nobody touches a key for a while, the show runs again. A letter marks its line, but
    /// the arrows go on from where they were.
    /// </summary>
    private async Task<char> ChooseFromMenu()
    {
        const int patience = 200;
        PlayMusic(Ultima5Music.Title);
        ShowBottomTitle(text["copyright"]);
        ShowMenu(0);
        var marked = 0;
        while (true)
        {
            MoveCursor(15, 15);
            OpenTitle();
            PrintText("menu-select");
            CloseTitle();
            MoveCursor(15, 23);
            var key = UpperCased(await ReadKey(Ultima5Input.List, MenuKeys, patience, meanwhile: MoveFlames));
            switch (key)
            {
                case 0:
                    return 'R';
                case (byte)Ultima5Keys.Enter or (byte)Ultima5Keys.Space:
                    PlayMusic(Ultima5Music.Silence);
                    return MenuKeys[marked];
                case West or North:
                    marked = (marked + MenuKeys.Length - 1) % MenuKeys.Length;
                    ShowMenu(marked);
                    break;
                case East or South:
                    marked = (marked + 1) % MenuKeys.Length;
                    ShowMenu(marked);
                    break;
                default:
                    var line = MenuKeys.IndexOf((char)key);
                    if (line < 0)
                        break;
                    ShowMenu(line);
                    if (MenuKeys[line] != 'A')
                        PlayMusic(Ultima5Music.Silence);
                    return MenuKeys[line];
            }
        }
    }

    /// <summary>
    /// Who made the game, on a scroll that opens from the middle over the menu and closes again (INTRO_88ee).
    /// </summary>
    internal async Task ShowAcknowledgements()
    {
        const Ultima5PictureFile scroll = Ultima5PictureFile.Acknowledgements;
        const int top = 0x3F, middle = 0x90, rightRoll = 0xA0, step = 8, width = 0x90, writing = 1, left = 0, right = 2;
        Report(new Ultima5SceneEvent(Ultima5Scene.Title, 1));
        PlayMusic(Ultima5Music.Title);
        SelectPage(1);
        DrawSprite(scroll, writing, 16, top);
        SelectPage(0);
        for (var y = ScreenBottom; y >= top; y--)
        {
            DrawSprite(scroll, left, middle, y);
            DrawSprite(scroll, right, rightRoll, y);
        }
        for (var i = 0; i < width; i += step)
        {
            DrawSprite(scroll, left, middle - step - i, top);
            CopyArea(1, middle + step - i, top, middle + 2 * step - 1 - i, ScreenBottom);
            DrawSprite(scroll, right, rightRoll + step + i, top);
            CopyArea(1, rightRoll + i, top, rightRoll + step - 1 + i, ScreenBottom);
            Pause(1);
        }
        // What the scroll uncovers when it closes.
        ClearPage(1);
        DrawSprite(Ultima5PictureFile.Ultima, 1, 16, top + 2);
        DrawMenuFrame();
        ShowMenu(4);
        await ReadAnyKey();
        SelectPage(0);
        for (var i = width - step; i >= 0; i -= step)
        {
            DrawSprite(scroll, left, middle - i, top);
            CopyArea(1, middle - step - i, top, middle - 1 - i, ScreenBottom);
            DrawSprite(scroll, right, rightRoll + i, top);
            CopyArea(1, rightRoll + 2 * step + i, top, rightRoll + 3 * step - 1 + i, ScreenBottom);
            Pause(1);
        }
        for (var y = top; y < ScreenBottom; y++)
        {
            DrawSprite(scroll, left, middle, y + 1);
            DrawSprite(scroll, right, rightRoll, y + 1);
            CopyArea(1, middle, y, rightRoll + 15, y);
        }
        CopyArea(1, middle, ScreenBottom, rightRoll + 15, ScreenBottom);
        Report(new Ultima5SceneEvent(Ultima5Scene.Title, 2));
        PrepareFlames();
        SelectPage(0);
    }

    /// <summary>
    /// Journey Onward: the game's screen and the saved game. The objects of both worlds are parted into the files that the
    /// game keeps them in while it is played.
    /// </summary>
    private bool LoadGame()
    {
        const int half = Ultima5Object.Length * Ultima5Object.Count;
        Report(new Ultima5SceneEvent(Ultima5Scene.View));
        DrawFrame();
        SetWind(0);
        SelectWindow(MessageWindow);
        MoveCursor(12, 0);
        State.Location = HoldsTiles;
        files.Read(SavedGameFile).AsSpan(0, Ultima5State.SaveLength).CopyTo(State.Save);
        if (State.Character(0).Name.Length == 0)
            return false;
        LoadAutomap();
        files.Read(SavedObjectsFile).AsSpan(0, State.Away.Length).CopyTo(State.Away);
        files.Write(BritanniaObjectsFile, State.Away.AsSpan(0, half));
        files.Write(UnderworldObjectsFile, State.Away.AsSpan(half, half));
        if (State.IsOutdoors && State.Floor != 0)
            files.Write(UnderworldObjectsFile, State.Away.AsSpan(half, half));
        SetWind(-1);
        PlayMusicOfPlace();
        return true;
    }
}
