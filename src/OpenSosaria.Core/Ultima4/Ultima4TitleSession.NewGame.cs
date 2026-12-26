using System.Text;

namespace OpenSosaria.Core;

/// <summary>A new game: name, sex, the story and the gypsy's questions. See docs/re/ultima4/title.md.</summary>
public sealed partial class Ultima4TitleSession
{
    private const int Virtues = Ultima4Party.Virtues, Answers = 7, MaximumName = 12;
    private const int StoryRows = 0x98, StoryPages = 24;
    private const ushort Escape = 0x1B, AnswerA = 0x1E61, AnswerB = 0x3062;
    private const string AbacusSheet = "ABACUS.EGA";

    /// <summary>The virtue that won every time it was asked about, once the questions are answered (693a).</summary>
    internal int Virtue { get; private set; }
    private readonly byte[] karma = new byte[Virtues];
    private byte strength, dexterity, intelligence;

    /// <summary>Runs a new game (3030). False when the player gave it up.</summary>
    private async Task<bool> RunNewGame()
    {
        ClearMenu();
        PrintAt(16, 4, "ask-name");
        PrintAt(17, 4, "in-this-world");
        (row, column) = (TextRow, 12);
        var name = await ReadLine(MaximumName);
        if (name.Length == 0)
            return false;
        ClearMenu();
        PrintAt(17, 4, "ask-sex");
        char sex;
        var refused = false;
        while (true)
        {
            var key = (ushort)(await ReadKey(Ultima4TitleInput.Sex) & 0xFF);
            sex = Ultima4Session.UpperCase(key);
            if (sex is 'M' or 'F')
                break;
            // The program does not look for Escape in the first key.
            if (key == Escape && refused)
                return false;
            refused = true;
            Refuse();
        }
        Put(sex);
        hasFigures = false;
        await TellStory();
        await AskQuestions();
        Mark(Ultima4TitleMoment.QuestionsAnswered);
        CreateParty(name, sex);
        Outcome = Ultima4TitleOutcome.NewGame;
        return true;
    }

    /// <summary>The picture in use by the story. TITLE.EXE keeps one, and loads the next while the player reads.</summary>
    private string sheet = "";

    // 2883
    private async Task TellStory()
    {
        LoadSheet("TREE.EGA");
        Report(new Ultima4TitleClearEvent(0, 200));
        ShowSheet();
        for (var page = 0; page < StoryPages; page++)
        {
            ClearText();
            Print(text["story", page]);
            switch (page)
            {
                case 3:
                    Mark(Ultima4TitleMoment.PortalRises);
                    await MovePortal(rises: true);
                    break;
                case 5:
                    await MovePortal(rises: false);
                    Mark(Ultima4TitleMoment.PortalSank);
                    LoadSheet("PORTAL.EGA");
                    break;
                case 6: Next("TREE.EGA"); break;
                case 11: Next("OUTSIDE.EGA"); break;
                case 14: Mark(Ultima4TitleMoment.FairNears); break;
                case 15: Next("INSIDE.EGA"); break;
                case 17: Next("WAGON.EGA"); break;
                case 20: Next("GYPSY.EGA"); break;
                case 21: Next(AbacusSheet); break;
                case 23: ShowSheet(); break;
            }
            await ForgetKeys();
            await ReadKey();
        }

        void Next(string file)
        {
            ShowSheet();
            LoadSheet(file);
        }
    }

    private void LoadSheet(string file)
    {
        LoadPicture(file);
        sheet = file;
    }

    private void ShowSheet() => Copy(sheet, ScreenColumns, StoryRows, 0, 0, 0, 0);

    private void ClearText()
    {
        Report(new Ultima4TitleClearEvent(StoryRows, 200));
        (row, column) = (TextRow, 0);
    }

    /// <summary>The blue portal grows out of the ground or sinks into it (273e, 27e0). The ground is put back above it.</summary>
    private async Task MovePortal(bool rises)
    {
        const int width = 3, height = 0x18, top = 0x44, atColumn = 9, groundColumn = 9, portalColumn = 0, sinkingColumn = 3, busyLoop = 10000;
        for (var i = 1; i < height; i++)
        {
            if (rises)
            {
                Copy(sheet, width, i, portalColumn, StoryRows, top + height - i, atColumn);
                Copy(sheet, width, height - i, groundColumn, top, top, atColumn);
            }
            else
            {
                Copy(sheet, width, i, sinkingColumn, StoryRows, top, atColumn);
                Copy(sheet, width, height - i, portalColumn, StoryRows, top + i, atColumn);
            }
            await Turn(busyLoop * BusyLoopTime);
        }
        Copy(sheet, width, height, rises ? portalColumn : sinkingColumn, StoryRows, top, atColumn);
    }

