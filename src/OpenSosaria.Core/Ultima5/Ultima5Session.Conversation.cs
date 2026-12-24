namespace OpenSosaria.Core;

/// <summary>
/// The language of the conversation files (overlay TALK). See docs/re/ultima5/talk.md for its codes and docs/re/ultima5/dos-formats.md for
/// the files.
/// </summary>
public sealed partial class Ultima5Session
{
    private const byte AvatarsName = 0x81, EndTalk = 0x82, PauseTalk = 0x83, JoinParty = 0x84, TakeGold = 0x85, GiveThing = 0x86, NextAnswer = 0x87, AskName = 0x88,
        RaiseKarma = 0x89, LowerKarma = 0x8A, Alarm = 0x8B, IfNameKnown = 0x8C, TalkLine = 0x8D, TurnRunes = 0x8E, AwaitKey = 0x8F, EndOfAnswers = 0x90, FirstLabel = 0x91,
        LastLabel = 0x9F, TalkQuote = 0xA2, IfKarma = 0xFE, AskInterest = 0xFF;
    // Entries of a script. Pairs of a keyword and an answer follow.
    private const int NameEntry = 0, LookEntry = 1, GreetingEntry = 2, JobEntry = 3, FarewellEntry = 4, FirstKeyword = 5;
    private const int TypedLength = 15, WordLength = 16;

    /// <summary>The person who speaks (bcdc).</summary>
    private int speaker;
    /// <summary>The person's part of the file (b21e) and the place that is read (bcde).</summary>
    private byte[] script = [];
    private int scriptAt;
    /// <summary>What the player typed last (bcf8), the label in use (bcf4), and the bytes that a code waits for (bce0).</summary>
    private string typed = "";
    private byte talkLabel;
    private readonly byte[] talkNumbers = new byte[4], talkWord = new byte[WordLength];

    /// <summary>
    /// What stays from one conversation to the next (4aee): the code that waits for more bytes, how many it has, the mask that makes runes, the
    /// length of the unfinished word, whether a question is asked, the last column written, the last code, and whether a whole word came last.
    /// </summary>
    internal byte[] TalkMemory { get; } = [0, 0, 0xFF, 0, 0, 0, 0, 0];
    private ref byte WaitingCode => ref TalkMemory[0];
    private ref byte BytesGiven => ref TalkMemory[1];
    private ref byte RuneMask => ref TalkMemory[2];
    private ref byte WordFilled => ref TalkMemory[3];
    private ref byte IsQuestion => ref TalkMemory[4];
    private ref byte LastWritten => ref TalkMemory[5];
    private ref byte LastCode => ref TalkMemory[6];
    private ref byte AfterWord => ref TalkMemory[7];

    /// <summary>A whole conversation (routine d1fe), by its number in the file for the kind of place.</summary>
    private async Task Converse(int number)
    {
        const int headerLength = 0x200, scriptLength = 0x400;
        var file = files.Read(text["talk-file", State.Location - 1 >> 3 & 3]);
        script = new byte[scriptLength];
        file.AsSpan(0, Math.Min(headerLength, file.Length)).CopyTo(script);
        for (var entry = 0; entry < HeaderWord(0); entry++)
        {
            if (HeaderWord(1 + entry * 2) != number)
                continue;
            var offset = HeaderWord(2 + entry * 2);
            file.AsSpan(offset, Math.Min(scriptLength, file.Length - offset)).CopyTo(script);
            if (!await Greet() && !await AskForInterest())
                await SayFarewell();
            break;
        }
        StealSomething();

        int HeaderWord(int index) => script[index * 2] | script[index * 2 + 1] << 8;
    }

    /// <summary>The bytes up to one of two that end the search (routine c6a8). The reader is left after it.</summary>
    /// <returns>Whether it was the one that is looked for.</returns>
    private bool SkipPast(byte wanted, byte end)
    {
        while (scriptAt < script.Length)
        {
            var code = script[scriptAt++];
            if (code == wanted)
                return true;
            if (code == end)
                return false;
        }
        return false;
    }

    private bool SkipText() => SkipPast(0, EndOfAnswers);

    /// <summary>Finds the text of a label (from routine c8ba).</summary>
    private void FindLabel()
    {
        for (scriptAt = 0; scriptAt < script.Length && script[scriptAt] != talkLabel;)
            SkipPast(EndOfAnswers, LastLabel);
    }

