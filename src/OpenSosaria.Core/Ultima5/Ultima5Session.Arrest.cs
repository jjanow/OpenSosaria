namespace OpenSosaria.Core;

/// <summary>The party before Blackthorn (overlay BLCKTHRN). See docs/re/ultima5/arrest-and-death.md.</summary>
public sealed partial class Ultima5Session
{
    private const string PlainMaps = "MISCMAPS.DAT", BlackthornTexts = "MISCMSG.DAT";
    /// <summary>A location that is none: the view comes from the battlefield's map, and nobody has a turn.</summary>
    private const byte Nowhere = 0xFF;
    private const int GuardObject = 6, OtherGuard = 7, BlackthornObject = 8, CompanionObject = 1, PrisonMiddle = 5;

    /// <summary>
    /// The guards take the party to Blackthorn, who asks for the word of a shrine that is still whole (routine a89e). With all
    /// shrines in ruins the party is only locked up.
    /// </summary>
    internal async Task ArrestParty()
    {
        const byte onFoot = 0x1C, palace = 0x12, cellar = 0xFF, cellX = 10, cellY = 7;
        const int shrines = 8;
        var living = 0;
        for (var member = 0; member < State.PartyCount; member++)
            if (State.Character(member).Status != Ultima5Character.Dead)
                living++;
        State.Vehicle = onFoot;
        Redraw();
        PrintText("arrest-subdued");
        var shrine = 0;
        while (shrine < shrines && State.ShrineRuined(shrine) != 0)
            shrine++;
        if (shrine < shrines)
        {
            await StandBeforeBlackthorn(living, shrine);
        }
        State.Floor = cellar;
        ShowSky();
        SetWind(-1);
        (State.X, State.Y) = (cellX, cellY);
        State.Keys = 0;
        State.Location = palace;
    }

    private async Task StandBeforeBlackthorn(int living, int shrine)
    {
        const byte underground = 0xFF, guard = 0x70, magic = 0x16, blackthorn = 0x78;
        Watch(2);
        SetColour(Black);
        Fill(ViewLeft, ViewTop, ViewRight, ViewBottom);
        State.Floor = underground;
        ShowSky();
        SetWind(-1);
        WalkBlindfolded(5);
        PrintText("arrest-dragged");
        WalkBlindfolded(SoundOn ? 18 : 3);
        for (var index = 0; index < Ultima5Object.Count; index++)
            SetObject(index, 0, 0, 0, 0, 0, 0);
        State.Location = State.Acting = Nowhere;
        LoadScene(PrisonScene);
        var places = living > 0 ? rules.PrisonPlaces(living) : [];
        // The program takes the pictures of the first members, also of dead ones.
        var member = -1;
        for (var i = 0; i < places.Length; i++)
        {
            member = rules.PlaysAsProgram ? i : NextLiving(member);
            var prisoner = State.Object(i);
            (prisoner.X, prisoner.Y) = (rules.PrisonX[places[i]], rules.PrisonY[places[i]]);
            prisoner.Tile = prisoner.Shown = rules.ProfessionTiles[IndexOf("profession-letters", State.Character(member).Profession)];
        }
        Watch(16);
        PrintText("arrest-chained");
        Watch(50);
        PrintText("arrest-footsteps");
        TakeSteps(8);
        SetObject(GuardObject, guard, guard, 4, 10, 0, 0);
        SetObject(OtherGuard, guard, guard, 6, 10, 0, 0);
        PlayScene("entry");
        Sweep(5, 100, 13000, 1, 0xAF0);
        SetObject(BlackthornObject, magic, magic, PrisonMiddle, PrisonMiddle, 0, 0);
        DissolveTile(PrisonMiddle, PrisonMiddle, 0x100 + blackthorn);
        SetObject(BlackthornObject, blackthorn, blackthorn, PrisonMiddle, PrisonMiddle, 0, 0);
        Watch(8);
        PrintText("arrest-says");
        Print(State.Character(0).Name);
        PrintText("arrest-honour");
        await ReadCommandKey(Ultima5Input.AnyKey);
        PrintText("arrest-release");
        if (State.Character(0).Sex == FemaleSign)
            PrintText("arrest-lady");
        else if (State.Character(0).Sex == MaleSign)
            PrintText("arrest-man");
        PrintText("arrest-once");
        PlayScene("release");
        PrintBlackthorn("arrest-begins");
        await ReadCommandKey(Ultima5Input.AnyKey);
        await Interrogate(living, shrine);
        if (State.Object(BlackthornObject).Tile != 0)
            PlayScene("exit");
    }

