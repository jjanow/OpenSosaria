using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>The game itself, played by <see cref="Ultima3Journey"/>.</summary>
internal sealed partial class Ultima3Game
{
    private Ultima3Journey? journey;
    private Ultima3Session? session => journey?.Session;

    private void BeginJourney()
    {
        page = Page.Journey;
        focus = 0;
        journey = new(module.CreateSession(files, Seed(DateTime.Now)), screen, module.GameText(), new Buffer(this),
            name => module.OriginalFile(name)!, Spend, sound => Play(Ultima3Speaker.Periods(sound.Cue, sound.Argument, RandomByte)));
    }

    /// <summary>Year, month and day, hour and minute, second and hundredth, as DOS returns them, twice over.</summary>
    internal static byte[] Seed(DateTime clock)
    {
        byte[] once = [(byte)clock.Year, (byte)(clock.Year >> 8), (byte)clock.Day, (byte)clock.Month,
            (byte)clock.Minute, (byte)clock.Hour, (byte)(clock.Millisecond / 10), (byte)clock.Second];
        return [.. once, .. once];
    }

    private bool AdvanceJourney()
    {
        if (journey!.Advance(now))
            return true;
        // A lost or won game stays on its last screen, as the original does.
        if (!journey.Session.HasQuit)
            return false;
        journey = null;
        (viewDraws, focus) = (0, 0);
        keys.Clear();
        title.Finish();
        OpenStartup(atMenu: true);
        return true;
    }

    /// <summary>The keys typed ahead. The buttons on offer change as one is read.</summary>
    private sealed class Buffer(Ultima3Game game) : IUltima3Keyboard
    {
        public bool HasKey() => game.keys.Count > 0;
        public void Forget() => game.keys.Clear();

        public ushort Read()
        {
            game.focus = 0;
            return game.keys.Dequeue();
        }
    }
}
