namespace OpenSosaria.Core;

/// <summary>A character of Ultima IV comes over (INTRO_94ea). The left window shows them as they were, the right one as they become.</summary>
public sealed partial class Ultima5Session
{
    private const int FormerWindow = 0, ConvertedWindow = 1, QuestionWindow = 2, ValueColumn = 10, LabelColumn = 3;
    private const byte AvatarClass = (byte)'A';
    /// <summary>The letters of the eight professions of Ultima IV, in their order there.</summary>
    private const string Professions = "MBFDTPRS";

    /// <summary>The lines of a character's window: which row each is on (3656).</summary>
    private enum TransferLine { Name = 2, Sex = 5, Class = 6, Experience = 8, Level = 9, Strength = 11, Dexterity = 12, Intelligence = 13 }
    private static readonly TransferLine[] TransferLines = Enum.GetValues<TransferLine>();

    /// <summary>
    /// Whether an Avatar was read (3304). The program never takes it back, so whoever is transferred after one before it ends is an
    /// Avatar too.
    /// </summary>
    private bool transfersAvatar;

    internal async Task TransferCharacter()
    {
        Report(new Ultima5SceneEvent(Ultima5Scene.Title, 3));
        if (State.Location == HoldsShow)
            State.Location = HoldsTiles;
        var held = State.Location;
        LoadNewGame();
        DefineWindow(WholeScreen, 0, 0, LastTextColumn, LastTextRow);
        SelectWindow(WholeScreen);
        Put(ClearWindow);
        PrintAt(12, 4, "transfer-title");
        PrintAt(15, 0, "transfer-insert");
        PrintAt(16, 8, "transfer-drive");
        PrintAt(18, 3, "transfer-abort");
        var old = await ReadUltima4Game();
        if (old is null || !await TakeOver(old))
        {
            State.Location = held;
            return;
        }
        var character = State.Character(0);
        if (transfersAvatar)
            character.Profession = AvatarClass;
        await ShowFound(character);
        await Convert(character);
        SaveNewGame();
        State.Location = held;
    }

    /// <summary>
    /// Asks for the disk drive until it holds Ultima IV's saved game. The first question can be broken off. When the file is not
    /// there the program asks for the disk again; ours can be broken off there too.
    /// </summary>
    private async Task<Ultima4Party?> ReadUltima4Game()
    {
        while (true)
        {
            byte key;
            do
            {
                key = UpperCased(await ReadKey(Ultima5Input.Choice, "ABCDE" + EscapeKey, cursor: !HasTownsLayout));
                if (key == Ultima5Keys.Escape)
                    return null;
            }
            while (key is < (byte)'A' or > (byte)'E');
            try
            {
                var file = files.Read("PARTY.SAV");
                return new(file.Length >= Ultima4Party.Length ? file.AsSpan(0, Ultima4Party.Length) : [.. file, .. new byte[Ultima4Party.Length - file.Length]]);
            }
            catch (FileNotFoundException)
            {
                PrintText("disk-insert");
                Put((byte)'I');
                PrintText("disk-four");
                PrintText("disk-player");
                PrintText("disk-disk");
                PrintText("disk-drive");
            }
        }
    }

