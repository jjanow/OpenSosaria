using System.Globalization;

namespace OpenSosaria.Core;

/// <summary>Lord British's prison behind the mirror and the end of the game (ENDGAME). See docs/re/ultima5/shrines-and-ending.md.</summary>
public sealed partial class Ultima5Session
{
    private const int KingObject = 31, OrbObject = 6;
    private const string EndingTexts = "ENDMSG.DAT", EndingPages = "END.DAT";

    /// <summary>The texts of ENDMSG.DAT in their order.</summary>
    private enum EndingText { Greeting, HasBox, HasItIndeed, BoxOpens, Orb1, Orb2, Orb3, Orb4, Orb5, OrbGoes, WithoutBox }

    /// <summary>
    /// Whether only drawing takes time and the program does not pause, as in the FM Towns edition with its sound. That one looks at the king for fewer turns.
    /// </summary>
    public bool HasDrawnPace { get; set; }
    private int LongLook => HasDrawnPace ? 15 : 40;

    private void PrintEnding(EndingText number) => Print(ListedText(EndingTexts, (int)number));

    /// <summary>
    /// The party finds Lord British (ENDGAME_a8d8). With his box they all go home and the game is won. Without it they stay for ever.
    /// Neither comes back from here.
    /// </summary>
    internal async Task EndGame()
    {
        const byte king = 0x7C, middle = 5;
        State.Acting = Nowhere;
        ShowParty();
        Draw(Ultima5Drawing.Effect, 4);
        LoadScene(EndingScene);
        for (var index = 0; index < Ultima5Object.Count; index++)
            Show(State.Object(index), 0);
        var british = State.Object(KingObject);
        Show(british, king);
        (british.X, british.Y, british.Animation) = (middle, 8, 0);
        Watch(LongLook);
        WalkTo(3, middle, KingObject);
        for (var member = 0; member < State.PartyCount; member++)
            JoinKing(member);
        Watch(LongLook);
        PrintEnding(EndingText.Greeting);
        Print(State.Character(0).Name);
        PrintText("ending-name-end");
        await ReadCommandKey(Ultima5Input.AnyKey);
        PrintEnding(EndingText.HasBox);
        var says = await SaysYes();
        if (!says)
        {
            PrintEnding(EndingText.HasItIndeed);
            says = await SaysYes();
        }
        if (!says || State.SandalwoodBox == 0)
            await StayForEver();
        await GoHome();
        await TellEnding();
        WriteCertificate();
        HasEnded = true;
        await Never();
    }

    /// <summary>Whether the game was won and its last page is shown.</summary>
    public bool HasEnded { get; private set; }

    /// <summary>Whether the party stays with the king for ever. The view goes on, but no key does anything any more.</summary>
    public bool IsHeldForEver { get; private set; }

    /// <summary>Nothing goes on after this. The program loops until the computer is turned off.</summary>
    private static Task Never() => new TaskCompletionSource().Task;

    private async Task<bool> SaysYes()
    {
        int key;
        do
            key = await ReadCommandKey(Ultima5Input.YesNo, "YN");
        while (key is not ('Y' or 'N'));
        PrintText(key == 'Y' ? "ending-yes" : "ending-no");
        return key == 'Y';
    }

    /// <summary>A member comes through the mirror, alive again if need be, and takes a place around the king.</summary>
    private void JoinKing(int member)
    {
        const byte middle = 5, entrance = 9;
        var character = State.Character(member);
        if (character.Status == Ultima5Character.Dead)
        {
            Put((byte)'\n');
            Print(character.Name);
            PrintText("ending-lives");
            character.Status = Ultima5Character.Good;
            character.HitPoints = character.MaximumHitPoints;
            SetColour(White);
            TurnOver(CellSize, CellSize, 0xB7, 0xB7);
            Sweep(1, 5000, 40000, 1, 0x2260);
            ShowParty();
        }
        var self = State.Object(member);
        Show(self, rules.ProfessionTiles[IndexOf("profession-letters", character.Profession)]);
        (self.X, self.Y, self.Animation) = (middle, entrance, 0);
        Cue(Ultima5Cue.Apparition);
        Watch(1);
        WalkTo(rules.EndingRows[member], rules.EndingColumns[member], member);
    }

    private void WalkTo(int row, int column, int index)
    {
        while (StepTo(row, column, index))
        {
        }
    }

    /// <summary>One step on the axis that is farther from the goal, columns first (ENDGAME_a7a0).</summary>
    /// <returns>Whether there was one to take.</returns>
    private bool StepTo(int row, int column, int index)
    {
        var thing = State.Object(index);
        if (thing.Tile == 0 || thing.X == column && thing.Y == row)
            return false;
        if (Math.Abs(thing.X - column) < Math.Abs(thing.Y - row))
            thing.Y += (byte)(row < thing.Y ? -1 : 1);
        else
            thing.X += (byte)(column < thing.X ? -1 : 1);
        SoundWatchedStep();
        return true;
    }

