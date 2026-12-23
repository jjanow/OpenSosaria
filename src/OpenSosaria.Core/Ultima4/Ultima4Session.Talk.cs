namespace OpenSosaria.Core;

/// <summary>Talking with people. See docs/re/ultima4/talk.md.</summary>
public sealed partial class Ultima4Session
{
    // The words people know, in the order in which they are looked for. A person's own two are in the middle.
    private const int Bye = 0, FirstOwnWord = 5, SecondOwnWord = 6, KnownWords = 9;
    private const int Companion = Ultima4Objects.Count - 1, CompanionRecord = 1, LettersCompared = 4;

    /// <summary>What a person says: one record of a .TLK file.</summary>
    private sealed class Person
    {
        internal const int Length = 0x120;
        private const int HeaderLength = 3;
        private readonly string[] lines = new string[12];

        internal Person(ReadOnlySpan<byte> record)
        {
            (QuestionWord, TestsHumility, TurnsAway) = (record[0], record[1] != 0, record[2]);
            var at = HeaderLength;
            for (var i = 0; i < lines.Length; i++)
            {
                var end = at;
                while (end < record.Length && record[end] != 0)
                    end++;
                lines[i] = System.Text.Encoding.Latin1.GetString(record[Math.Min(at, record.Length)..end]);
                at = end + 1;
            }
            if (Look is [>= 'A' and <= 'Z', ..])
                lines[2] = char.ToLowerInvariant(Look[0]) + Look[1..];
        }

        /// <summary>The word after whose answer the person asks something, by its place among all words.</summary>
        internal byte QuestionWord { get; }
        internal bool TestsHumility { get; }
        /// <summary>The chance in 256 that the person ends the talk, each time a word is said.</summary>
        internal byte TurnsAway { get; }
        internal string Name => lines[0];
        internal string Pronoun => lines[1];
        internal string Look => lines[2];
        internal string Job => lines[3];
        internal string Health => lines[4];
        internal string FirstAnswer => lines[5];
        internal string SecondAnswer => lines[6];
        internal string Question => lines[7];
        internal string YesAnswer => lines[8];
        internal string NoAnswer => lines[9];
        internal string FirstWord => lines[10].TrimEnd(' ');
        internal string SecondWord => lines[11].TrimEnd(' ');
        /// <summary>Whether the name is only what the person is, as in "a guard".</summary>
        internal bool HasNoName => SameWord(Name, "a ", 2) || SameWord(Name, "the ", 4);
    }

    /// <summary>Sixteenths of the turns: a question or a gift counts for a virtue once in each.</summary>
    private uint VirtueTime => Party.Moves >> 4;

    /// <summary>Talks to somebody next to the party, or to a seller behind the counter's sign (routine a6f3).</summary>
    private async Task Talk()
    {
        await Say("talk");
        if (Party.Lit != 0)
        {
            await RefuseDriftOnly();
            return;
        }
        var step = await ReadDirection(text["talk-direction"]);
        if (step == default)
            return;
        var (x, y) = ((byte)(Party.X + step.X), (byte)(Party.Y + step.Y));
        if (x < MapSize && y < MapSize && Party.Location != 0)
            if (CellAt(x, y) is >= Ultima4WorldTiles.FirstLetter and <= Ultima4WorldTiles.LastLetter)
            {
                var (sellerX, sellerY) = ((byte)(x + step.X), (byte)(y + step.Y));
                if (sellerX < MapSize && sellerY < MapSize && FindObject(sellerX, sellerY) is >= 0 and var seller &&
                    Objects.Tile[seller] == Ultima4WorldTiles.Merchant)
                {
                    Play(Ultima4Music.Shop);
                    await TalkToSeller(y);
                    Play(Ultima4Music.Resume);
                    return;
                }
            }
            else if (FindObject(x, y) is >= 0 and var index && Objects.Talk[index] != 0)
            {
                var isKing = Objects.Tile[index] == Ultima4WorldTiles.LordBritish;
                Play(isKing ? Ultima4Music.Audience : Ultima4Music.Silence);
                await (isKing ? TalkToLordBritish() : TalkTo(index));
                RestartMusic(isKing ? Ultima4Music.Place : Ultima4Music.Resume);
                return;
            }
        await Say("no-response");
    }

    private readonly byte[] personRecord = new byte[Person.Length];