    /// <summary>Takes the first member of Ultima IV's party, if what the file says of them makes sense (INTRO_91d6).</summary>
    private async Task<bool> TakeOver(Ultima4Party party)
    {
        const int mostOfAttribute = 70, mostPoints = 9999;
        var from = party.Members[0];
        var name = from.Record.Slice(20, NameLimit).ToArray();
        // A name of eight letters or more has no end mark within what is copied.
        if (from.Strength > mostOfAttribute || from.Dexterity > mostOfAttribute || from.Intelligence > mostOfAttribute || from.Experience > mostPoints ||
            from.HitPoints > mostPoints || from.MaximumHitPoints > mostPoints || from.Record[37] >= Professions.Length ||
            Array.Exists(name, letter => letter is > 0 and < (byte)' '))
        {
            Put(ClearWindow);
            if (HasTownsLayout)
            {
                // Its lines are filled up with spaces instead of being centred, and two of them do not fit (71d0).
                MoveCursor(5, 0);
                Print(text["transfer-bad"].Replace("  ", "   ", StringComparison.Ordinal));
                PrintAt(Current.Row, 14, "transfer-stop");
                PrintAt(Current.Row, 11, "transfer-return");
            }
            else
            {
                Put(CentreOn);
                MoveCursor(5, 0);
                PrintText("transfer-bad");
                PrintText("transfer-stop");
                PrintText("transfer-return");
                Put(CentreOff);
            }
            await ReadKey();
            return false;
        }
        var to = State.Character(0);
        var end = Array.IndexOf(name, (byte)0);
        name.AsSpan(0, end < 0 ? NameLimit : end).CopyTo(to.Record);
        to.Record[end < 0 ? NameLimit : end] = 0;
        to.Sex = from.Sex == Male ? Male : Female;
        to.Profession = (byte)Professions[(byte)from.Profession];
        to.Status = Ultima5Character.Good;
        (to.Strength, to.Dexterity, to.Intelligence, to.MagicPoints) =
            ((byte)from.Strength, (byte)from.Dexterity, (byte)from.Intelligence, (byte)from.MagicPoints);
        (to.HitPoints, to.MaximumHitPoints, to.Experience) = ((short)from.HitPoints, (short)from.MaximumHitPoints, from.Experience);
        to.Level = (byte)(from.MaximumHitPoints / 100);
        // Every virtue at 0 is how Ultima IV marks that it is complete.
        var isAvatar = true;
        for (var i = 0; i < Ultima4Party.Virtues; i++)
            isAvatar &= party.Karma[i] == 0;
        transfersAvatar = isAvatar || rules.PlaysAsProgram && transfersAvatar;
        return true;
    }

    /// <summary>Who was found on the disk.</summary>
    private async Task ShowFound(Ultima5Character character)
    {
        Put(ClearWindow);
        const int foundColumn = 17;
        PrintBeside(11, foundColumn, text["transfer-found"]);
        PrintBeside(12, foundColumn, character.Name);
        PrintAt(13, HasTownsLayout ? 10 : 12, "transfer-level");
        PrintNumber(character.Level, 1);
        PrintText(character.Sex == Male ? "transfer-is-male" : "transfer-is-female");
        PrintProfession(character);
        PrintAttribute(15, "transfer-str", character.Strength);
        PrintAttribute(16, "transfer-dex", character.Dexterity);
        PrintAttribute(17, "transfer-int", character.Intelligence);
        MoveCursor(20, 10);
        Print(character.Name);
        PrintText("transfer-is");
        PrintText(transfersAvatar ? "transfer-an-avatar" : "transfer-not-avatar");
        await ReadKey(cursor: !HasTownsLayout);
        Put(ClearWindow);

        void PrintAttribute(int row, string name, int value)
        {
            MoveCursor(row, foundColumn);
            // One space less stands before the value here.
            Print(HasTownsLayout ? text[name].TrimEnd() + " " : text[name]);
            PrintNumber(value, 1);
        }
    }