    private void SoundWatchedStep()
    {
        Watch(2);
        SoundSteps();
        Watch(3);
    }

    /// <summary>Without the box nobody leaves. The Avatar and two others take their seats, the rest wander about.</summary>
    private async Task StayForEver()
    {
        PrintText("ending-i-see");
        Watch(LongLook);
        PrintEnding(EndingText.WithoutBox);
        State.Object(0).Y--;
        SoundWatchedStep();
        bool moves;
        do
        {
            moves = StepTo(6, 8, 2);
            moves |= StepTo(1, 4, KingObject);
            moves |= StepTo(4, 8, 0);
        }
        while (moves);
        IsHeldForEver = true;
        while (true)
        {
            await LookForKey();
            foreach (var index in (int[])[1, 3, 4, 5])
                WanderInPrison(index);
        }
    }

    /// <summary>Half of the time one goes to a free cell beside it, if it finds one in eight tries (ENDGAME_a832).</summary>
    private void WanderInPrison(int index)
    {
        const int tries = 8;
        const byte floor = 0x44;
        var thing = State.Object(index);
        if (thing.Tile != 0 && Random.Next(1) != 0)
            for (var i = 0; i < tries; i++)
            {
                int x = thing.X, y = thing.Y;
                switch (Random.Next(3))
                {
                    case 0: x++; break;
                    case 1: x--; break;
                    case 2: y++; break;
                    default: y--; break;
                }
                if (State.View[y * ViewStride + x] != floor)
                    continue;
                (thing.X, thing.Y) = ((byte)x, (byte)y);
                break;
            }
        Watch(1);
    }

    /// <summary>The box holds an orb, which opens a moongate. All go through it.</summary>
    private async Task GoHome()
    {
        const byte box = 0x0E, orb = 8, gate = 0xDC, floor = 0x44, highest = 16, column = 5, row = 4;
        PlayMusic(Ultima5Music.Box);
        Watch(8);
        WalkTo(row, column, 0);
        WalkTo(row + 1, column, 0);
        Watch(4);
        var thing = State.Object(OrbObject);
        Show(thing, box);
        (thing.X, thing.Y, thing.Animation) = (column, row, 0);
        PrintEnding(EndingText.BoxOpens);
        PlayMusic(Ultima5Music.Rescue);
        Watch(LongLook);
        PrintText("ending-he-says");
        for (var part = EndingText.Orb1; part <= EndingText.OrbGoes; part++)
        {
            await ReadCommandKey(Ultima5Input.AnyKey);
            PrintEnding(part);
        }
        Show(thing, orb);
        await ReadCommandKey(Ultima5Input.AnyKey);
        Sweep(1, 10000, 50000, 1, 0x1450);
        Show(thing, 0);
        State.Field[row * Ultima5State.MapSide + column] = gate;
        for (State.GateHeight = 1; State.GateHeight < highest; State.GateHeight++)
            Watch(1);
        Watch(4);
        EnterHomeGate(KingObject);
        for (var member = 0; member < State.PartyCount; member++)
            EnterHomeGate(member);
        for (State.GateHeight = highest - 1; State.GateHeight != 0; State.GateHeight--)
            Watch(1);
        DrawTile(row, column, floor);

        void EnterHomeGate(int index)
        {
            WalkTo(row, column, index);
            Cue(Ultima5Cue.Apparition);
            Show(State.Object(index), 0);
            Watch(1);
        }
    }

    /// <summary>The six pages of the ending and its last picture (ENDGAME_a290).</summary>
    private async Task TellEnding()
    {
        const Ultima5PictureFile titles = Ultima5PictureFile.StoryTitles;
        const int pages = 6, right = 319, bottom = 199;
        PlayMusic(Ultima5Music.Epilogue);
        SelectPage(1);
        SetColour(Black);
        Fill(0, 0, right, bottom);
        SelectPage(0);
        DissolveArea(0, 0, right, bottom);
        SelectWindow(WholeScreen);
        for (var number = 0; number < pages; number++)
        {
            Report(new Ultima5SceneEvent(Ultima5Scene.Ending, number));
            var page = rules.EndingPage(number);
            ClearPage(1);
            if (page.Kind == 1 && number == 0)
            {
                DrawSprite(titles, 0, 0xD8, 0);
                DrawSprite(titles, 4, 0x98, 0x1C);
            }
            else if (page.Kind == 1)
            {
                DrawSprite(titles, 5, 0xE0, 0);
                DrawSprite(titles, 0, 0xB0, 0);
            }
            DrawSprite(Ultima5PictureFile.Ending1 + page.File, page.Part, page.X, page.Y);
            OpenBook(page);
            WriteInBook(ReadBookText(EndingPages, page.Offset));
            if (number != 0)
                await ReadAnyKey();
            CopyPage(1, 0);
        }
        await ReadAnyKey();
        Report(new Ultima5SceneEvent(Ultima5Scene.Ending, pages));
        ClearPage(1);
        DrawSprite(Ultima5PictureFile.EndingScreen, 0, 0x28, 0);
        CopyPage(1, 0);
        SelectPage(0);
    }

