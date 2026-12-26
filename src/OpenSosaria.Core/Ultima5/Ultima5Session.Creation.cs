namespace OpenSosaria.Core;

/// <summary>A new character: a name, a sex and seven questions between two virtues (FONT_ecea).</summary>
public sealed partial class Ultima5Session
{
    private const int NameLimit = 8, Virtues = 8;
    private const byte Male = 0x0B, Female = 0x0C, LeastStrength = 20;

    /// <summary>The questions: which virtues are out, which had a turn in this round, and the sums of the answers (bd2a to bd3e).</summary>
    private struct Questions
    {
        public bool[] IsOut, IsAsked;
        public byte Intelligence, Dexterity, Strength;
    }

    internal async Task CreateCharacter()
    {
        const Ultima5PictureFile cards = Ultima5PictureFile.Creation;
        ReadOnlyMemory<int> rounds = new[] { 4, 2, 1 };
        Report(new Ultima5SceneEvent(Ultima5Scene.Creation, 0));
        LoadNewGame();
        ClearMenuTitle(200);
        SetColour(Black);
        Fill(8, 128, 311, 191);
        MoveCursor(17, 3);
        PrintText("create-name");
        MoveCursor(19, 14);
        Put((byte)':');
        var character = State.Character(0);
        await ReadStillLine(NameLimit, character.NameField);
        if (character.Name.Length == 0)
        {
            State.Location = HoldsPictures;
            return;
        }
        MoveCursor(21, 8);
        PrintText("create-sex");
        byte sex;
        do
            sex = UpperCased(await ReadKey(Ultima5Input.Choice, "MF"));
        while (sex is not ((byte)'M' or (byte)'F'));
        Put(sex);
        character.Sex = sex == 'M' ? Male : Female;

        book = new() { Right = 320, InnerLeft = 175, InnerRight = 320, InnerTop = 89, InnerBottom = 200, X = 0, Y = 9, Space = book.Space };
        Report(new Ultima5SceneEvent(Ultima5Scene.Creation, 1));
        ClearPage(1);
        DrawSprite(cards, 0, 0, 0x60);
        WriteInBook(ReadBookText("QUESTION.DAT", 0));
        CopyPage(1, 0);
        book.InnerTop = 200;
        await ReadAnyKey();

        var questions = new Questions
        {
            IsOut = new bool[Virtues], IsAsked = new bool[Virtues],
            Intelligence = character.Intelligence, Dexterity = character.Dexterity, Strength = character.Strength
        };
        for (var round = 0; round < rounds.Length; round++)
        {
            Array.Clear(questions.IsAsked);
            for (var i = 0; i < rounds.Span[round]; i++)
                questions = await AskBetweenVirtues(questions);
        }

        (book.X, book.Y, book.InnerTop, book.InnerLeft, book.InnerRight, book.Space) = (0, 0, 90, 0, 166, 4);
        var end = ReadBookText("QUESTION.DAT", rules.FilePlace("creation-end"));
        Report(new Ultima5SceneEvent(Ultima5Scene.Creation, 3));
        ClearPage(1);
        DrawSprite(cards, 10, 0xA8, 100);
        WriteInBook(end);
        book.Space = WideSpace;
        CopyPage(1, 0);
        await ReadAnyKey();
        ClearPage(1);
        SelectPage(0);
        character.Intelligence = character.MagicPoints = questions.Intelligence;
        character.Dexterity = questions.Dexterity;
        character.Strength = Math.Max(questions.Strength, LeastStrength);
        Put(ClearWindow);
        MoveCursor(10, 0);
        SaveNewGame();
        State.Location = HoldsPictures;
    }

    private void LoadNewGame() => files.Read(NewGameFile).AsSpan(0, Ultima5State.SaveLength).CopyTo(State.Save);

    /// <summary>The first saved game of a character. Nothing lies about in Britannia yet; the Underworld has what INIT.OOL says.</summary>
    private void SaveNewGame()
    {
        const int half = Ultima5Object.Length * Ultima5Object.Count;
        State.Away.AsSpan(0, half).Clear();
        files.Read("INIT.OOL").AsSpan(0, half).CopyTo(State.Away.AsSpan(half));
        files.Write(SavedObjectsFile, State.Away);
        files.Write(SavedGameFile, State.Save);
        BeginAutomap();
    }

    /// <summary>A virtue that is still in and had no turn in this round (FONT_eb78).</summary>
    private int DrawVirtue(Questions questions)
    {
        int virtue;
        do
            virtue = Random.Next(Virtues - 1);
        while (questions.IsAsked[virtue] || questions.IsOut[virtue]);
        questions.IsAsked[virtue] = true;
        return virtue;
    }

    /// <summary>One question. The virtue that is not chosen is out (FONT_eba8).</summary>
    private async Task<Questions> AskBetweenVirtues(Questions questions)
    {
        const Ultima5PictureFile cards = Ultima5PictureFile.Creation;
        const int frame = 1, firstVirtue = 2, rightCard = 0xB8;
        ClearPage(1);
        DrawSprite(cards, frame, 0x10, 0);
        DrawSprite(cards, frame, 200, 0);
        (book.X, book.Y) = (0, 0x98);
        int first = DrawVirtue(questions), second = DrawVirtue(questions);
        int left = Math.Min(first, second), right = Math.Max(first, second);
        Report(new Ultima5SceneEvent(Ultima5Scene.Creation, 2, left, right));
        DrawSprite(cards, left + firstVirtue, rules.CardX[left], rules.CardY[left]);
        DrawSprite(cards, right + firstVirtue, rules.CardX[right] + rightCard, rules.CardY[right]);
        WriteInBook(ReadBookText("QUESTION.DAT", rules.QuestionOffset(first, second)));
        CopyPage(1, 0);
        byte answer;
        do
            answer = UpperCased(await ReadKey(Ultima5Input.Choice, "AB", cursor: false));
        while (answer is not ((byte)'A' or (byte)'B'));
        var (chosen, other) = answer == 'A' ? (left, right) : (right, left);
        questions.Intelligence += rules.VirtueIntelligence[chosen];
        questions.Dexterity += rules.VirtueDexterity[chosen];
        questions.Strength += rules.VirtueStrength[chosen];
        questions.IsOut[other] = true;
        return questions;
    }
}
