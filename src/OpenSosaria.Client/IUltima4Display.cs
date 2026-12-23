using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// How an edition of Ultima IV shows what the title and the game report. The rules and their pace stay those of the DOS
/// edition; what a picture looks like, and how it moves by itself, belongs to the display.
/// </summary>
internal interface IUltima4Display
{
    /// <summary>The screen of 320 by 200, a colour a pixel.</summary>
    ReadOnlySpan<byte> Pixels { get; }
    IReadOnlyList<(byte Red, byte Green, byte Blue)> Palette { get; }
    /// <summary>The first row of the view, which starts in the same column everywhere.</summary>
    int ViewTop { get; }
    /// <summary>The cell of the view where the character stood whose turn was marked last.</summary>
    (int Row, int Column)? Marked { get; }
    /// <summary>For each byte of the title's last dissolve, whether it switched the speaker, or was empty.</summary>
    IReadOnlyList<bool> Hiss { get; }
    /// <summary>Microseconds for each of those bytes.</summary>
    double DissolveUnitTime => 24;

    void Clear();
    void BeginTitle();
    void BeginGame();
    void Show(Ultima4Event value);
    void ShowInTitle(Ultima4Event value);
    /// <summary>A turn of the DOS edition's loop that waits for a key.</summary>
    void Blink();
    /// <summary>Time passes for what moves by itself.</summary>
    void Advance(double seconds);

    /// <summary>The steps of a blow that shakes the view, from 0, and the seconds each stands.</summary>
    int ShakeSteps { get; }
    double ShakeStepTime(int step);
    /// <summary>The seconds before the first step, in which nothing moves.</summary>
    double ShakePreparation => 0;
    /// <summary>The seconds that a redraw of the view holds the game up: those of the DOS edition, whose rules and turns are played.</summary>
    double ViewTime => 0.0375;
    void Shake(int step);
    /// <summary>The steps in which the last picture appears, from 1, and the seconds each stands.</summary>
    int RevealSteps { get; }
    double RevealStepTime(int step);
    double RevealPreparation => 0;
    void Reveal(string picture, int step);
}

/// <summary>The DOS edition with the adapter of its screen. See docs/re/ultima4/screen.md.</summary>
internal sealed class Ultima4DosDisplay(Ultima4Screen screen, Ultima4DosModule module, Func<byte> random) : IUltima4Display
{
    private const string StartPicture = "START";
    /// <summary>Four times up and down, 173 rows each.</summary>
    private const int Shakes = 4;
    private readonly Ultima4Painter painter = new(screen, module, random);
    private Ultima4TitleView title = new(screen, module, random);

    public ReadOnlySpan<byte> Pixels => screen.Pixels;
    public IReadOnlyList<(byte Red, byte Green, byte Blue)> Palette => screen.Colours;
    public int ViewTop => Ultima4Screen.ViewTop;
    public (int Row, int Column)? Marked => painter.Marked;
    public IReadOnlyList<bool> Hiss => title.Hiss;

    public void Clear() => screen.Clear();
    public void BeginTitle() => title = new(screen, module, random);
    public void BeginGame() => screen.AddPicture(painter.Picture(StartPicture));
    public void Show(Ultima4Event value) => painter.Show(value);
    public void ShowInTitle(Ultima4Event value) => title.Show(value);
    public void Blink() => painter.Blink();
    public void Advance(double seconds) { }

    public int ShakeSteps => 2 * Shakes;
    public double ShakeStepTime(int step) => Ultima4Host.ShakeRows * screen.ShakeRowTime;
    public double ViewTime => screen.ViewTime;
    public void Shake(int step) => screen.Shake(isDown: step % 2 != 0);
    public int RevealSteps => screen.RevealSteps;
    public double RevealStepTime(int step) => screen.RevealTime;
    public double DissolveUnitTime => 18.3 * screen.DissolveWidth / Ultima4Screen.CellSize;
    public void Reveal(string picture, int step) => screen.Reveal(painter.Picture(picture), step);
}
