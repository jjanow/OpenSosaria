using System.Buffers.Binary;

namespace OpenSosaria.Data;

/// <summary>
/// A picture as the machine's memory holds it: of 16 colours, two pixels a byte with the left one in the low half, or of 32,768, a word
/// a pixel with green in its high five bits, then red, then blue.
/// </summary>
public sealed record Ultima5TownsPicture(int Width, int Height, bool IsDirect, byte[] Content)
{
    public int Colour(int x, int y)
    {
        var place = y * Width + x;
        return IsDirect ? BinaryPrimitives.ReadUInt16LittleEndian(Content.AsSpan(place * 2)) : Content[place / 2] >> (place % 2 * 4) & 15;
    }

    internal void Validate(string name)
    {
        if (Width is <= 0 or > 640 || Height is <= 0 or > 480 || Width % 2 != 0 || Content.Length != (IsDirect ? Width * Height * 2 : Width * Height / 2))
            throw new InvalidDataException($"Invalid Ultima V FM Towns picture '{name}'.");
    }
}

/// <summary>What is drawn all the time, and the texts of the pages that this edition words or parts in its own way.</summary>
/// <param name="Tiles">512 tiles of 32 by 32 pixels in the DOS edition's order, two pixels a byte.</param>
/// <param name="Letters">Characters of 16 by 16 pixels with colours of their own, two pixels a byte. After the 128 come the cursor's.</param>
/// <param name="Runes">128 characters in the same form.</param>
/// <param name="SmallLetters">128 characters of 8 by 8, a bit a pixel.</param>
/// <param name="Sheets">The parts of the pictures of dungeons, their things and creatures, by the DOS edition's file names.</param>
/// <param name="Acknowledgements">The pages, as they are printed one after another.</param>
/// <param name="NamePrompt">The question for the name of a new character.</param>
/// <param name="Questions">The questions between two virtues, seven lines each, by seven times the first virtue and the second.</param>
/// <param name="CreationText">The script of the creation of a character.</param>
/// <param name="StoryText">The lines of the introduction: 28 to a page, each with the column that it starts in.</param>
/// <param name="EndingPages">The text of each page of the ending, parted for lines of forty characters.</param>
public sealed record Ultima5TownsArt(byte[] Tiles, byte[] Letters, byte[] Runes, byte[] SmallLetters, Dictionary<string, Ultima5Picture?[]> Sheets,
    string[] Acknowledgements, string NamePrompt, Dictionary<int, string[]> Questions, string[] CreationText, string[] StoryText, string[] EndingPages)
{
    public const int TileSize = 32, TileCount = 512, TileBytes = TileSize * TileSize / 2, LetterSize = 16, LetterBytes = LetterSize * LetterSize / 2,
        LetterCount = 134, RuneCount = 128, SmallLetterSize = 8, StoryPages = 21, StoryLines = 28, QuestionCount = 28, QuestionLines = 7, Virtues = 8;

    /// <summary>The pictures that are resources of their own: those of the title, the story, the creation and the ending.</summary>
    public static IReadOnlyList<string> PictureNames { get; } = ["ULT5_MEN", "FIRE1", "FIRE2", "FIRE3", "FIRE4", "A", "PRODUCTI", "ENDSC", "SUMMONIN", "ARRIVAL", "STORY", "DREAM",
        "U5_26", "U5_27", "U5_28", "U5_29", "U5_30", "U5_31", "U5_32", "U5_33", "U5_34", "U5_35", "U5_64",
        .. StoryPictures, "U5_59", "U5_60", "U5_61", "U5_62", "U5_63"];
    public static IReadOnlyList<string> StoryPictures => ["U5_36", "U5_37", "U5_38", "U5_39", "U5_40", "U5_405", "U5_41", "U5_42", "U5_43", "U5_44", "U5_45", "U5_48", "U5_51",
        "U5_54", "U5_55", "U5_56", "U5_57", "U5_58", "U5_582", "U5_583", "U5_584"];
    public static IReadOnlyList<string> EndingPictures { get; } = ["U5_40", "U5_59", "U5_60", "U5_61", "U5_62", "U5_63"];
    /// <summary>The pictures of the virtues in their order.</summary>
    public static IReadOnlyList<string> VirtuePictures { get; } = ["U5_30", "U5_31", "U5_28", "U5_34", "U5_32", "U5_35", "U5_33", "U5_29"];
    public static IReadOnlyList<string> SheetNames { get; } = ["DNG1.16", "DNG2.16", "DNG3.16", "ITEMS.16", "MON0.16", "MON1.16", "MON2.16", "MON3.16", "MON4.16",
        "MON5.16", "MON6.16", "MON7.16"];

    internal void Validate()
    {
        if (Tiles.Length != TileCount * TileBytes || Letters.Length != LetterCount * LetterBytes || Runes.Length != RuneCount * LetterBytes ||
            SmallLetters.Length != RuneCount * SmallLetterSize || Acknowledgements.Length == 0 || Questions.Count != QuestionCount ||
            Questions.Values.Any(lines => lines.Length != QuestionLines) || StoryText.Length != StoryPages * StoryLines || EndingPages.Length != EndingPictures.Count ||
            SheetNames.Any(name => !Sheets.TryGetValue(name, out var parts) || parts.Any(part => part is not null &&
                (part.Width <= 0 || part.Height <= 0 || part.Pixels.Length != part.Width * part.Height || part.Mask is { } mask && mask.Length != part.Pixels.Length))))
            throw new InvalidDataException("Invalid Ultima V FM Towns artwork.");
    }
}
