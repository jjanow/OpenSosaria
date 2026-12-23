namespace OpenSosaria.Core;

/// <summary>Using the stones, the altars of the Abyss and the Codex. See docs/re/ultima4/codex.md.</summary>
public sealed partial class Ultima4Session
{
    private const int StoneNameLength = 10, VirtueNameLength = 12, CodexAnswerLength = 14, WholeWord = 16;
    private const int FirstKeyPart = 0x80, AllKeyParts = 0xE0;

    /// <summary>The use command's part for the stones (routine 0311).</summary>
    internal async Task UseStones()
    {
        if (Party.Stones == 0)
        {
            await Print(text["use-none"]);
            return;
        }
        if (Scene is not (Ultima4Scene.DungeonRoom or Ultima4Scene.Dungeon))
            await Print(text["stones-no-place"]);
        if (Scene == Ultima4Scene.Dungeon)
            await UseStoneInAbyss();
        else
            await FillAltarRoom();
    }

    /// <summary>
    /// An altar room takes four stones in any order and gives its part of the key for the right ones. The stones stay
    /// with the party (routine 01e1).
    /// </summary>
    private async Task FillAltarRoom()
    {
        const int altarX = 5, altarY = 5, holes = 4;
        if (Active < 0 || Battlefield.MemberX[Active] != altarX || Battlefield.MemberY[Active] != altarY || AltarPrinciple == NoAltarRoom)
        {
            await Print(text["use-no-effect"]);
            return;
        }
        await Print(text["stones-holes"]);
        var filled = 0;
        for (var hole = 0; hole < holes; hole++)
        {
            Put((char)('A' + hole));
            Put(':');
            var name = await ReadLine(StoneNameLength);
            NewLine();
            var stone = FindWord(name, "stone-colour", Ultima4Party.Virtues, WholeWord);
            if (stone < 0 || (Party.Stones & 1 << stone) == 0)
            {
                if (name.Length > 0)
                    await Print(text["use-none"]);
                return;
            }
            if ((filled & 1 << stone) != 0)
            {
                await Print(text["stones-used"]);
                return;
            }
            filled |= 1 << stone;
        }
        var part = FirstKeyPart >> AltarPrinciple;
        if (filled != rules.AltarRoomStones(AltarPrinciple) || (Party.Items & part) != 0)
        {
            await Print(text["use-no-effect"]);
            return;
        }
        Party.Items |= (ushort)part;
        await Print(text["stones-key-part"]);
    }

    /// <summary>The altar of each level of the Abyss asks for its virtue and stone, and opens the way down.</summary>
    private async Task UseStoneInAbyss()
    {
        var level = Party.Level;
        if (Under != DungeonAltar || Party.Location != Ultima4Places.LastDungeon)
        {
            await Print(text["use-no-effect"]);
            return;
        }
        if (level != DungeonLast)
            await Print(text["altar-virtue"]);
        await Print(text["altar-question", level]);
        await Print(text["altar-virtue-end"]);
        var typed = await ReadLine(VirtueNameLength);
        NewLine();
        if (SameWord(typed, text["virtue-name", level], WholeWord))
        {
            await Print(text["altar-use-stone"]);
            typed = await ReadLine(StoneNameLength);
            NewLine();
            var stone = FindWord(typed, "stone-colour", Ultima4Party.Virtues, WholeWord);
            if (stone >= 0 && (Party.Stones & 1 << stone) == 0)
            {
                await Print(text["altar-no-stone"]);
                return;
            }
            if (stone == level)
            {
                if (level == DungeonLast)
                {
                    await EnterCodexChamber();
                    return;
                }
                DungeonCell(Party.X, Party.Y) = DungeonLadderDown;
                await Print(text["altar-changes"]);
                return;
            }
        }
        if (typed.Length > 0)
            await Print(text["use-no-effect"]);
    }