    /// <summary>The document that names the day, the Avatar and the time the quest took (ENDGAME_a5b6).</summary>
    private void WriteCertificate()
    {
        const int longest = 39, hundred = 100;
        // The Avatar came to Britannia on this day.
        const int firstYear = 139, firstMonth = 4, firstDay = 5, days = 28, months = 13;
        var line = "";
        MoveCursor(1, 0);
        Put(Invert);
        if (!HasTownsLayout)
            Put(CentreOn);
        PrintLine(text["certificate-known"]);
        Add("certificate-day-the");
        AddOrdinal(State.Day);
        Add("certificate-day");
        Add("certificate-month-the");
        AddOrdinal(State.Month);
        Add("certificate-month");
        PrintLine(text["certificate-year"]);
        AddNumber(State.Year / hundred);
        Add("certificate-hundred");
        AddNumber(State.Year % hundred);
        Add("certificate-year-end");
        AddWords(State.Character(0).Name);
        Add("certificate-avatar");
        for (var i = 0; i < 5; i++)
            PrintLine(text["certificate-deed", i]);
        Font = Runes;
        PrintLine(text["certificate-runes-1"]);
        PrintLine(text["certificate-runes-2"]);
        Font = Letters;
        Put(Invert);
        PrintLine(text["certificate-report"]);
        int years = State.Year - firstYear, monthsPassed = State.Month - firstMonth, daysPassed = State.Day - firstDay;
        if (daysPassed < 0)
            (daysPassed, monthsPassed) = (daysPassed + days, monthsPassed - 1);
        if (monthsPassed < 0)
            (monthsPassed, years) = (monthsPassed + months, State.Year - firstYear - 1);
        if (years != 0)
        {
            AddCount(years, "years");
            if (monthsPassed != 0 || daysPassed != 0)
                Add("certificate-years-and");
        }
        if (monthsPassed != 0)
        {
            AddCount(monthsPassed, "months");
            if (daysPassed != 0)
                Add("certificate-months-and");
        }
        if (daysPassed != 0)
            AddCount(daysPassed, "days");
        Add("certificate-time-end");
        PrintLine(text["certificate-origin"]);

        // The FM Towns edition counts the ends of line at a line's end as letters of it (23c18), so that many lines stand a column further left.
        void PrintLine(string value)
        {
            if (HasTownsLayout)
                MoveCursor(Current.Row, (Current.Width + 1 - value.Length) / 2);
            Print(value);
        }

        void AddCount(int count, string unit)
        {
            AddWords(count.ToString(CultureInfo.InvariantCulture));
            Add("certificate-" + unit);
            if (count > 1)
                Add("certificate-" + unit + "-plural");
        }

        // A line is printed when its end comes, so that it can be centred (ENDGAME_a4ca).
        void AddWords(string words)
        {
            line += words[..Math.Min(words.Length, longest - line.Length)];
            if (!line.EndsWith('\n'))
                return;
            PrintLine(line);
            line = "";
        }

        void Add(string name) => AddWords(text[name]);

        // A number in words (ENDGAME_a51c), and as the number of a day (ENDGAME_a566).
        void AddNumber(int number)
        {
            if (number > 20)
            {
                AddWords(text["ten", number / 10 - 2]);
                number %= 10;
                if (number == 0)
                    return;
                Add("number-hyphen");
            }
            if (number > 0)
                AddWords(text["number", number - 1]);
        }

        void AddOrdinal(int number)
        {
            const int named = 12, twenty = 20;
            if (number <= named)
                AddWords(text["ordinal", number - 1]);
            else if (number < twenty)
            {
                AddNumber(number);
                Add("ordinal-end");
            }
            else
            {
                Add("ordinal-twenty");
                if (number == twenty)
                    Add("ordinal-twentieth");
                else
                {
                    Add("ordinal-twenty-and");
                    AddWords(text["ordinal", number - twenty - 1]);
                }
            }
        }
    }
}
