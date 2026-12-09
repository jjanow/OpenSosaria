using Microsoft.Xna.Framework;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Animation state of the DOS title panels: the logo dissolve and the castle pennants.</summary>
internal sealed partial class Ultima1Game
{
    private const int DissolveRegisterSteps = 4095;
    private const int PennantTicks = 3;
    private readonly Random pennantRandom = new();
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
            // The original redraws both pennants after every three-tick wait, each with its own random frame.
            var redraws = startup.TitleTicks / PennantTicks;
            if (redraws != pennantRedraws)
            {
                pennantFrames = redraws == 0 ? null : [Frame(), Frame()];
                pennantRedraws = redraws;
                changed = true;
            }
        }
        else
            pennantRedraws = -1;

        var step = DissolveStep();
        changed |= step != drawnDissolveStep;
        drawnDissolveStep = step;
        return changed;

        int Frame() => pennantRandom.Next(Ultima1DosTitle.PennantFrames);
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