    /// <summary>Whether the typed text has a word that begins with a keyword. For the program only the first place where the keyword stands counts.</summary>
    private bool IsTyped(string keyword)
    {
        for (var start = 0; FindText(typed[start..], keyword) is >= 0 and var found; start += found + 1)
        {
            if (start + found == 0 || typed[start + found - 1] == ' ')
                return true;
            if (rules.PlaysAsProgram)
                return false;
        }
        return false;
    }

    /// <summary>The keyword that the reader is at.</summary>
    private bool IsScriptWordTyped()
    {
        var end = Array.IndexOf(script, (byte)0, Math.Min(scriptAt, script.Length));
        return IsTyped(System.Text.Encoding.Latin1.GetString(script.AsSpan(scriptAt..(end < 0 ? script.Length : end))));
    }

    /// <summary>Speaks from the reader on (routine c708).</summary>
    /// <returns>Whether the conversation is over.</returns>
    private async Task<bool> Speak()
    {
        while (scriptAt < script.Length && script[scriptAt] != 0)
            if (await Utter(script[scriptAt++]))
                return true;
        return false;
    }

    /// <summary>Speaks an entry (routine c72a).</summary>
    private Task<bool> SpeakEntry(int entry)
    {
        scriptAt = 0;
        for (; entry > 0; entry--)
            SkipText();
        return Speak();
    }

    private Task UtterLine() => Utter(TalkLine);
    private Task UtterQuote() => Utter(TalkQuote);

    private async Task UtterEnd()
    {
        await UtterQuote();
        await UtterLine();
        await UtterLine();
    }

    /// <summary>What the person looks like, and a greeting or, one time in two, the name (routine d09c).</summary>
    private async Task<bool> Greet()
    {
        PrintText("talk-you-see");
        if (await SpeakEntry(LookEntry))
            return true;
        await UtterLine();
        await UtterLine();
        if (KnowsName())
        {
            await UtterQuote();
            if (await SpeakEntry(GreetingEntry))
                return true;
        }
        else
        {
            Random.State = TimeSeed();
            if (Random.Next(1) == 0)
                return false;
            PrintText("talk-called");
            if (await SpeakEntry(NameEntry))
                return true;
        }
        await UtterEnd();
        return false;
    }

    private async Task<bool> SayFarewell()
    {
        await UtterQuote();
        if (!await SpeakEntry(FarewellEntry))
        {
            await UtterQuote();
            await UtterLine();
        }
        return true;
    }

    /// <summary>The player's line, after what is still to be written (routine c9ac).</summary>
    private async Task AskForLine()
    {
        WriteWord();
        typed = await ReadLine(TypedLength);
    }

    /// <summary>
    /// The bits of who knows the party's name, by location (5bd6, routines ccc2 and ccfa).
    /// </summary>
    private ref byte NameBits(int person) => ref State.At(0x5BD6 + State.Location * 4 + (person & 31) / 8);
    private bool KnowsName() => (NameBits(speaker) & 1 << (speaker & 7)) != 0;
    private void LearnName() => NameBits(speaker) |= (byte)(1 << (speaker & 7));

    private enum Common { Answered, IsOver, IsNone }

    /// <summary>Words that all people know (routine ca84's first half): name, job, farewell, and what one does not say.</summary>
    private async Task<Common> AnswerCommonWords()
    {
        const int words = 34;
        for (var word = 0; word < words; word++)
            if (IsTyped(text["talk-common", word]) && await AnswerCommonWord(word) is not Common.IsNone and var answer)
                return answer;
        return Common.IsNone;
    }

    /// <summary>One of them (routine c9d4). In answer to a question only the rude ones count.</summary>
    private async Task<Common> AnswerCommonWord(int word)
    {
        const int name = 0, lastJob = 2, lastFarewell = 4;
        if (word > lastFarewell)
        {
            PrintText("talk-language");
            await UtterEnd();
            await PauseShortly();
            return Common.Answered;
        }
        if (IsQuestion != 0)
            return Common.IsNone;
        if (word > lastJob)
        {
            await SayFarewell();
            return Common.IsOver;
        }
        if (word == name)
            PrintText("talk-my-name");
        else
            await UtterQuote();
        if (await SpeakEntry(word == name ? NameEntry : JobEntry))
            return Common.IsOver;
        await UtterEnd();
        return Common.Answered;
    }

