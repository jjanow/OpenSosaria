namespace OpenSosaria.Client;

internal sealed partial class Ultima1SurfaceClient
{
    /// <summary>Keyboard polls since the last command, which drive the DOS outdoor animation.</summary>
    internal int AnimationPolls { get; private set; }

    /// <summary>Rows the DOS water tile has scrolled: one per outdoor poll and one per outdoor command.</summary>
    internal long WaterScrolls { get; private set; }

    private void AdvanceAnimation()
    {
        AnimationPolls = 0;
        if (session.AreaEntry is null)
            WaterScrolls++;
    }
}