    /// <summary>
    /// The chamber of the Codex, from the last altar on. A failure puts the party outside again (routine 31f4).
    /// </summary>
    private async Task EnterCodexChamber()
    {
        const int passwordFailed = 12, universeFailed = 11, questions = 11;
        // The party window shows only the first character here.
        var size = Party.Size;
        Party.Size = 1;
        Scene = Ultima4Scene.Picture;
        Play(Ultima4Music.Silence);
        ClearParty();
        ShowParty();
        Report(new Ultima4ClearViewEvent());
        await Print(text["codex-chamber"]);
        await Delay(4);
        ShowPicture("codex-chamber-picture");
        if ((Party.Items & AllKeyParts) != AllKeyParts)
        {
            await Print(text["codex-no-key"]);
            await WakeOutside(passwordFailed);
        }
        await Print(text["codex-key"]);
        await Delay(3);
        await Print(text["codex-voice"]);
        if (!await Answers(text["codex-password"], text["codex-password-question"]))
            await Refused();
        if (size != Ultima4Party.MaximumMembers)
        {
            await Print(text["codex-leadership"]);
            await Delay(8);
            await Refused();
        }
        for (var virtue = Ultima4Party.Virtues - 1; virtue >= 0; virtue--)
            if (Party.Karma[virtue] != 0)
            {
                await Print(text["codex-not-ready"]);
                await Refused();
            }
        await Print(text["codex-passage"]);
        await Delay(5);
        Report(new Ultima4ClearViewEvent());
        for (var question = 0; question < questions; question++)
        {
            await Delay(2);
            await Print(text["codex-asks"]);
            await Delay(2);
            var principle = question - Ultima4Party.Virtues;
            var answer = principle < 0 ? text["virtue-name", question] : text["codex-principle", principle];
            if (!await Answers(answer, text["codex-question", question]))
            {
                await Delay(1);
                await Print(text["codex-incomplete"]);
                await WakeOutside(question);
            }
            // The virtues' pictures lie over each other and make one figure.
            Report(new Ultima4PictureEvent(principle < 0 ? text["codex-virtue-picture", question] : answer));
            if (principle == -1)
            {
                await Delay(3);
                await Print(text["codex-well-versed"]);
                await Delay(5);
            }
        }
        await Print(text["codex-rumbles"]);
        ShakeTimes(2);
        await Delay(5);
        await Print(text["codex-above-din"]);
        await ReadPage();
        if (!await AnswersLastQuestion())
        {
            await Delay(1);
            await Print(text["codex-universe"]);
            await WakeOutside(universeFailed);
        }
        await ShowCodex();

        // Routine 3010
        async Task Refused()
        {
            await Print(text["codex-refused"]);
            await WakeOutside(passwordFailed);
        }

        async Task WakeOutside(int failure)
        {
            await LeaveCodexChamber(failure, size);
            throw new TurnsRestart();
        }
    }

    private void ShowPicture(string name) => Report(new Ultima4PictureEvent(Path.GetFileNameWithoutExtension(text[name])));

    private void ShakeTimes(int count)
    {
        for (; count > 0; count--)
            Shake();
    }

    /// <summary>Three tries for an answer (routine 310f).</summary>
    private async Task<bool> Answers(string answer, string question)
    {
        const int tries = 3;
        for (var left = tries; ; left--)
        {
            await Print(question);
            NewLine();
            NewLine();
            var typed = await ReadLine(CodexAnswerLength);
            NewLine();
            if (SameWord(typed, answer, WholeWord))
                return true;
            if (left == 1)
                return false;
            await Delay(1);
            await Print(text["codex-not-pure"]);
            await Delay(2);
        }
    }

    private async Task<bool> AnswersLastQuestion()
    {
        const int tries = 3;
        for (var left = tries; ; left--)
        {
            await Print(text[left == tries ? "codex-last-question" : "codex-last-question-again"]);
            var typed = await ReadLine(CodexAnswerLength);
            NewLine();
            if (SameWord(typed, text["codex-infinity"], WholeWord))
                return true;
            if (left == 1)
                return false;
            await Print(text["codex-not-pure"]);
            await Delay(3);
        }
    }

    /// <summary>Puts the party outdoors at a place that depends on what it failed (routine 2f9d).</summary>
    private async Task LeaveCodexChamber(int failure, ushort size)
    {
        await Delay(5);
        NewLine();
        (Party.X, Party.Y) = rules.CodexReturn(failure);
        Party.Size = size;
        (Party.Location, Party.Lit) = (0, 0);
        Scene = Ultima4Scene.Outdoors;
        (Aura, AuraTurns, Effect, HasLineOfSight) = (NoAura, 0, 0, true);
        gallops = false;
        LoadSurroundings();
        ShowParty();
        Play(Ultima4Music.Place);
        Drain();
    }

    /// <summary>Waits a quarter of a minute or for a key (routine 2f7e).</summary>
    private async Task ReadPage()
    {
        const int longest = 15;
        var timedOut = await Delay(longest, anyKeyEnds: true) == IdleKey;
        Look();
        if (!timedOut)
            await ReadKey(Ultima4Input.AnyKey, wait: Ultima4Wait.AnyKey);
    }

    /// <summary>The Codex, the way home and the number of turns. The game ends here (routine 3025).</summary>
    private async Task ShowCodex()
    {
        const int pages = 6, lastPages = 3;
        await Delay(2);
        ShakeTimes(4);
        await Delay(3);
        Report(new Ultima4PictureEvent(Path.GetFileNameWithoutExtension(text["codex-picture"]), Revealed: true));
        await Delay(3);
        Play(Ultima4Music.Audience);
        for (var page = 0; page < pages; page++)
        {
            await Print(text["codex-revealed", page]);
            await ReadPage();
        }
        Report(new Ultima4ClearViewEvent());
        BeginPage(0);
        await Print(text["codex-darkness"]);
        await ReadPage();
        ShowPicture("codex-stones-picture");
        for (var page = 0; page < lastPages; page++)
        {
            BeginPage(page + 1);
            await Print(text["codex-home", page]);
            await ReadPage();
        }
        BeginPage(lastPages + 1);
        await Print(text["codex-won"]);
        PutNumber(Party.Moves, 0);
        await Print(text["codex-turns"]);
        HasEnded = true;
        // The program stands still from here on.
        await new TaskCompletionSource().Task;

        void BeginPage(int page) => Report(new Ultima4EndingPageEvent(page, Party.Moves));
    }

    /// <summary>The game is won: the session waits for nothing more.</summary>
    public bool HasEnded { get; private set; }
}