    /// <summary>The conversion, one line after another.</summary>
    private async Task Convert(Ultima5Character character)
    {
        DrawTransferWindows();
        foreach (var line in TransferLines)
            foreach (var window in (int[])[FormerWindow, ConvertedWindow])
            {
                SelectWindow(window);
                MoveCursor((int)line, LabelColumn);
                Print(text["transfer-line", Array.IndexOf(TransferLines, line)]);
            }

        SelectWindow(FormerWindow);
        PrintBeside(3, LabelColumn + 4, character.Name);
        MoveCursor((int)TransferLine.Sex, ValueColumn);
        PrintSex(character);
        MoveCursor((int)TransferLine.Class, ValueColumn);
        PrintClass(character);
        ShowValue(TransferLine.Experience, (short)character.Experience);
        ShowValue(TransferLine.Level, character.Level);
        ShowValue(TransferLine.Strength, character.Strength);
        ShowValue(TransferLine.Dexterity, character.Dexterity);
        ShowValue(TransferLine.Intelligence, character.Intelligence);
        PrintKind();
        // This window goes on writing turned over until its next line is marked.
        Put(Invert);
        MarkLine(TransferLine.Name, false);
        SelectWindow(ConvertedWindow);
        MarkLine(TransferLine.Name, true);

        ClearQuestion();
        PrintAt(0, 10, "transfer-keep-name");
        var keepsName = await ReadYesOrNo();
        Put(ClearWindow);
        if (!keepsName)
            do
            {
                PrintAt(0, 1, "transfer-new-name");
                await ReadStillLine(NameLimit, character.NameField);
            }
            while (character.Name.Length == 0);
        SelectWindow(ConvertedWindow);
        PrintBeside(3, LabelColumn + 4, character.Name);
        MarkLine(TransferLine.Name, false);
        MarkLine(TransferLine.Sex, true);
        SelectWindow(FormerWindow);
        Put(Invert);
        MarkLine(TransferLine.Name, false);
        MarkLine(TransferLine.Sex, true);

        ClearQuestion();
        Put(CentreOn);
        PrintText("transfer-keep-sex");
        Put(CentreOff);
        var keepsSex = await ReadYesOrNo();
        SelectWindow(ConvertedWindow);
        MoveCursor((int)TransferLine.Sex, ValueColumn);
        character.Sex = keepsSex == (character.Sex == Male) ? Male : Female;
        PrintSex(character);
        MarkLine(TransferLine.Sex, false);
        MarkLine(TransferLine.Class, true);
        MoveCursor((int)TransferLine.Class, ValueColumn);
        PrintClass(character);
        SelectWindow(FormerWindow);
        MarkLine(TransferLine.Sex, false);
        MarkLine(TransferLine.Class, true);
        ClearQuestion();
        PrintAt(0, 2, transfersAvatar ? "transfer-class-avatar" : "transfer-class-kept");
        await ReadKey();

        PassLine(TransferLine.Class, TransferLine.Experience);
        var experience = (short)character.Experience / 10;
        character.Experience = (ushort)experience;
        ShowValue(TransferLine.Experience, experience);
        await Tell("transfer-experience-done");

        PassLine(TransferLine.Experience, TransferLine.Level);
        character.Level = 1;
        for (var rest = experience / 100; rest > 0; rest >>= 1)
            character.Level++;
        character.HitPoints = character.MaximumHitPoints = (short)(character.Level * 30);
        ShowValue(TransferLine.Level, character.Level);
        await Tell("transfer-level-done");

        PassLine(TransferLine.Level, TransferLine.Strength);
        var before = character.Strength;
        character.Strength = Math.Max(ConvertAttribute(before), LeastStrength);
        await TellAttribute(TransferLine.Strength, "transfer-strength", before, character.Strength);
        PassLine(TransferLine.Strength, TransferLine.Dexterity);
        before = character.Dexterity;
        character.Dexterity = ConvertAttribute(before);
        await TellAttribute(TransferLine.Dexterity, "transfer-dexterity", before, character.Dexterity);
        PassLine(TransferLine.Dexterity, TransferLine.Intelligence);
        before = character.Intelligence;
        character.Intelligence = character.MagicPoints = ConvertAttribute(before);
        await TellAttribute(TransferLine.Intelligence, "transfer-intelligence", before, character.Intelligence);

        SelectWindow(FormerWindow);
        MarkLine(TransferLine.Intelligence, false);
        SelectWindow(ConvertedWindow);
        MarkLine(TransferLine.Intelligence, false);
        PrintKind();
        SelectWindow(QuestionWindow);
        DefineWindow(QuestionWindow, 2, 21, 37, 22);
        Put(ClearWindow);
        PrintText("transfer-saving");

        void PrintKind() => PrintBeside(15, transfersAvatar ? 9 : 5, text[transfersAvatar ? "transfer-avatar" : "transfer-non-avatar"]);
    }

    /// <summary>An attribute of up to 50 in Ultima IV on Ultima V's scale of up to 30 (INTRO_94aa).</summary>
    private static byte ConvertAttribute(byte value) => (byte)(value switch
    {
        < 10 => value,
        < 30 => (value - 9) / 2 + 10,
        _ => (value - 30) / 4 + 20
    });

    private void PassLine(TransferLine from, TransferLine to)
    {
        foreach (var window in (int[])[FormerWindow, ConvertedWindow])
        {
            SelectWindow(window);
            MarkLine(from, false);
            MarkLine(to, true);
        }
    }

