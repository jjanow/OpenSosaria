using System.Globalization;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The Amiga's page about one character, from the layout in the player's program.</summary>
internal static class Ultima3AmigaPageView
{
    private const uint LetterInk = 0x0000FFFF, InUseInk = 0xFF0000FF;
    private const byte White = 15, ButtonColor = 7;
    private const int ValueColumn = 14, NameRow = 1, LevelColumn = 12, LevelRow = 13, StatusColumn = 2, StatusRow = 17;
    private const int PortraitLeft = 48, PortraitTop = 8;
    private const int WeaponColumn = 28, WeaponRow = 8, WeaponCountColumn = 37, ArmourColumn = 14, ArmourRow = 16,
        ArmourCountColumn = 25;
    // The record of a character, as in ROSTER.ULT.
    private const int MarksOffset = 0x0E, StatusOffset = 0x11, RaceOffset = 0x16, ProfessionOffset = 0x17, SexOffset = 0x18,
        HundredsOfExperienceOffset = 0x1F, ArmourOffset = 0x28, WeaponsOffset = 0x30;

    internal static void Draw(Ultima3AmigaScreen screen, Ultima3AmigaArt art, Ultima3Character member)
    {
        var page = art.Page;
        var record = member.ToRecord();
        screen.Clear();
        const int right = Ultima3Screen.Width - 1, bottom = Ultima3Screen.Height - 1;
        foreach (var inset in (ReadOnlySpan<int>)[0, 1, 3])
            Box(inset, inset, right - inset, bottom - inset, White);
        foreach (var label in page.Labels.Append(page.ExitLabel))
            Write(label.Column, label.Row, label.Ink, label.Text);
        Box(page.Exit[0] - 2, page.Exit[1] - 2, page.Exit[2] + 2, page.Exit[3] + 2, ButtonColor);
        Box(page.Exit[0], page.Exit[1], page.Exit[2], page.Exit[3], ButtonColor);
        foreach (var line in page.Lines)
            Box(line[0], line[1], line[2], line[3], White);

        var profession = (char)record[ProfessionOffset];
        screen.DrawFigure(Figure(profession), PortraitLeft, PortraitTop);
        string[] about = [member.Name, Word("sex", SexOffset), Word("race", RaceOffset), Word("profession", ProfessionOffset)];
        for (var index = 0; index < about.Length; index++)
            Write(ValueColumn, NameRow + index, Ultima3AmigaScreen.GoldInk, about[index]);
        foreach (var field in page.Fields)
            // The DOS edition's records keep the low byte of a number first.
            Write(field.Column, field.Row, Ultima3AmigaScreen.GoldInk,
                string.Concat(record.Skip(field.Offset).Take(field.Count).Reverse().Select(Digits)));
        Write(LevelColumn, LevelRow, Ultima3AmigaScreen.GoldInk, Digits(NextInDecimal(record[HundredsOfExperienceOffset])));
        Write(StatusColumn, StatusRow, Ultima3AmigaScreen.GoldInk, Word("status", StatusOffset));

        const int group = Ultima3AmigaArt.PageMarks / 2;
        for (var first = 0; first < Ultima3AmigaArt.PageMarks; first += group)
        {
            var row = page.MarksRow;
            foreach (var mark in page.Marks.AsSpan(first, group))
                if ((record[MarksOffset] >> mark.Bit & 1) != 0)
                    Write(mark.Column, row++, Ultima3AmigaScreen.GoldInk, mark.Text);
        }
        List(ArmourOffset, page.Armour, ArmourColumn, ArmourRow, ArmourCountColumn, own: 1);
        List(WeaponsOffset, page.Weapons, WeaponColumn, WeaponRow, WeaponCountColumn, own: 2);

        void List(int offset, string[] names, int column, int row, int countColumn, byte own)
        {
            // The first place of a list holds the kind in use. Its own kind is one skin or two hands.
            var inUse = record[offset];
            for (var kind = 0; kind < names.Length; kind++)
            {
                if (kind > 0 && record[offset + kind] == 0)
                    continue;
                var ink = kind == inUse ? InUseInk : Ultima3AmigaScreen.GoldInk;
                Write(column, row + kind, LetterInk, $"{(char)('A' + kind)})");
                Write(column + 2, row + kind, ink, names[kind]);
                Write(countColumn, row + kind, ink, Digits(kind == 0 ? own : record[offset + kind]));
            }
        }

        string Word(string kind, int offset) => page.Words.GetValueOrDefault($"{kind}-{(char)record[offset]}", "");

        void Write(int column, int row, uint ink, string value)
        {
            screen.Ink = ink;
            foreach (var character in value)
                screen.Character(column++, row, (byte)character);
            screen.Ink = Ultima3AmigaScreen.GoldInk;
        }

        // Also draws a line, whose sides coincide.
        void Box(int left, int top, int boxRight, int boxBottom, byte color)
        {
            for (var x = Math.Min(left, boxRight); x <= Math.Max(left, boxRight); x++)
            {
                screen.Set(x, top, color);
                screen.Set(x, boxBottom, color);
            }
            for (var y = Math.Min(top, boxBottom); y <= Math.Max(top, boxBottom); y++)
            {
                screen.Set(left, y, color);
                screen.Set(boxRight, y, color);
            }
        }
    }

    /// <summary>The tile that stands for a profession.</summary>
    private static int Figure(char profession) => profession switch
    {
        'F' or 'P' or 'B' => 20,
        'C' or 'D' => 21,
        'W' or 'I' or 'A' => 22,
        'T' => 23,
        'L' => 17,
        // The Amiga forgot the Ranger here, as the DOS edition does in a fight.
        _ => 63
    };

    private static string Digits(byte value) => value.ToString("X2", CultureInfo.InvariantCulture);
    /// <summary>One more in packed decimal, where 99 is followed by 0.</summary>
    private static byte NextInDecimal(byte value)
    {
        var number = ((value >> 4) * 10 + (value & 15) + 1) % 100;
        return (byte)(number / 10 << 4 | number % 10);
    }
}
