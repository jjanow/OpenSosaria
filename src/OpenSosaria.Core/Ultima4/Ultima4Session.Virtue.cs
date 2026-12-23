namespace OpenSosaria.Core;

/// <summary>Lord British, the seer Hawkwind and the shrines. See docs/re/ultima4/virtue.md.</summary>
public sealed partial class Ultima4Session
{
    private const int HealingSound = 0xC0, FullKarma = 99, AnswerLength = 14;

    /// <summary>Hundreds of the turns: a meditation or the seer's advice counts once in each.</summary>
    private uint MeditationTime => Party.Moves / 100;

    // Routine e59b
    private async Task TalkToLordBritish()
    {
        const int words = 27, farewell = 0, help = 1, health = 2;
        if (Party.MetLordBritish == 0)
        {
            Party.MetLordBritish = 1;
            await Say("british-rises");
            await Print(Party.Members[0].Name);
            Put(',');
            await Say("british-hast-come");
            await PauseForKey();
            await Say("british-new-age");
            await Say("british-how-help");
        }
        else
            await Welcome();
        while (true)
        {
            var word = await ReadLine(AnswerLength);
            NewLine();
            var topic = word.Length == 0 ? farewell :
                Enumerable.Range(0, words).Where(i => SameWord(word, text["british-word", i], LettersCompared)).DefaultIfEmpty(-1).First();
            if (topic == farewell)
                break;
            await (topic switch
            {
                -1 => Say("british-no-help"),
                help => Advise(),
                health => AskHealth(),
                _ => PrintPages(text["british-answer", topic])
            });
            await Say("british-what-else");
        }
        await Say("british-farewell");
        if (Party.Size > 1)
            Put('s');
        await Say("british-farewell-end");

        async Task Welcome()
        {
            const int revivalSound = 20;
            if (Party.Members[0].Status == Ultima4Character.Dead)
            {
                Party.Members[0].Status = Ultima4Character.Good;
                await Print(Party.Members[0].Name);
                await Say("british-live-again");
                HealEveryone(revivalSound);
            }
            await Say("british-welcome");
            await Print(Party.Members[0].Name);
            if (Party.Size == 1)
                NewLine();
            else if (Party.Size == 2)
            {
                await Say("british-and-thee");
                await Print(Party.Members[1].Name);
                await Say("british-and-thee-end");
            }
            else
                await Say("british-and-adventurers");
            await RaiseLevels();
        }
    }

    /// <summary>A long text without the breaks between words, which pauses after every thirteenth line (routine e3d2).</summary>
    private async Task PrintPages(string value)
    {
        var lines = 0;
        foreach (var letter in value)
        {
            if (letter == '\n' && lines++ == LinesBeforePause)
            {
                await PauseForKey();
                lines = 0;
            }
            Put(letter);
        }
    }

    /// <summary>Lord British heals everybody but the dead (routine e408, with its sounds).</summary>
    private void HealEveryone(int risingSound)
    {
        Sound(Cue.Rising, risingSound);
        InvertView();
        Sound(Cue.Magic, HealingSound);
        InvertView();
        for (var i = Party.Size - 1; i >= 0; i--)
        {
            var member = Party.Members[i];
            if (member.Status == Ultima4Character.Dead)
                continue;
            (member.Status, member.HitPoints) = (Ultima4Character.Good, member.MaximumHitPoints);
        }
        ShowParty();
    }

    // Routine e442
    private async Task AskHealth()
    {
        const int healingSound = 10;
        await Say("british-i-am-well");
        var answer = await ReadYesNo();
        if (answer == 'Y')
            await Say("british-good");
        else if (answer == 'N')
        {
            await Say("british-let-me-heal");
            HealEveryone(healingSound);
        }
    }