    private int NextLiving(int member)
    {
        do
            member++;
        while (State.Character(member).Status == Ultima5Character.Dead);
        return member;
    }

    private void WalkBlindfolded(int steps)
    {
        for (; steps > 0; steps--)
        {
            Pause(5);
            SoundSteps();
        }
    }

    private const int PrisonScene = 0, ShrineScene = 1, CodexScene = 2, EndingScene = 3;

    /// <summary>One of the first maps of the file, with rows of 16 bytes of which 11 are shown.</summary>
    private void LoadScene(int number)
    {
        const int rows = 11, width = 16;
        files.Read(PlainMaps).AsSpan(number * State.Shown.Length, State.Shown.Length).CopyTo(State.Shown);
        for (var row = 0; row < rows; row++)
            State.Shown.Slice(row * width, rows).CopyTo(State.Field[(row * Ultima5State.MapSide)..]);
    }

    private void PrintBlackthorn(string name) => PrintBlackthorn(rules.FilePlace(name));
    private void PrintBlackthorn(int offset) => Print(TextAt(files.Read(BlackthornTexts), offset));

    /// <summary>Footsteps while the view moves on (routine a290).</summary>
    private void TakeSteps(int steps)
    {
        for (; steps > 0; steps--)
        {
            SoundSteps();
            Watch(2);
        }
    }

    /// <summary>
    /// Plays a script (routine a34e). Bytes from 10 on let one take steps, those below are orders.
    /// </summary>
    private void PlayScene(string name)
    {
        const byte together = 1, repeat = 2, aloud = 3, silent = 4, wait = 5, change = 6, show = 7, steps = 8, remove = 9, firstWalk = 0x10;
        var script = rules.SceneScript(name);
        var isAloud = true;
        int at = 0, times = 1;
        var walksTogether = false;
        while (script[at] != 0)
        {
            var order = script[at++];
            switch (order)
            {
                case together:
                    walksTogether = true;
                    break;
                case repeat:
                    times = script[at++];
                    break;
                case aloud:
                    isAloud = true;
                    break;
                case silent:
                    isAloud = false;
                    break;
                case wait:
                    Watch(script[at++]);
                    break;
                case change:
                    State.Field[script[at + 1] + script[at + 2] * Ultima5State.MapSide] = script[at];
                    at += 3;
                    break;
                case show:
                    Redraw();
                    break;
                case steps:
                    TakeSteps(times);
                    times = 1;
                    break;
                case remove:
                    var gone = State.Object(script[at++]);
                    gone.Tile = gone.Shown = 0;
                    break;
                case >= firstWalk:
                    var other = walksTogether ? script[at++] : (byte)0;
                    for (; times > 0; times--)
                    {
                        Walk(order);
                        if (walksTogether)
                            Walk(other);
                        if (isAloud)
                            TakeSteps(1);
                    }
                    (times, walksTogether) = (1, false);
                    break;
            }
        }
    }

    /// <summary>One of those in the scene steps up, right, down or left (routine a2be). The step stays in the two words for answers.</summary>
    private void Walk(byte order)
    {
        ReadOnlySpan<int> walkers = [GuardObject, OtherGuard, BlackthornObject, 0, CompanionObject];
        (State.StepX, State.StepY) = (order & 3) switch
        {
            0 => ((short)0, (short)-1),
            1 => ((short)1, (short)0),
            2 => ((short)0, (short)1),
            _ => ((short)-1, (short)0)
        };
        var walker = State.Object(walkers[(order >> 2) - 4]);
        walker.X += (byte)State.StepX;
        walker.Y += (byte)State.StepY;
    }

