using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Visits to the shrines and to the Codex (CAST2). See docs/re/ultima5/shrines-and-ending.md.</summary>
public sealed partial class Ultima5Session
{
    private const byte Kneeling = 0x6C, CodexGround = 0x11;
    /// <summary>What <see cref="Ultima5Character.Whereabouts"/> says of one whose name stands on an urn.</summary>
    private const byte InUrn = 0x7F;
    private const byte HighestKarma = 99, HighestShrineStat = 30;

    /// <summary>
    /// The texts of shrines and the Codex, by their number in MISCMSG.DAT behind Blackthorn's own. Before them come what each shrine asks
    /// for, 0 to 7, and what the Codex says for each of them, 8 to 15.
    /// </summary>
    private enum ShrineText
    {
        FirstTask = 0, FirstPassage = 8,
        Kneel = 16, WhichVirtue, NoAnswer, Vision, TaskBegins, TaskEnds, AskGift, TooPoor, Fulfilled,
        CodexNear, CodexOpens, CodexSilent, AllDone, Prophecy1, Prophecy2, Prophecy3, Prophecy4, AtShrine, AtCodex
    }

    private const int BlackthornsOwnTexts = 12;
    private void PrintShrine(ShrineText number) => Print(ListedText(BlackthornTexts, BlackthornsOwnTexts + (int)number));

    /// <summary>One of a file's texts, which follow each other with a 0 after each.</summary>
    private string ListedText(string name, int number)
    {
        var file = files.Read(name);
        var offset = 0;
        for (; number > 0; number--)
            offset = Array.IndexOf(file, (byte)0, offset) + 1;
        return TextAt(file, offset);
    }

    /// <summary>
    /// The party walks into a shrine, or into the chamber of the Codex if it stands on its ground, and out again (CAST2_f056).
    /// </summary>
    internal async Task ShowEntrance()
    {
        const byte middle = 5, entrance = 10;
        const int stepsToShrine = 4, stepsToCodex = 7, minutes = 16;
        var isCodex = State.Cell(State.Y, State.X) == CodexGround;
        PlayMusic(Ultima5Music.Rest);
        SightChanged = 1;
        var location = State.Location;
        State.Location = State.Acting = Nowhere;
        State.Objects.CopyTo(State.Aside);
        for (var index = 0; index < Ultima5Object.Count; index++)
            State.Object(index).Tile = 0;
        LoadScene(isCodex ? CodexScene : ShrineScene);
        Redraw();
        var urns = 0;
        for (var member = 1; member < Ultima5State.Members; member++)
            if (State.Character(member).Whereabouts == InUrn)
                urns++;
        PlaceUrns(urns);
        PrintShrine(isCodex ? ShrineText.AtCodex : ShrineText.AtShrine);
        TakeWatchedSteps(4);
        var self = State.Object(0);
        Show(self, OnFoot);
        (self.X, self.Y, self.Floor) = (middle, entrance, State.Floor);
        TakeWatchedSteps(1);
        if (isCodex && urns > 0)
            ReadUrns(urns);
        for (var steps = isCodex ? stepsToCodex : stepsToShrine; steps > 0; steps--)
        {
            self.Y--;
            TakeWatchedSteps(1);
        }
        if (isCodex)
            await ReadCodex();
        else
            await Meditate();
        Show(self, OnFoot);
        Watch(1);
        while (self.Y < entrance)
        {
            self.Y++;
            TakeWatchedSteps(1);
        }
        (self.X, self.Y, self.Tile) = (0, 0, 0);
        TakeWatchedSteps(4);
        Watch(10);
        State.Aside.CopyTo(State.Objects);
        State.Location = location;
        PassTime(minutes);
        FindLight();
        PlayMusic(Ultima5Music.Britannia);
    }

    private static void Show(Ultima5Object thing, byte tile) => (thing.Tile, thing.Shown) = (tile, tile);

    /// <summary>Steps that are heard, each while the view moves on for five ticks (CAST2_f044).</summary>
    private void TakeWatchedSteps(int steps)
    {
        for (; steps > 0; steps--)
        {
            Watch(1);
            SoundSteps();
            Watch(4);
        }
    }