    /// <summary>
    /// Gives everyone the level that their experience is worth, with full health and better abilities (routine e4c3). A
    /// level is a hundred of the highest hit points, and each needs twice the experience of the last.
    /// </summary>
    private async Task RaiseLevels()
    {
        const int firstLevel = 100, hitPointsPerLevel = 100;
        for (var i = 0; i < Party.Size; i++)
        {
            var member = Party.Members[i];
            var hitPoints = hitPointsPerLevel;
            for (var needed = firstLevel; needed <= member.Experience; needed *= 2)
                hitPoints += hitPointsPerLevel;
            if (member.MaximumHitPoints >= hitPoints)
                continue;
            member.HitPoints = member.MaximumHitPoints = (ushort)hitPoints;
            member.Status = Ultima4Character.Good;
            member.Strength = Improve(member.Strength);
            member.Dexterity = Improve(member.Dexterity);
            member.Intelligence = Improve(member.Intelligence);
            NewLine();
            await Print(member.Name);
            await Say("british-level");
            PutNumber(hitPoints / hitPointsPerLevel, 1);
            NewLine();
            InvertView();
            Sound(Cue.Magic, HealingSound);
            InvertView();
            ShowParty();
        }
        await Say("british-what-ask");

        ushort Improve(ushort ability)
        {
            const int most = 50;
            return (ushort)Math.Min(ability + (Random.Next() & 7) + 1, most);
        }
    }

    /// <summary>What to do next in the quest (routine e21e).</summary>
    private async Task Advise()
    {
        const int beginnersMoves = 1000;
        var virtues = Enumerable.Range(0, Ultima4Party.Virtues).Select(i => (int)Party.Karma[i]).ToArray();
        await Say("british-says");
        if (Party.Moves < beginnersMoves)
            await Pages("advice-begin", 3);
        else if (Party.Size == 1)
            await Pages("advice-party", 2);
        else if (Party.Runes == 0)
            await Pages("advice-runes", 4);
        // The program joins the eight numbers bit by bit, where it means to ask whether any virtue is won.
        else if (virtues.Aggregate((all, karma) => all & karma) != 0)
            await Pages("advice-virtues", 3);
        else if (Party.Stones == 0)
            await Pages("advice-stones", 2);
        else if (virtues.Any(karma => karma != 0))
            await Pages("advice-elevation", 1);
        else if ((Party.Items & Ultima4Items.AbyssItems) != Ultima4Items.AbyssItems)
            await Pages("advice-items", 1);
        else if ((Party.Items & Ultima4Items.AllKeys) != Ultima4Items.AllKeys)
            await Pages("advice-key", 2);
        else
            await Pages("advice-ready", 3);

        async Task Pages(string name, int count)
        {
            for (var i = 0; i < count; i++)
            {
                if (i > 0)
                    await PauseForKey();
                await Print(text[name, i]);
            }
        }
    }

    /// <summary>Hawkwind tells how far the party is in a virtue (routine c922).</summary>
    private async Task VisitSeer()
    {
        const int wholeWord = 16, advice = 3;
        if (!CanAct(0))
        {
            await Say("seer-only-with");
            await Print(Party.Members[0].Name);
            await Say("seer-return-when");
            await Print(Party.Members[0].Name);
            await Say("seer-is-revived");
            return;
        }
        await Say("seer-welcome");
        await Print(Party.Members[0].Name);
        await Say("seer-i-am");
        await WaitForKey();
        for (var first = true; ; first = false)
        {
            await Say(first ? "seer-what-path" : "seer-what-other");
            var word = await ReadLine(AnswerLength);
            if (word.Length == 0 || SameWord(word, text["seer-none"], wholeWord) || SameWord(word, text["seer-bye"], wholeWord))
                break;
            var virtue = FindWord(word, "virtue-name", Ultima4Party.Virtues, LettersCompared);
            if (virtue < 0)
            {
                await Say("seer-no-subject");
                continue;
            }
            NewLine();
            var karma = Party.Karma[virtue];
            if (karma == 0)
            {
                await Say("seer-is-avatar");
                continue;
            }
            var step = karma switch { < 20 => 0, < 40 => 1, < 60 => 2, < FullKarma => 3, _ => 4 };
            NewLine();
            await Print(text["seer-insight", step * Ultima4Party.Virtues + virtue]);
            NewLine();
            if (karma >= FullKarma)
            {
                await Say("seer-go-to-shrine");
                await WaitForKey();
            }
        }
        await Say("seer-farewell");
        if (MeditationTime != Party.LastMeditation)
        {
            RaiseKarma(Ultima4Virtue.Spirituality, advice);
            Party.LastMeditation = (ushort)MeditationTime;
        }
    }

