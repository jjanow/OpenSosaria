using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// How an edition of Ultima V shows what the session reports. The rules and their pace stay those of the DOS edition, and so do
/// the co-ordinates, which are of a screen of 320 by 200; what a picture looks like belongs to the display.
/// </summary>
internal interface IUltima5Display
{
    int Width { get; }
    int Height { get; }
    /// <summary>
    /// Writes the shown screen, a colour a pixel with red in its lowest byte. An edition can show more colours at once than fit a
    /// palette.
    /// </summary>
    void Paint(Span<uint> pixels);

    /// <summary>The adapter of the DOS edition that the session plays for and whose pace it has.</summary>
    Ultima5Adapter Adapter { get; }
    /// <summary>The edition whose places the texts have where the editions differ.</summary>
    Ultima5Layout Layout => Ultima5Layout.Dos;
    /// <summary>A picture's part as that adapter draws it, for the pace.</summary>
    Ultima5Picture Picture(Ultima5PictureFile name, int part);

    /// <summary>The screen as it is when the program starts.</summary>
    void Reset();
    /// <summary>Shows an event at once. What appears dot by dot or burns in is shown step by step by the caller.</summary>
    void Show(Ultima5Event value);
    /// <summary>One dot of the hidden page's area appears.</summary>
    void Reveal(int left, int top, int width, int dot);
    /// <summary>Burns words into the hidden page's flames, a picture of them at a time: how likely each crackles, out of 512.</summary>
    IEnumerable<int> BurnIn(int file);
    /// <summary>
    /// Whether this edition has nothing for something that the DOS edition draws or waits for, so that it takes no time. It is given to
    /// <see cref="Show"/> all the same.
    /// </summary>
    bool LeavesOut(Ultima5Event value) => false;
    /// <summary>
    /// The pace of an edition whose program neither pauses nor waits for the speaker, or null where it does. It holds only with sounds of its own;
    /// without them the speaker is heard and keeps its time.
    /// </summary>
    Ultima5DrawnPace? DrawnPace => null;
    /// <summary>Takes a key for itself, to show the next of several pages where the DOS edition has one.</summary>
    bool TakesKey() => false;
    /// <summary>The rows of its own above those of the DOS edition's screen.</summary>
    int RowsAbove => 0;
    /// <summary>Time passes for what moves by itself.</summary>
    void Advance(double seconds);
}

/// <summary>How long what the player watches lasts where the program does not pause and only its drawing takes time, in seconds.</summary>
/// <param name="View">From one view to the next when a number of them is watched.</param>
/// <param name="TurnedOver">From turning the view over to what follows.</param>
/// <param name="Falls">The sound of a river's falls, for whose end the program waits.</param>
/// <param name="Arrival">Until a figure or a gate that comes pair by pair is whole. The game stands still meanwhile.</param>
internal sealed record Ultima5DrawnPace(double View, double TurnedOver, double Arrival, double Falls);