    /// <summary>About a second and a half, or until a key.</summary>
    private async Task PauseShortly()
    {
        const int ticks = 28;
        for (var tick = 0; tick < ticks; tick++)
        {
            Redraw();
            if (await ReadKey(turns: 1, cursor: false) != 0)
                break;
        }
    }

    /// <summary>The player asks until the conversation is over (routine ca84).</summary>
    private async Task<bool> AskForInterest()
    {
        while (true)
        {
            IsQuestion = 0;
            PrintText("talk-interest");
            await AskForLine();
            if (typed == "")
            {
                PrintText("talk-bye");
                return await SayFarewell();
            }
            await UtterLine();
            await UtterLine();
            switch (await AnswerCommonWords())
            {
                case Common.IsOver:
                    return true;
                case Common.Answered:
                    continue;
            }
            if (FindKeyword() is not -1 and var keyword)
            {
                await UtterQuote();
                if (await SpeakEntry(FirstKeyword + 1 + keyword * 2))
                    return true;
            }
            else
                PrintText("talk-cannot-help");
            await UtterEnd();
        }
    }

    /// <summary>The number of the person's own keyword that was typed, or -1 (routines c958 and c91a).</summary>
    private int FindKeyword()
    {
        for (var keyword = 0; ; keyword++)
        {
            scriptAt = 0;
            for (var entry = 0; entry < FirstKeyword + keyword * 2; entry++)
                if (!SkipText())
                    return -1;
            if (IsScriptWordTyped())
                return keyword;
        }
    }

    /// <summary>
    /// A label: the person asks something and the player's answer leads on (routine cbdc). If the conversation does not end there, the
    /// player may ask again.
    /// </summary>
    private async Task<bool> AskAtLabel(byte label)
    {
        talkLabel = label;
        do
        {
            await UtterQuote();
            FindLabel();
            scriptAt++;
            if (await Speak())
                return true;
            await UtterQuote();
            while (true)
            {
                await UtterLine();
                await UtterLine();
                IsQuestion = 0xFF;
                PrintText("talk-respond");
                await AskForLine();
                if (typed != "")
                    break;
                PrintText("talk-what");
            }
            await UtterLine();
            await UtterLine();
            switch (await AnswerCommonWords())
            {
                case Common.IsOver:
                    return true;
                case Common.Answered:
                    continue;
            }
            break;
        }
        while (true);
        if (FindAnswer())
        {
            await UtterQuote();
            SkipText();
        }
        else
        {
            await UtterQuote();
            FindLabel();
            SkipPast(0, LastLabel);
        }
        if (await Speak())
            return true;
        await UtterEnd();
        return await AskForInterest();
    }

    /// <summary>Finds the typed answer among a label's (routine cb54).</summary>
    private bool FindAnswer()
    {
        FindLabel();
        SkipPast(0, LastLabel);
        SkipPast(0, LastLabel);
        do
            if (IsScriptWordTyped())
                return true;
        while (SkipText() && SkipText());
        return false;
    }

    /// <summary>One code of a script (routine ceb2).</summary>
    /// <returns>Whether the conversation is over.</returns>
    private async Task<bool> Utter(byte code)
    {
        if (WaitingCode != 0)
            return await GiveToWaitingCode(code);
        BytesGiven = 0;
        switch (code)
        {
            case TalkQuote when LastCode == TalkQuote:
                break;
            case AvatarsName:
                foreach (var letter in State.Character(0).Name)
                    await Utter((byte)(letter | 0x80));
                break;
            case EndTalk:
                return true;
            case PauseTalk:
                await PauseShortly();
                break;
            case JoinParty:
                return await Join();
            case TakeGold or GiveThing or IfNameKnown or IfKarma:
                WaitingCode = code;
                break;
            case NextAnswer:
                return await SpeakNextAnswer();
            case AskName:
                await AskForName();
                break;
            case RaiseKarma:
                Raise(ref State.Karma, 1, Ultima5State.MostOfAThing);
                break;
            case LowerKarma:
                Lower(ref State.Karma, 1);
                break;
            case Alarm:
                CallGuards();
                break;
            case TurnRunes:
                RuneMask ^= 0x80;
                break;
            case AwaitKey:
                await ReadCommandKey(Ultima5Input.AnyKey);
                break;
            case >= FirstLabel and <= LastLabel:
                return await AskAtLabel(code);
            case AskInterest:
                WriteWord();
                return await AskForInterest();
            case <= 0x80:
                WriteLetter(' ' | 0x80);
                var word = text["talk-word", code];
                foreach (var letter in word)
                    WriteLetter((byte)(letter | 0x80));
                if (word == "")
                    WriteLetter(code);
                else
                    AfterWord = 1;
                break;
            default:
                LastCode = (byte)((code == TalkLine ? NewLine | 0x80 : code) & RuneMask);
                var written = LastCode;
                if (AfterWord != 0)
                    WriteLetter(' ' | 0x80);
                WriteLetter(written);
                AfterWord = 0;
                break;
        }
        return false;
    }

