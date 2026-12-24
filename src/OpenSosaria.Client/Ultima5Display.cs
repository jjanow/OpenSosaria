using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The graphics that Ultima V is shown with: the DOS edition's with an EGA, a CGA or a Tandy, or those of the FM Towns.</summary>
internal enum Ultima5PresentationChoice { Automatic, Dos, Cga, Tandy, Towns }

/// <summary>Shows what the session reports with one of the original's display drivers and the player's pictures.</summary>
internal sealed class Ultima5Display : IUltima5Display
{
    private readonly Ultima5DosModule module;
    private readonly bool isCga;
    private readonly byte[] letters, runes, turns;
    private readonly Dictionary<Ultima5PictureFile, Ultima5Picture?[]> pictures = [];

    internal Ultima5Display(Ultima5DosModule module, Ultima5PresentationChoice presentation)
    {
        isCga = presentation == Ultima5PresentationChoice.Cga;
        if (isCga && !module.HasCga)
            throw new InvalidDataException("The module has no CGA graphics. Import the game again, from a folder with its .4 files.");
        this.module = module;
        Adapter = isCga ? Ultima5Adapter.Cga : presentation == Ultima5PresentationChoice.Tandy ? Ultima5Adapter.Tandy : Ultima5Adapter.Ega;
        Screen = NewScreen();
        (letters, runes, turns) = (module.Font(isRunes: false), module.Font(isRunes: true), Ultima5Screen.MendTurns(module.LogoTurns()));
    }

    /// <summary>
    /// The screen as it is when the program starts: black, and with its own tiles, some of which the ending gives other colours.
    /// </summary>
    public void Reset() => Screen = NewScreen();

    private Ultima5Screen NewScreen()
    {
        var tiles = module.Tiles(isCga);
        return Adapter switch
        {
            Ultima5Adapter.Cga => new Ultima5CgaScreen(tiles),
            Ultima5Adapter.Tandy => new Ultima5TandyScreen(tiles),
            _ => new(tiles)
        };
    }

    internal static bool TryRead(ReadOnlySpan<string> options, out Ultima5PresentationChoice presentation)
    {
        presentation = options switch
        {
            ["--dos-presentation"] => Ultima5PresentationChoice.Dos,
            ["--cga-presentation"] => Ultima5PresentationChoice.Cga,
            ["--tandy-presentation"] => Ultima5PresentationChoice.Tandy,
            ["--fmtowns-presentation"] => Ultima5PresentationChoice.Towns,
            _ => Ultima5PresentationChoice.Automatic
        };
        return options.IsEmpty || presentation != Ultima5PresentationChoice.Automatic;
    }

    public Ultima5Adapter Adapter { get; }
    /// <summary>A new one after each <see cref="Reset"/>.</summary>
    internal Ultima5Screen Screen { get; private set; }

    /// <summary>Shows an event at once. What appears dot by dot or burns in is shown step by step by the caller.</summary>
    public void Show(Ultima5Event value)
    {
        Screen.IsInShow = value is Ultima5DrawEvent { IsInShow: true };
        switch (value)
        {
            case Ultima5CharacterEvent character: Screen.Draw(character, character.Font == 0 ? letters : runes); break;
            case Ultima5ViewEvent view: Screen.Draw(view); break;
            case Ultima5DrawEvent { Numbers: var n } drawing:
                switch (drawing.Operation)
                {
                    case Ultima5Drawing.Sprite or Ultima5Drawing.Mirrored:
                        Screen.DrawPicture(Picture(n[0], n[1]), n[3], n[4], drawing.Operation == Ultima5Drawing.Mirrored, isUpsideDown: n[2] != 0);
                        break;
                    case Ultima5Drawing.Picture: Screen.DrawBits(Picture(n[0], n[1]), n[2], n[3]); break;
                    case Ultima5Drawing.Spin: Screen.SpinLine(turns, n[0], n[1]); break;
                    case Ultima5Drawing.Dissolve: Screen.RevealTile(n[0], n[1], n[2], n[3]); break;
                    default: Screen.Draw(drawing); break;
                }
                break;
        }
    }

    public int Width => Ultima5Screen.Width;
    public int Height => Ultima5Screen.Height;
    public void Paint(Span<uint> pixels) => Ultima3Canvas.Paint(Screen.Pixels, Screen.Colours, pixels);
    public void Reveal(int left, int top, int width, int dot) => Screen.Reveal(left, top, width, dot);
    public IEnumerable<int> BurnIn(int file) => Screen.BurnIn(Picture(file, 0));
    public void Advance(double seconds) { }

    private Ultima5Picture Picture(int file, int part) => Picture((Ultima5PictureFile)file, part);

    public Ultima5Picture Picture(Ultima5PictureFile name, int part)
    {
        if (!pictures.TryGetValue(name, out var parts))
            pictures[name] = parts = module.Pictures(FileName(name), isCga && FileName(name).EndsWith(".16", StringComparison.Ordinal));
        return part < parts.Length && parts[part] is { } picture ? picture :
            throw new InvalidDataException($"{FileName(name)} has no picture {part}.");
    }

    private static string FileName(Ultima5PictureFile file) => file switch
    {
        Ultima5PictureFile.Letters => "PROPORT.PCS",
        Ultima5PictureFile.Signature => "BRITISH.BIT",
        Ultima5PictureFile.Title => "TITLE.BIT",
        Ultima5PictureFile.BurntWords => "WD.BIT",
        Ultima5PictureFile.Items => "ITEMS.16",
        >= Ultima5PictureFile.DungeonWalls1 and <= Ultima5PictureFile.DungeonWalls3 => $"DNG{file - Ultima5PictureFile.DungeonWalls1 + 1}.16",
        >= Ultima5PictureFile.Monsters0 and <= Ultima5PictureFile.Monsters7 => $"MON{file - Ultima5PictureFile.Monsters0}.16",
        Ultima5PictureFile.Creation => "CREATE.16",
        Ultima5PictureFile.StoryTitles => "TEXT.16",
        >= Ultima5PictureFile.Story1 and <= Ultima5PictureFile.Story6 => $"STORY{file - Ultima5PictureFile.Story1 + 1}.16",
        Ultima5PictureFile.Ending1 => "END1.16",
        Ultima5PictureFile.Ending2 => "END2.16",
        Ultima5PictureFile.Ultima => "ULTIMA.16",
        Ultima5PictureFile.Acknowledgements => "STARTSC.16",
        Ultima5PictureFile.EndingScreen => "ENDSC.16",
        _ => throw new InvalidDataException($"No picture file has the number {(int)file}.")
    };
}