    /// <summary>Seven questions, each between two virtues that were not beaten yet (2c12).</summary>
    private async Task AskQuestions()
    {
        const byte waiting = 0, won = 1, lost = 0xFF;
        const byte firstAttribute = 15, firstKarma = 50, karmaGain = 5;
        const int secondRound = 4, lastRound = 6;
        (strength, dexterity, intelligence) = (firstAttribute, firstAttribute, firstAttribute);
        Array.Fill(karma, firstKarma);
        var standing = new byte[Virtues];
        for (var answer = 0; answer < Answers; answer++)
        {
            if (answer is secondRound or lastRound)
                for (var i = 0; i < Virtues; i++)
                    if (standing[i] == won)
                        standing[i] = waiting;
            ClearText();
            var first = Draw(-1);
            var second = Draw(first);
            if (second < first)
                (first, second) = (second, first);
            Print(text[answer == 0 ? "first-cards" : answer == lastRound ? "last-cards" : "more-cards"]);
            Print(text["cards-of"]);
            ShowCard(first, isRight: false);
            Print(text["virtue", first]);
            Print(text["and"]);
            ShowCard(second, isRight: true);
            Print(text["virtue", second]);
            Print(text["consider"]);
            await ForgetKeys();
            await ReadKey();
            ClearText();
            Print(text["question", rules.Question(first, second)]);
            ushort key;
            do
            {
                key = await ReadKey(Ultima4TitleInput.Answer);
                if ((byte)key is >= (byte)'A' and <= (byte)'Z')
                    key += 'a' - 'A';
            } while (key is not (AnswerA or AnswerB));
            if (key == AnswerB)
                (first, second) = (second, first);
            Virtue = first;
            standing[first] = won;
            standing[second] = lost;
            karma[first] += karmaGain;
            var gain = rules.Gain(first);
            strength += gain.Strength;
            dexterity += gain.Dexterity;
            intelligence += gain.Intelligence;
            ShowBead(answer, first, isLost: false);
            ShowBead(answer, second, isLost: true);
        }
        ClearText();
        Print(text["final-choice"]);
        await ReadKey();
        ClearText();
        Print(text["vertigo"]);
        await ReadKey();

        int Draw(int other)
        {
            while (true)
            {
                var virtue = random.Next() & Virtues - 1;
                if (standing[virtue] == waiting && virtue != other)
                    return virtue;
            }
        }
    }

    /// <summary>A virtue's card, two to a picture, on the left or the right of the abacus (2b6d).</summary>
    private void ShowCard(int virtue, bool isRight)
    {
        const int width = 12, rows = 0x7C, top = 12, left = 1, right = 0x1B;
        ReadOnlySpan<string> sheets = ["HONCOM.EGA", "VALJUS.EGA", "SACHONOR.EGA", "SPIRHUM.EGA"];
        var file = sheets[virtue / 2];
        LoadPicture(file);
        Copy(file, width, rows, virtue % 2 == 0 ? left : right, top, top, isRight ? right : left);
    }

    /// <summary>A bead for each virtue of a question: white for the one chosen, black for the other (2b2a).</summary>
    private void ShowBead(int answer, int virtue, bool isLost) =>
        Copy(sheet, 1, 12, isLost ? 3 : 1, 0xBB, rules.BeadRow(answer), virtue + 16);

    /// <summary>The companion of the virtue gives up their place to the player (2e04).</summary>
    private void CreateParty(string name, char sex)
    {
        const byte male = 0x0B, female = 0x0C;
        const int nameAt = 20;
        var party = new Ultima4Party(files.Read("PARTY.NEW"));
        (party.X, party.Y) = rules.Start(Virtue);
        party.Size = 1;
        var virtues = party.Karma;
        for (var i = 0; i < Virtues; i++)
            virtues[i] = karma[i];
        var player = party.Members[0].Record;
        var companion = party.Members[Virtue].Record;
        byte[] kept = [.. companion];
        player.CopyTo(companion);
        kept.CopyTo(player);
        // What the shorter name leaves of the companion's stays behind its end.
        Encoding.Latin1.GetBytes(name + '\0').CopyTo(player[nameAt..]);
        party.Members[0].Strength = strength;
        party.Members[0].Dexterity = dexterity;
        party.Members[0].Intelligence = intelligence;
        party.Members[0].Sex = sex == 'M' ? male : female;
        files.Write("PARTY.SAV", party.ToFile());
        files.Write("MONSTERS.SAV", new byte[Ultima4Objects.Length]);
        Automap?.Begin("", [Ultima4Session.AutomapOwner(party)]);
    }

    /// <summary>Runs a routine by the name the replay script gives it.</summary>
    internal async Task RunRoutine(string routine)
    {
        switch (routine)
        {
            case "title": await RunTitle(); break;
            case "new-game":
                hasPointer = hasFigures = true;
                drawingRest = FiguresRest;
                await RunNewGame();
                break;
            default: throw new ArgumentException($"Unknown routine '{routine}'.", nameof(routine));
        }
    }
}