    /// <summary>
    /// A shrine asks for the virtue, its mantra and a number of cycles (routine e72c). It gives a vision, and after three
    /// cycles with nothing left to learn the eighth of an avatar.
    /// </summary>
    private async Task EnterShrine()
    {
        var virtue = Party.Location - Ultima4Places.FirstShrine;
        if ((Party.Runes & 1 << virtue) == 0)
            await Say("shrine-no-rune");
        else
        {
            files.Read(text["shrine-file"]).AsSpan(0, View.Length).CopyTo(View);
            Scene = Ultima4Scene.Shrine;
            Play(Ultima4Music.Silence);
            await Meditate(virtue);
        }
        Party.Location = 0;
        Scene = Ultima4Scene.Outdoors;
        Play(Ultima4Music.Resume);
    }

    private async Task Meditate(int virtue)
    {
        const int wholeWord = 16, mostCycles = 3, breaths = 16, karmaPerCycle = 3, elevationSound = 0xFF;
        await Say("shrine-enter");
        var word = await ReadLine(AnswerLength);
        NewLine();
        await Say("shrine-for-how-many");
        var cycles = await ReadChoice(text["shrine-cycles"], '0', '3') - '0';
        if (cycles < 0)
            return;
        if (cycles == 0 || !SameWord(word, text["virtue-name", virtue], wholeWord))
        {
            await Say("shrine-wrong-subject");
            return;
        }
        if (MeditationTime == Party.LastMeditation)
        {
            await Say("shrine-weary");
            return;
        }
        Party.LastMeditation = (ushort)MeditationTime;
        await Say("shrine-begin");
        Play(Ultima4Music.Vision);
        for (var cycle = 0; cycle < cycles; cycle++)
        {
            for (var i = 0; i < breaths; i++)
            {
                await Delay(1);
                Put('.');
            }
            Drain();
            await Say("shrine-mantra");
            var mantra = await ReadLine(AnswerLength);
            NewLine();
            if (SameWord(mantra, text["mantra", virtue], wholeWord))
                continue;
            await Say("shrine-wrong-mantra");
            await LowerKarma(Ultima4Virtue.Spirituality, karmaPerCycle);
            return;
        }
        if (cycles == mostCycles && Party.Karma[virtue] == FullKarma)
        {
            await Say("shrine-elevation");
            await Print(text["virtue-name", virtue]);
            InvertView();
            Sound(Cue.Magic, elevationSound);
            InvertView();
            NewLine();
            var karma = Party.Karma;
            karma[virtue] = 0;
            ShowParty();
            await WaitForKey();
            await Say("shrine-vision");
            // Routine e6df
            Scene = Ultima4Scene.Picture;
            Report(new Ultima4ClearViewEvent());
            Report(new Ultima4PictureEvent(text["vision-picture", virtue]));
            await WaitForKey();
        }
        else
        {
            await Say("shrine-pure");
            RaiseKarma(Ultima4Virtue.Spirituality, cycles * karmaPerCycle);
            await WaitForKey();
            NewLine();
            await Print(text["vision", virtue * mostCycles + cycles - 1]);
            await ReadKey(Ultima4Input.AnyKey, wait: Ultima4Wait.AnyKey);
        }
        NewLine();
    }

    // Routine 3c54, scene 7
    private void RedrawShrine()
    {
        FlowTiles();
        View.CopyTo(Shown, 0);
        ShowView();
    }
}
