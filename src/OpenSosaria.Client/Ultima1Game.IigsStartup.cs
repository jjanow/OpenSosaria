using OpenSosaria.Data;
using static OpenSosaria.Client.Ultima1Canvas;
using static OpenSosaria.Client.Ultima1PreviewText;

namespace OpenSosaria.Client;

/// <summary>The Vitesse startup plate cycle, shown in place of the DOS attract sequence.</summary>
internal sealed partial class Ultima1Game
{
    private TimeSpan iigsAttractRemainder;
    private long iigsAttractTick;

    /// <summary>Whether the Vitesse plates replace the DOS attract stages.</summary>
    private bool IigsAttract => art.Iigs is not null && surface is null && startup.Stage < Ultima1StartupStage.Menu;

    private Ultima1IigsPlate IigsPlate => Ultima1IigsStartup.PlateAt(iigsAttractTick, view.HasIigsAssociation);

    /// <summary>Advances the plate clock and reports whether another plate is due.</summary>
    private bool AdvanceIigsAttract(TimeSpan elapsed)
    {
        iigsAttractRemainder += elapsed;
        var ticks = iigsAttractRemainder.Ticks / IigsTick.Ticks;
        if (ticks == 0)
            return false;
        iigsAttractRemainder -= TimeSpan.FromTicks(ticks * IigsTick.Ticks);
        var before = IigsPlate;
        iigsAttractTick += ticks;
        return before != IigsPlate;
    }

    /// <summary>A key leaves the Vitesse plates for the character menu at once.</summary>
    private void EndIigsAttract()
    {
        startup.Press(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false));
        // The DOS stages hold the key until their current step ends; Vitesse has no such wait.
        for (var guard = 0; guard < 1000 && startup.Stage < Ultima1StartupStage.Menu; guard++)
            startup.AdvanceTitle(1);
    }

    private void DrawIigsAttract()
    {
        var (title, detail) = IigsPlate switch
        {
            Ultima1IigsPlate.Publisher => (Ui("Publisher"), Ui("Presents")),
            Ultima1IigsPlate.Association => (Ui("Publisher"), Ui("FirstAdventure")),
            Ultima1IigsPlate.Title => (Ui("GameTitle"), Ui("Subtitle")),
            _ => (Ui("GameTitle"), Ui("Credits"))
        };
        var artX = Width - Margin - 640;
        const int titleY = 260;
        view.Text(title, Margin, titleY, title: true);
        view.Text(detail, Margin, titleY + 36, Brass);
        view.Frame(new(artX - 1, 116, 642, 402), Panel);
        view.IigsPlate(IigsPlate, new(artX, 117, 640, 400));
        Add(new(Margin, titleY + 76, 216, 42), Ui("Continue"), () => Send('\r'),
            pad ? controls.PadLabel(StartupAction.Confirm) : Ui("Enter"));
    }
}