    /// <summary>A person's words, one after the other (routine a4b4).</summary>
    private async Task TalkTo(int index)
    {
        Enemy = Objects.Tile[index];
        const int guardMargin = 0x40, wordLength = 10;
        var conversations = files.Read(text["talk-file", Party.Location - 1]);
        // One merchant of Vesper has a number past the end of the file. The program then repeats who spoke last.
        if (Objects.Talk[index] * Person.Length is var end && end <= conversations.Length)
            conversations.AsSpan(end - Person.Length, Person.Length).CopyTo(personRecord);
        var person = new Person(personRecord);
        var size = Party.Size;
        await Say("talk-meet");
        await PrintLine(person.Look);
        if ((Random.Next() & 1) != 0)
        {
            NewLine();
            await Introduce("talk-i-am");
        }
        while (true)
        {
            await Say("talk-interest");
            var word = await ReadLine(wordLength);
            NewLine();
            if (word.Length == 0)
                break;
            var mood = person.TurnsAway - Random.Next();
            if (mood > 0)
            {
                await Print(mood >= guardMargin && !person.HasNoName ? person.Name : person.Pronoun);
                await Say(mood >= guardMargin ? "talk-on-guard" : "talk-turns-away");
                if (mood >= guardMargin)
                    Objects.Behaviour[index] = Attacks;
                return;
            }
            var known = 0;
            while (known < KnownWords && Known(known) is { Length: > 0 } candidate && !SameWord(candidate, word, LettersCompared))
                known++;
            if (known == Bye)
                break;
            // A person without a word of their own knows none of those behind it either.
            if (known == KnownWords || Known(known).Length == 0)
            {
                await Say("talk-no-help");
                continue;
            }
            NewLine();
            await Answer(known);
            if (Party.Size != size)
                return;
            if (known == person.QuestionWord)
                await AskQuestion(person);
        }
        await Say("talk-bye");

        string Known(int at) => at switch
        {
            FirstOwnWord => person.FirstWord,
            SecondOwnWord => person.SecondWord,
            _ => text["talk-word", at]
        };

        async Task Introduce(string says)
        {
            await Print(person.Pronoun);
            await Say(says);
            await PrintLine(person.Name);
        }

        async Task Answer(int known)
        {
            switch (known)
            {
                case 1: await Introduce("talk-name"); break;
                case 2: await Say("talk-look"); await PrintLine(person.Look); break;
                case 3: await PrintLine(person.Job); break;
                case 4: await PrintLine(person.Health); break;
                case FirstOwnWord: await PrintLine(person.FirstAnswer); break;
                case SecondOwnWord: await PrintLine(person.SecondAnswer); break;
                case 7: await AskToJoin(person, index); break;
                default: await Give(person, index); break;
            }
        }
    }

    private async Task PrintLine(string value)
    {
        await Print(value);
        NewLine();
    }

    /// <summary>The person's own question, which may test the party's humility (routine a163).</summary>
    private async Task AskQuestion(Person person)
    {
        const int answerLength = 3, pride = 5, modesty = 10;
        NewLine();
        await ReadKey(Ultima4Input.AnyKey, wait: Ultima4Wait.AnyKey);
        await Print(person.Question);
        await Say("talk-you-say");
        while (true)
        {
            var typed = await ReadLine(answerLength);
            NewLine();
            if (typed.Length == 0)
                return;
            var answer = UpperCase(typed[0]);
            if (answer is not ('Y' or 'N'))
            {
                await Say("talk-yes-or-no");
                continue;
            }
            if (person.TestsHumility)
                if (answer == 'Y')
                    await LowerKarma(Ultima4Virtue.Humility, pride);
                else if (VirtueTime != Party.LastVirtue)
                    RaiseKarma(Ultima4Virtue.Humility, modesty);
            await Print(answer == 'Y' ? person.YesAnswer : person.NoAnswer);
            Party.LastVirtue = (ushort)VirtueTime;
            NewLine();
            return;
        }
    }

    /// <summary>
    /// The first person of a towne may join, unless the leader is of the same profession, for a party that is good and
    /// experienced enough (routine a2bd).
    /// </summary>
    private async Task AskToJoin(Person person, int index)
    {
        const int leastKarma = 40, hitPointsPerMember = 100;
        var profession = Party.Location - Ultima4Places.FirstTowne;
        if (Objects.Talk[index] != CompanionRecord || profession is < 0 or >= Ultima4Party.Virtues ||
            (int)Party.Members[0].Profession == profession)
        {
            await Print(person.Pronoun);
            await Say("talk-cannot-join");
            return;
        }
        if (Party.Karma[profession] is not 0 and < leastKarma)
        {
            await Say("join-not");
            await Print(text["virtue-adjective", profession]);
            await Say("join-enough");
            return;
        }
        if (Party.Members[0].MaximumHitPoints < (Party.Size + 1) * hitPointsPerMember)
        {
            await Say("join-inexperienced");
            return;
        }
        await Say("joined");
        // Every towne keeps its companion in the last place.
        PutOffObject(Companion);
        (Objects.Talk[Companion], Objects.Behaviour[Companion]) = (0, 0);
        Redraw();
        for (var i = Ultima4Party.MaximumMembers - 1; i >= 0; i--)
            if ((int)Party.Members[i].Profession == profession)
            {
                SwapMembers(i, Party.Size);
                break;
            }
        Party.Size++;
        ClearParty();
        ShowParty();
    }

    /// <summary>Gold for a beggar (routine a3a2).</summary>
    private async Task Give(Person person, int index)
    {
        const int digits = 2, kindness = 2;
        if (Objects.Tile[index] != Ultima4WorldTiles.Beggar)
        {
            await Print(person.Pronoun);
            await Say("give-refused");
            return;
        }
        await Say("give-how-much");
        var gold = await ReadNumber(digits);
        if (gold <= 0)
            return;
        if (gold > Party.Gold)
        {
            await Say("give-too-much");
            return;
        }
        Party.Gold -= (ushort)gold;
        ShowParty();
        await Print(person.Pronoun);
        await Say("give-thanks");
        if (VirtueTime != Party.LastVirtue)
            RaiseKarma(Ultima4Virtue.Compassion, kindness);
        Party.LastVirtue = (ushort)VirtueTime;
    }
}