    /// <summary>
    /// The urns of those who are dead for good stand in a pattern of their own for each number (CAST2_eaf4). There are eight patterns; for more urns the program
    /// reads past their end. In ours the ninth and on stand between the first eight, in one of the patterns of up to five that leave the sides free.
    /// Thirteen find room.
    /// </summary>
    private void PlaceUrns(int urns)
    {
        const int patterns = 8, between = 5;
        if (rules.PlaysAsProgram || urns <= patterns)
        {
            Place(urns, 1);
            return;
        }
        Place(patterns, 1);
        Place(Math.Min(urns - patterns, between), patterns + 1);

        void Place(int count, int first)
        {
            const byte urn = 3;
            for (var i = 0; i < count; i++)
            {
                var place = rules.UrnPatterns[count] + i;
                SetObject(first + i, urn, urn, rules.UrnX[place], rules.UrnY[place], State.Floor, 0);
            }
        }
    }

    private void ReadUrns(int urns)
    {
        PrintText("codex-see");
        PrintText(urns == 1 ? "codex-urn" : "codex-urns");
        for (var member = 1; member < Ultima5State.Members; member++)
            if (State.Character(member).Whereabouts == InUrn)
            {
                foreach (var letter in State.Character(member).Name)
                    Put((byte)Ultima5Keys.UpperCase(letter));
                Put((byte)'\n');
            }
    }

    /// <summary>
    /// At a shrine (CAST2_eb46). The right virtue and three times its mantra begin its task, end it once the Codex was read, or, when that is
    /// done, let the party give gold for karma.
    /// </summary>
    private async Task Meditate()
    {
        const int longest = 12, times = 3, spirituality = 6;
        // The moongate of midnight leads to a shrine that stands nowhere in Britannia.
        var shrine = 0;
        while (shrine < Shrines && (rules.ShrineColumns[shrine] != State.X || rules.ShrineRows[shrine] != State.Y))
            shrine++;
        if (shrine == Shrines)
            shrine = spirituality;
        Show(State.Object(0), Kneeling);
        Redraw();
        PrintShrine(ShrineText.Kneel);
        Watch(10);
        PrintShrine(ShrineText.WhichVirtue);
        var typed = await ReadLine(longest);
        if (typed.Length == 0)
            return;
        var isRight = FindText(typed, text["shrine-word", shrine]) >= 0;
        Watch(6);
        Put((byte)'\n');
        for (var time = 0; time < times; time++)
        {
            PrintText("shrine-ask-mantra");
            typed = await ReadLine(longest);
            if (typed.Length == 0)
                return;
            isRight &= FindText(typed, text["mantra", shrine]) >= 0;
            Watch(12);
        }
        var task = (byte)(1 << shrine);
        if (!isRight)
        {
            PrintShrine(ShrineText.NoAnswer);
            return;
        }
        if ((State.CodexTasks & task) == 0)
            await BeginTask(shrine);
        else if ((State.ShrineTasks & task) != 0)
            FulfilTask(shrine);
        else if (!await GiveGold())
            return;
        Watch(10);
    }

    private async Task BeginTask(int shrine)
    {
        State.ShrineTasks |= (byte)(1 << shrine);
        PrintShrine(ShrineText.Vision);
        Show(State.Object(0), OnFoot);
        await ReadCommandKey(Ultima5Input.AnyKey);
        PrintShrine(ShrineText.TaskBegins);
        PrintShrine(ShrineText.FirstTask + shrine);
        PrintText("shrine-task-end");
        await ReadCommandKey(Ultima5Input.AnyKey);
        PrintShrine(ShrineText.TaskEnds);
        for (var tone = 0; tone < Ultima5Rules.ShrineTones; tone++)
        {
            var (step, start, count, added) = rules.ShrineTone(tone);
            Sweep(step, start, count, 1, added);
        }
    }

    /// <summary>Hundreds of gold, each for a point of karma. Without a gift the visit ends at once.</summary>
    private async Task<bool> GiveGold()
    {
        const int hundred = 100;
        while (true)
        {
            PrintShrine(ShrineText.AskGift);
            int key;
            do
                key = await ReadCommandKey(Ultima5Input.Choice, "0123456789");
            while (key is < '0' or > '9');
            Put((byte)key);
            var hundreds = key - '0';
            if (hundreds == 0)
            {
                PrintText("shrine-no-gold");
                return false;
            }
            PrintText("shrine-gold");
            if (State.Gold < hundreds * hundred)
            {
                PrintShrine(ShrineText.TooPoor);
                continue;
            }
            State.Gold -= (short)(hundreds * hundred);
            ShowParty();
            RaiseKarmaAtShrine(hundreds);
            break;
        }
        Font = Runes;
        PrintText("shrine-word-of-thanks");
        Font = Letters;
        PrintText("shrine-thanks-end");
        SoundBlessing(200, 0xA8C);
        return true;
    }