    /// <summary>
    /// Four times Blackthorn asks for the word (routine a7da). Whoever gives it away ruins the shrine, and a companion dies all the
    /// same. Whoever does not sees a blade come down on a companion.
    /// </summary>
    private async Task Interrogate(int living, int shrine)
    {
        const int questions = 4, karmaLost = 5, bladeCell = 9 * 32 + 5;
        ReadOnlyMemory<byte> blade = new byte[] { 0xEA, 0xEB, 0xE8 };
        PrintText("arrest-begins");
        for (var question = 0; question < questions; question++)
        {
            AskForWord(question, shrine);
            if (await GivesWord(shrine))
            {
                State.ShrineRuined(shrine) = 0xFF;
                Lower(ref State.Karma, karmaLost);
                if (living > 1)
                    await KillCompanion(isPunished: false);
                else
                    PrintBlackthorn("arrest-alone-told");
                await PassSentence();
                return;
            }
            if (living < 2)
            {
                PrintBlackthorn("arrest-alone");
                await PassSentence();
                return;
            }
            if (question == 0)
            {
                PrintBlackthorn("arrest-threat");
                PlayScene("threat");
                PrintBlackthorn("arrest-threat-end");
                Print(State.Character(rules.PlaysAsProgram ? 1 : NextLiving(NextLiving(-1))).Name);
                PrintText("arrest-dies");
                await ReadCommandKey(Ultima5Input.AnyKey);
                PrintText("arrest-dies-end");
                continue;
            }
            PassTime(2);
            ShowParty();
            if (question < questions - 1)
                State.Field[bladeCell] = blade.Span[question];
            else
                await KillCompanion(isPunished: true);
        }
    }

    /// <summary>Routine a508.</summary>
    private void AskForWord(int question, int shrine)
    {
        ReadOnlySpan<int> texts = [0, 0x2D, 0x52, 0xAC];
        PrintBlackthorn(texts[question]);
        if (question == texts.Length - 1)
            return;
        Print(text["virtue", shrine]);
        PrintText($"arrest-asks-end-{question}");
    }

    /// <summary>Whether the answer has the shrine's word anywhere in it (routine a57a).</summary>
    private async Task<bool> GivesWord(int shrine)
    {
        const int longest = 14;
        PrintText("arrest-respond");
        var answer = await ReadLine(longest);
        PrintText("arrest-responded");
        return answer.Contains(text["mantra", shrine], StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Routine a7a0.</summary>
    private async Task PassSentence()
    {
        await ReadCommandKey(Ultima5Input.AnyKey);
        PlayScene("verdict");
    }

    /// <summary>The blade falls (routine a63e). The second of the living dies for good and leaves the party.</summary>
    private async Task KillCompanion(bool isPunished)
    {
        const int lowest = 2000, highest = 25000, step = 50, remainsCell = 7 * 32 + 5;
        const byte remains = 0x80, killed = 0x7F;
        PrintBlackthorn(isPunished ? "arrest-blade-punishes" : "arrest-blade");
        Watch(10);
        for (var pitch = lowest; pitch < highest; pitch += step)
            Sweep(0, pitch, 200, 1, 0xA50);
        for (var pitch = highest; pitch > lowest; pitch -= step)
            Sweep(0, pitch, 200, 1, 0xA50);
        var companion = State.Object(CompanionObject);
        FlashCell(companion.Y, companion.X);
        companion.Tile = companion.Shown = 0;
        State.Field[remainsCell] = remains;
        int victim = 0, living = 0;
        for (; victim < State.PartyCount; victim++)
            if (State.Character(victim).Status != Ultima5Character.Dead && ++living == 2)
                break;
        const int last = Ultima5State.Members - 1;
        MoveCharacter(victim, last);
        State.Character(last).Whereabouts = killed;
        State.PartyCount--;
        ShowParty();
        if (isPunished)
        {
            PrintText("arrest-victim");
            Print(State.Character(last).Name);
            PrintText("arrest-sliced");
            await ReadCommandKey(Ultima5Input.AnyKey);
            PrintBlackthorn("arrest-refused");
        }
        Put(NewLine);
    }
}
