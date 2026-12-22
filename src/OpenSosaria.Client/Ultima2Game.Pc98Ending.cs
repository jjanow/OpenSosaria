namespace OpenSosaria.Client;

internal sealed partial class Ultima2Game
{
    // The cell after the prompt in the message window.
    private const int Pc98MessageCursorColumn = 19;
    private const int Pc98MessageCursorRow = 24;

    private Ultima2Pc98EndingSequence? pc98Ending;

    // The PC-9801 program leaves the DOS ending's rubble, strange force and world scroll out altogether, so the
    // rules session stays at the start of its own ending while this sequence plays.
    private void BeginPc98Ending()
    {
        pc98Ending = new(Random.Shared, pc98SoundOff);
        pc98EndingSounded = null;
        endingView = game!.SurfaceView(); // Minax's square already shows the ground beneath her.
        speaker.StopSpace();
    }

    private void AdvancePc98Ending()
    {
        SoundPc98Ending();
        var time = elapsed;
        elapsed = TimeSpan.Zero;
        dirty |= pc98Ending!.Advance(time);
        SoundPc98Ending();
    }

    private void Pc98EndingKey(char key)
    {
        // The original never leaves its last page and ignores the keyboard after the message window. Escape
        // always returns to the menu here, and Return does once the pages are up.
        if (key is '\r' or ' ' && pc98Ending!.Acknowledge())
        {
            elapsed = TimeSpan.Zero;
            Changed();
        }
        else if (key == '\x1b' || key == '\r' && pc98Ending!.Step == Ultima2Pc98EndingStep.Pages)
            Show(Page.Menu);
    }

    private bool DrawPc98Ending(Ultima2Pc98EndingSequence ending)
    {
        switch (ending.Step)
        {
            case Ultima2Pc98EndingStep.Startup:
                break;
            case Ultima2Pc98EndingStep.Reveal:
                canvas.Pc98EndingReveal(ending);
                break;
            case Ultima2Pc98EndingStep.Pages:
                canvas.Pc98Ending(ending.Page);
                break;
            default:
                return false;
        }
        AddButton("Menu", () => Press('\x1b'));
        return true;
    }
}