    /// <summary>The party has read the Codex for this shrine: karma, and a point more for each attribute of the virtue.</summary>
    private void FulfilTask(int shrine)
    {
        const int humility = 7, karma = 3;
        State.ShrineTasks &= (byte)~(1 << shrine);
        PrintShrine(ShrineText.Fulfilled);
        SoundBlessing(150, 0xC1C);
        ShakeView();
        RaiseKarmaAtShrine(karma);
        var avatar = State.Character(0);
        if (rules.ShrineStrength[shrine] != 0)
        {
            avatar.Strength = Math.Min((byte)(avatar.Strength + 1), HighestShrineStat);
            PrintText("shrine-stronger");
        }
        if (rules.ShrineDexterity[shrine] != 0)
        {
            avatar.Dexterity = Math.Min((byte)(avatar.Dexterity + 1), HighestShrineStat);
            PrintText("shrine-quicker");
        }
        if (rules.ShrineIntelligence[shrine] != 0)
        {
            avatar.Intelligence = Math.Min((byte)(avatar.Intelligence + 1), HighestShrineStat);
            PrintText("shrine-wiser");
        }
        // Humility has no attribute, but twice the karma.
        if (shrine == humility)
            RaiseKarmaAtShrine(karma);
    }

    private void RaiseKarmaAtShrine(int points) => State.Karma = Math.Min((byte)(State.Karma + points), HighestKarma);

    /// <summary>The view turns its colours over, and a sound rises and falls.</summary>
    private void SoundBlessing(int length, int added)
    {
        const int lowest = 2000, highest = 25000, change = 50;
        SetColour(White);
        TurnOver(CellSize, CellSize, 0xB7, 0xB7);
        for (var start = lowest; start < highest; start += change)
            Sweep(0, start, length, 1, added);
        for (var start = highest; start > lowest; start -= change)
            Sweep(0, start, length, 1, added);
    }

    /// <summary>At the Codex (CAST2_ef04). It speaks for the first shrine whose task is open, and once it has for all, tells where to go. The
    /// program stays with the same one until that shrine is visited; ours goes on to the next that it has not spoken for.</summary>
    private async Task ReadCodex()
    {
        const byte all = 0xFF;
        await ReadCommandKey(Ultima5Input.AnyKey);
        PrintShrine(ShrineText.CodexNear);
        await ReadCommandKey(Ultima5Input.AnyKey);
        PrintShrine(ShrineText.CodexOpens);
        await ReadCommandKey(Ultima5Input.AnyKey);
        var shrine = 0;
        while (shrine < Shrines && (State.ShrineTasks & 1 << shrine) == 0)
            shrine++;
        if (!rules.PlaysAsProgram && (State.ShrineTasks & ~State.CodexTasks) is not 0 and var unread)
            shrine = System.Numerics.BitOperations.TrailingZeroCount(unread);
        if (shrine == Shrines)
        {
            PrintShrine(ShrineText.CodexSilent);
            return;
        }
        State.CodexTasks |= (byte)(1 << shrine);
        Put(Quote);
        PrintShrine(ShrineText.FirstPassage + shrine);
        PrintText("codex-passage-end");
        await ReadCommandKey(Ultima5Input.AnyKey);
        if (State.CodexTasks != all)
            return;
        foreach (var colour in (byte[])[Red, White, Red])
        {
            SetColour(colour);
            TurnOver(CellSize, CellSize, 0xB7, 0xB7);
            ShakeView();
        }
        PrintShrine(ShrineText.AllDone);
        await ReadCommandKey(Ultima5Input.AnyKey);
        PrintText("codex-read");
        for (var part = ShrineText.Prophecy1; part <= ShrineText.Prophecy4; part++)
        {
            Font = Runes;
            PrintShrine(part);
            Font = Letters;
            await ReadCommandKey(Ultima5Input.AnyKey);
        }
    }

    /// <summary>Saves the game if the player wants to (CAST2_f2de). The objects of both worlds go into one file.</summary>
    internal async Task Quit()
    {
        const int worldObjects = 0x100;
        PrintText("save-ask");
        int key;
        do
            key = await ReadCommandKey(Ultima5Input.YesNo, "YN");
        while (key is not ('Y' or 'N'));
        if (key == 'N')
        {
            PrintText("save-no");
            return;
        }
        PrintText("save-yes");
        files.Read(UnderworldObjectsFile).AsSpan(0, worldObjects).CopyTo(State.Away.AsSpan(worldObjects));
        files.Read(BritanniaObjectsFile).AsSpan(0, worldObjects).CopyTo(State.Away);
        files.Write(SavedGameFile, State.Save);
        files.Write(SavedObjectsFile, State.Away);
        SaveAutomap();
        PrintText("save-done");
    }
}