    /// <summary>A keyword with more than one spelling shares the answer after the next (routine c73e).</summary>
    private async Task<bool> SpeakNextAnswer()
    {
        var place = scriptAt++;
        while (scriptAt < script.Length && script[scriptAt] == 0)
            scriptAt++;
        while (scriptAt < script.Length && script[scriptAt++] != 0)
        {
        }
        if (await Speak())
            return true;
        scriptAt = place;
        return false;
    }

    /// <summary>A byte that belongs to the code before it (routine cd3e).</summary>
    private async Task<bool> GiveToWaitingCode(byte value)
    {
        const int digits = 3;
        var code = WaitingCode;
        if (code is TakeGold or IfKarma)
        {
            talkNumbers[BytesGiven++] = value;
            if (BytesGiven < (code == TakeGold ? digits : 2))
                return false;
        }
        switch (code)
        {
            case TakeGold when await PayPerson():
                return true;
            case GiveThing:
                TakeFromPerson(value & 0x7F);
                break;
        }
        (WaitingCode, BytesGiven) = (0, 0);
        switch (code)
        {
            case IfNameKnown when KnowsName():
                return value == AskInterest ? await AskForInterest() : await AskAtLabel(value);
            case IfKarma when State.Karma >= talkNumbers[0]:
                return await AskAtLabel(talkNumbers[1]);
        }
        return false;
    }

    /// <summary>The party pays (routine c536). Without enough gold the talk goes on elsewhere. Alms raise the karma once in a hundred turns.</summary>
    private async Task<bool> PayPerson()
    {
        const byte beggar = 0x6C, turnsBetween = 99;
        var price = 0;
        for (var digit = 0; digit < 3; digit++)
            price = price * 10 + (talkNumbers[digit] & 0x7F) - '0';
        if (State.Gold < price)
        {
            WordFilled = 0;
            Say("talk-no-gold");
            PrintText("talk-no-gold-end");
            (WaitingCode, BytesGiven) = (0, 0);
            return await AskForInterest();
        }
        State.Gold -= (short)price;
        ShowParty();
        if ((State.Object(State.Person(speaker).Object).Tile & 0xFC) == beggar && State.TurnsSinceAlms > turnsBetween)
        {
            State.TurnsSinceAlms = 0;
            Raise(ref State.Karma, 1, Ultima5State.MostOfAThing);
            if (State.Gold == 0)
                Raise(ref State.Karma, 2, Ultima5State.MostOfAThing);
        }
        return false;
    }

    /// <summary>A person gives something (routine c602): a piece of arms by its number, or something else by a letter.</summary>
    private void TakeFromPerson(int thing)
    {
        const byte owned = 0xFF;
        switch (thing)
        {
            case < '@':
                Add(ref State.Arms(thing));
                break;
            case 'A':
                State.Food = Ultima5State.More(State.Food, 1);
                ShowParty();
                break;
            case 'B':
                State.Gold = Ultima5State.More(State.Gold, 1);
                ShowParty();
                break;
            case 'C': Add(ref State.Keys); break;
            case 'D': Add(ref State.Gems); break;
            case 'E': Add(ref State.Torches); break;
            case 'F': Add(ref State.Grapples); break;
            case 'G': Add(ref State.Carpets); break;
            case 'H': State.Sextants = owned; break;
            case 'I': State.Spyglasses = owned; break;
            case 'J': State.BlackBadge = owned; break;
            case 'K': Add(ref State.SkullKeys); break;
        }

        static void Add(ref byte count) => Raise(ref count, 1, Ultima5State.MostOfAThing);
    }

