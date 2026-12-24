namespace OpenSosaria.Core;

/// <summary>The story of the introduction, and text in the book's hand (INTRO_830e, FONT_e1e0).</summary>
public sealed partial class Ultima5Session
{
    /// <summary>
    /// Where text in the book's hand goes: edges that depend on the row, the pen, and the width of a space (5146 to 5158).
    /// </summary>
    private struct Book
    {
        public int Left, InnerLeft, Right, InnerRight, InnerTop, InnerBottom, X, Y, Space;
        public readonly bool IsInner => InnerTop < Y && Y < InnerBottom;
        public readonly (int Left, int Right) Edges => IsInner ? (InnerLeft, InnerRight) : (Left, Right);
    }

    private const int WideSpace = 5;
    private Book book = new() { Right = 320, InnerRight = 320, InnerTop = 200, InnerBottom = 200, Space = WideSpace };

    /// <summary>
    /// Writes text in letters of their own widths, with both edges straight. An underscore marks where a word may be parted,
    /// and a brace indents. What passes the bottom is left out.
    /// </summary>
    private void WriteInBook(string value)
    {
        const char mayPart = '_', indent = '{';
        const int indentWidth = 15, lineHeight = 9, lowest = 0xC0;
        var widths = rules.LetterWidths.ToArray();
        SelectPage(1);
        var (left, right) = book.Edges;
        int width = right - left, used = book.X - left;
        for (var start = 0; At(start) != '\0';)
        {
            // As many letters as fit, then back to the last place where the line can end.
            var (end, spaces) = (start, 0);
            for (; At(end) is not ('\0' or '\n') && used < width; end++)
                if (At(end) <= ' ')
                    (used, spaces) = (used + book.Space, spaces + 1);
                else if (At(end) == indent)
                    used += indentWidth;
                else if (At(end) != mayPart)
                    used += WidthOf(At(end));
            while (!(At(end) == '\0' && used < width || At(end) == '\n' || --end <= start))
            {
                if (At(end) == ' ')
                {
                    (used, spaces) = (used - book.Space, spaces - 1);
                    break;
                }
                if (At(end) == mayPart && used + WidthOf('-') < width)
                {
                    used += WidthOf('-');
                    break;
                }
                if (At(end) is not (mayPart or indent))
                    used -= WidthOf(At(end));
            }
            var slack = width - used;
            var isStraight = At(end) is not ('\0' or '\n');
            for (; start < end; start++)
                if (At(start) <= ' ')
                {
                    book.X += book.Space;
                    if (spaces == 0 || !isStraight)
                        continue;
                    book.X += slack / spaces;
                    slack -= slack / spaces--;
                }
                else if (At(start) == indent)
                    book.X += indentWidth;
                else if (At(start) != mayPart)
                {
                    WriteLetter(At(start));
                    book.X += WidthOf(At(start));
                }
            start = end;
            if (At(end) == '\0')
                continue;
            if (At(end) == mayPart)
                WriteLetter('-');
            used = 0;
            book.Y += lineHeight;
            (left, right) = book.Edges;
            (book.X, width) = (left, right - left);
            start = end + 1;
        }
        SelectPage(0);

        char At(int index) => index < value.Length ? value[index] : '\0';
        int WidthOf(char letter) => letter < widths.Length ? widths[letter] + 1 : 1;
        void WriteLetter(char letter)
        {
            if (book.Y < lowest)
                DrawPicture(Ultima5PictureFile.Letters, letter - ' ', book.X, book.Y);
        }
    }

    /// <summary>A text of a file from a place to its end mark.</summary>
    private string ReadBookText(string file, int offset)
    {
        var rest = files.Read(file).AsSpan(offset);
        var end = rest.IndexOf((byte)0);
        return System.Text.Encoding.Latin1.GetString(end < 0 ? rest : rest[..end]);
    }

    /// <summary>The pages of the story, each until a key (INTRO_830e).</summary>
    internal async Task TellStory()
    {
        const int pages = 21, chapter = 1, burning = 2, door = 3, secondPicture = 4;
        State.Location = HoldsPictures;
        WriteInBook("");
        ClearPage(1);
        ClearPage(0);
        MoveCursor(10, 0);
        PlayMusic(Ultima5Music.Introduction);
        for (var number = 0; number < pages; number++)
        {
            var page = rules.StoryPage(number);
            var picture = Ultima5PictureFile.Story1 + page.File;
            Report(new Ultima5SceneEvent(Ultima5Scene.Introduction, number));
            ClearPage(1);
            if (page.Kind == chapter)
                DrawChapterTitle(number);
            DrawSprite(picture, page.Part, page.X, page.Y);
            if (page.Kind >= secondPicture)
                DrawSprite(picture, page.Kind * 2 - 5, page.X, page.Y + 0x37);
            OpenBook(page);
            if (page.Kind == door)
            {
                DrawSprite(picture, 3, 0x60, 0x27);
                WriteInBook(text["story-door"]);
                (book.X, book.Y) = (page.PenX, 0xB4);
                WriteInBook(text["story-step"]);
            }
            else
                WriteInBook(ReadBookText("STORY.DAT", page.Offset));
            if (number != 0)
                await ReadAnyKey();
            CopyPage(1, 0);
            if (page.Kind == burning)
            {
                SelectPage(1);
                DrawSprite(picture, 2, 0x28, 0x56);
                DissolveArea(0x28, 0x56, 0x4B, 0x78);
            }
        }
        await ReadAnyKey();
        ClearPage(1);
        SelectPage(0);
        PlayMusic(Ultima5Music.Silence);
    }

    private void OpenBook(Ultima5StoryPage page) => book = new()
    {
        Left = page.Left, InnerLeft = page.InnerLeft, Right = page.Right, InnerRight = page.InnerRight,
        InnerTop = page.Top, InnerBottom = page.Bottom, X = page.PenX, Y = page.PenY, Space = book.Space
    };

    /// <summary>The words over the first page of each of the three chapters.</summary>
    private void DrawChapterTitle(int page)
    {
        const Ultima5PictureFile titles = Ultima5PictureFile.StoryTitles;
        var (chapter, x, y, nameX, nameY) = page switch
        {
            0 => (1, 0xE0, 0x1E, 0xA8, 0x3A),
            7 => (2, 0xE8, 0x1A, 0xC8, 0x36),
            14 => (3, 0xB8, 0, 0xF8, 0),
            _ => default
        };
        if (chapter == 0)
            return;
        DrawSprite(titles, 0, x, y);
        DrawSprite(titles, chapter, nameX, nameY);
    }
}