    /// <summary>The label of a line, turned over while the line is worked on.</summary>
    private void MarkLine(TransferLine line, bool isMarked)
    {
        var label = text["transfer-line", Array.IndexOf(TransferLines, line)];
        var name = label.TrimStart();
        MoveCursor((int)line, LabelColumn + label.Length - name.Length);
        if (isMarked)
            Put(Invert);
        Print(name);
        if (isMarked)
            Put(Invert);
    }

    private void ShowValue(TransferLine line, int value)
    {
        MoveCursor((int)line, ValueColumn);
        PrintNumber(value, 1);
    }

    private void PrintAt(int row, int column, string name)
    {
        MoveCursor(row, column);
        PrintText(name);
    }

    /// <summary>A line in the middle of its window, or in the FM Towns layout from a column on.</summary>
    private void PrintBeside(int row, int townsColumn, string value)
    {
        if (HasTownsLayout)
        {
            MoveCursor(row, townsColumn);
            Print(value);
            return;
        }
        MoveCursor(row, 0);
        Put(CentreOn);
        Print(value);
        Put(CentreOff);
    }

    private void ClearQuestion()
    {
        SelectWindow(QuestionWindow);
        Put(ClearWindow);
    }

    private async Task Tell(string name)
    {
        ClearQuestion();
        PrintBeside(0, 0, text[name]);
        await ReadKey();
    }

    private async Task TellAttribute(TransferLine line, string name, int before, int now)
    {
        ShowValue(line, now);
        ClearQuestion();
        PrintAt(0, 1, name);
        PrintNumber(before, 1);
        PrintText("transfer-of-fifty");
        PrintNumber(now, 1);
        PrintText("transfer-of-thirty");
        await ReadKey();
    }

    private async Task<bool> ReadYesOrNo()
    {
        while (true)
            switch (UpperCased(await ReadKey(Ultima5Input.YesNo, "YN")))
            {
                case (byte)'Y': return true;
                case (byte)'N': return false;
            }
    }

    private void PrintSex(Ultima5Character character) => PrintText(character.Sex == Male ? "transfer-male" : "transfer-female");

    private void PrintClass(Ultima5Character character)
    {
        if (transfersAvatar)
            PrintText("transfer-avatar");
        else
            PrintProfession(character);
    }

    /// <summary>The name of a profession of Ultima IV (INTRO_9438). An Avatar has none.</summary>
    private void PrintProfession(Ultima5Character character)
    {
        var index = Professions.IndexOf((char)character.Profession);
        if (index >= 0)
            Print(text["profession", index]);
    }

    /// <summary>Two windows for the character and one for the questions (INTRO_a1e4).</summary>
    private void DrawTransferWindows()
    {
        DrawTextFrame(19, 3);
        SetColour(White);
        Line(7, 159, 312, 159);
        LineTo(312, 184);
        LineTo(7, 184);
        LineTo(7, 159);
        Current.Colour = White;
        DefineWindow(FormerWindow, 0, 0, 19, 18);
        DefineWindow(ConvertedWindow, 21, 0, 39, 18);
        DefineWindow(QuestionWindow, 3, 21, 37, 21);
        SelectWindow(FormerWindow);
        DrawCharacterWindow(0);
        SelectWindow(ConvertedWindow);
        DrawCharacterWindow(168);
        MoveCursor(0, 12);
        Put((byte)' ');
    }

    /// <summary>The frame of one window with the game's name in it (INTRO_a0e6).</summary>
    private void DrawCharacterWindow(int left)
    {
        SetColour(Blue);
        Fill(left, 0, left + 6, 143);
        Fill(left + 143, 0, left + 151, 137);
        Fill(left + 7, 137, left + 150, 143);
        Current.Colour = Blue;
        MoveCursor(0, 0);
        PrintText("transfer-frame-left");
        OpenTitle();
        Current.Colour = White;
        PrintText("transfer-frame-title");
        Current.Colour = Blue;
        CloseTitle();
        PrintText("transfer-frame-right");
        Put(TopRightCorner);
        MoveCursor(17, 0);
        Put(BottomLeftCorner);
        MoveCursor(17, 18);
        Put(BottomRightCorner);
        SetColour(White);
        Line(left + 24, 7, left + 7, 7);
        LineTo(left + 7, 136);
        LineTo(left + 143, 136);
        LineTo(left + 143, 7);
        LineTo(left + 128, 7);
        Current.Colour = White;
    }
}