    /// <summary>The person joins the party (routine c78a). It is found in the saved game by the first three letters of its name.</summary>
    private async Task<bool> Join()
    {
        const int letters = 3;
        if (State.PartyCount == Ultima5State.PartySize)
        {
            await ReadCommandKey(Ultima5Input.AnyKey);
            PrintText("talk-party-full");
            PrintText("talk-seek-me");
            return false;
        }
        var name = System.Text.Encoding.Latin1.GetString(script.AsSpan(0, letters));
        for (var index = Ultima5State.Members - 1; index > 0; index--)
        {
            var character = State.Character(index);
            if (character.Name.Length < letters || !IsSameText(character.Name[..letters], name))
                continue;
            character.Whereabouts = 0;
            var next = State.Character(State.PartyCount).Record;
            var joining = character.Record.ToArray();
            next.CopyTo(character.Record);
            joining.CopyTo(next);
            State.PartyCount++;
            LosePerson(speaker);
            RemovePerson(speaker);
            ShowParty();
            WriteWord();
            return true;
        }
        WriteLetter(Quote);
        WriteLetter(NewLine);
        PrintText("talk-no-match");
        return true;
    }

    /// <summary>The person asks for the name (routine cdf8). Any member's will do.</summary>
    private async Task AskForName()
    {
        const int letters = 4;
        await UtterQuote();
        WriteWord();
        PrintText("talk-ask-name");
        PrintText("talk-ask-respond");
        await AskForLine();
        (WaitingCode, BytesGiven) = (0, 0);
        if (typed == "")
        {
            PrintText("talk-no-name");
            return;
        }
        for (var member = 0; member < State.PartyCount; member++)
        {
            var name = State.Character(member).Name;
            if (!IsTyped(name.Length > letters ? name[..letters] : name))
                continue;
            LearnName();
            PrintText("talk-pleasure");
            return;
        }
        PrintText("talk-other-name");
    }

    /// <summary>
    /// Adds a letter to the word at hand, which is written when it is whole (routine c4f4). A longer one is written in parts, of which the program loses
    /// the 17th letter.
    /// </summary>
    internal void WriteLetter(int code)
    {
        const int lineWidth = 17;
        if (WordFilled == WordLength && !rules.PlaysAsProgram)
            WriteWord();
        if (WordFilled != WordLength)
        {
            talkWord[WordFilled++] = (byte)code;
            if (code is not (NewLine | 0x80 or ' ' | 0x80))
                return;
            if (Current.Column + WordFilled > lineWidth)
                Put(NewLine);
        }
        WriteWord();
    }

    /// <summary>Writes the word at hand (routine c462). A letter without the highest bit is a rune.</summary>
    internal void WriteWord()
    {
        const int fullLine = 15;
        if (WordFilled == 0)
            return;
        for (var i = 0; i < WordFilled; i++)
        {
            Font = (talkWord[i] & 0x80) == 0 ? Runes : Letters;
            var letter = (byte)(talkWord[i] & 0x7F);
            if (Current.Column == 0 && letter == ' ')
                continue;
            // After a full line the text has moved to the next one by itself.
            if (letter == NewLine && LastWritten >= fullLine)
            {
                LastWritten = 0;
                continue;
            }
            if (letter != NewLine)
                LastWritten = (byte)Current.Column;
            Put(letter);
        }
        WordFilled = 0;
        Font = Letters;
    }

    /// <summary>
    /// Where the Shadowlord of falsehood is, whoever one talks to steals something (routine d100): a key, gem or torch, else the last
    /// piece of arms, potion or scroll, else gold.
    /// </summary>
    private void StealSomething()
    {
        const int falsehood = 0;
        if (State.ShadowlordHere != falsehood)
            return;
        PrintText("talk-stolen");
        Slide(800, 2000, 1, 50);
        Random.State = TimeSeed();
        if (State.Keys != 0 || State.Gems != 0 || State.Torches != 0)
        {
            while (true)
            {
                ref var tool = ref State.Tools(Random.Next(2));
                if (tool == 0)
                    continue;
                tool--;
                return;
            }
        }
        if (StealLast(0x57C0, Ultima5State.ArmsKinds) || StealLast(0x5828, 8) || StealLast(0x5820, Ultima5State.ScrollKinds))
            return;
        State.Gold = Ultima5State.Less(State.Gold, Random.Next(15, 1));
        ShowParty();

        bool StealLast(int address, int kinds)
        {
            for (var kind = kinds - 1; kind >= 0; kind--)
            {
                ref var owned = ref State.At(address + kind);
                if (owned == 0)
                    continue;
                owned--;
                return true;
            }
            return false;
        }
    }
}
