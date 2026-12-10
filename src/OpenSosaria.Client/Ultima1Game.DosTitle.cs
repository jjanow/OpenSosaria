using Microsoft.Xna.Framework;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Animation state of the DOS title panels: the logo dissolve and the castle pennants.</summary>
internal sealed partial class Ultima1Game
{
    private const int DissolveRegisterSteps = 4095;
    private const int PennantTicks = 3;
    private const int PennantIntervals = 100;
    // ULTIMA.EXE starts its generator at 0 and rolls it only for the pennants, left then right in each interval.
    private readonly Ultima1DosPresentationRandom pennantRandom = new(0);
    private int[]? pennantFrames;
    private int pennantRedraws = -1;
    private int drawnDissolveStep = -1;

    private Ultima1DosTitle? DosTitle => art.Iigs is null ? art.Title : null;

    /// <summary>Advances the dissolve and pennants; returns whether the panel needs a redraw.</summary>
    private bool AdvanceDosTitle()
    {
        if (DosTitle is null)
            return false;
        var changed = false;
        if (startup.Stage == Ultima1StartupStage.Castle)
        {
            // The original redraws both pennants after every three-tick wait, each with its own roll, so every
            // interval since the last redraw spends two rolls even when the Client skips past it.
            var redraws = startup.TitleTicks / PennantTicks;
            if (redraws != pennantRedraws)
            {
                for (var interval = Math.Max(pennantRedraws, 0); interval < redraws; interval++)
                    pennantFrames = [Frame(), Frame()];
                if (redraws == 0)
                    pennantFrames = null;
                pennantRedraws = redraws;
                changed = true;
            }
        }
        else
        {
            // The castle's last interval ends with the panel, so its rolls are spent before the logo returns.
            if (pennantRedraws >= 0 && startup.Stage == Ultima1StartupStage.Copyright)
                for (var interval = pennantRedraws; interval < PennantIntervals; interval++)
                {
                    Frame();
                    Frame();
                }
            pennantRedraws = -1;
        }

        var step = DissolveStep();
        changed |= step != drawnDissolveStep;
        drawnDissolveStep = step;
        return changed;

        int Frame() => pennantRandom.PennantFrame();
    }

    private int DissolveStep()
    {
        if (!startup.DissolvingLogo)
            return DissolveRegisterSteps;
        var ticks = startup.TitleTicks + clockRemainder.Ticks / (double)DosTick.Ticks;
        return (int)(DissolveRegisterSteps * Math.Min(1, ticks / Ultima1Startup.LogoDissolveTicks));
    }

    private void DrawDosTitle(Ultima1DosTitle title, Rectangle bounds) =>
        view.DosTitle(art, title, startup.Stage, DissolveStep(), startup.ShowsPublisherCaption,
            startup.Stage == Ultima1StartupStage.Castle ? pennantFrames : null, bounds);
}
