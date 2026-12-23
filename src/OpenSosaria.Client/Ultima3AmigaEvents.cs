using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>One of the Amiga edition's effects, by its number.</summary>
internal sealed record Ultima3AmigaEffectEvent(int Number) : Ultima3Event;
/// <summary>The program is busy, in clocks of the PC as all of the game's time.</summary>
internal sealed record Ultima3AmigaPauseEvent(long Clocks) : Ultima3Event;

/// <summary>
/// Where the Amiga edition shows something in another order than the DOS edition, whose session reports it: a healer's
/// treatment, a shrine's blessing and the ending. See docs/re/ultima3/amiga-overlays.md.
/// </summary>
internal static class Ultima3AmigaEvents
{
    private const int BlessedEffect = 0x11, EndingSteps = 20;
    private const int EndingFirstEffect = 0x0F, EndingSecondEffect = 0x0D;
    /// <summary>What a step of the ending takes beyond turning the view over. The whole is 11.2 frames.</summary>
    private const long EndingPause = Ultima3Pace.AmigaFrame * 62L / 10;

    /// <summary>Everything one routine shows has to be in one batch.</summary>
    internal static IEnumerable<Ultima3Event> Translate(IReadOnlyList<Ultima3Event> events)
    {
        var pattern = 0;
        for (var at = 0; at < events.Count; at++)
            switch (events[at])
            {
                // The effects take turns, and there is one step less than the DOS edition has patterns.
                case Ultima3SoundEvent when Next(at) is Ultima3ViewPatternEvent:
                    if (pattern < EndingSteps)
                        yield return new Ultima3AmigaEffectEvent(pattern % 2 == 0 ? EndingFirstEffect : EndingSecondEffect);
                    break;
                case Ultima3ViewPatternEvent:
                    if (pattern++ >= EndingSteps)
                        break;
                    yield return new Ultima3InvertViewEvent();
                    yield return new Ultima3AmigaPauseEvent(EndingPause);
                    break;
                // A shrine's first effect comes before the view turns over, its second while it is upside down.
                case Ultima3InvertViewEvent when Next(at) is Ultima3SoundEvent { Occasion: Ultima3Occasion.Blessed } blessed:
                    yield return blessed;
                    yield return events[at++];
                    yield return new Ultima3AmigaEffectEvent(BlessedEffect);
                    break;
                // The healer's view is upright already: it was drawn again with the patient's box.
                case Ultima3InvertViewEvent when EndsTreatment(at):
                    break;
                default:
                    yield return events[at];
                    break;
            }

        bool EndsTreatment(int at)
        {
            var box = at - 1;
            var before = box > 0 && events[box - 1] is Ultima3SoundEvent ? box - 2 : box - 1;
            return before > 0 && events[box] is Ultima3FlashMemberEvent && events[before] is Ultima3FlashMemberEvent &&
                events[before - 1] is Ultima3InvertViewEvent;
        }

        Ultima3Event? Next(int at) => at + 1 < events.Count ? events[at + 1] : null;
    }
}
