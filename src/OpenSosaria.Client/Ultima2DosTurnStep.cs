using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>One stretch of a Sierra DOS turn: what sounds, how long it lasts, and what the screen shows meanwhile.
/// <see cref="TextLength"/> is how much of the turn's text has been printed once the step begins.</summary>
internal sealed record Ultima2DosTurnStep(Ultima2SoundCue? Cue, TimeSpan Duration, int TextLength,
    Ultima2EffectPicture Picture, (int X, int Y) Offset, IReadOnlyList<byte>? View);

/// <summary>Puts the events of one turn in the order in which the Sierra DOS program sounds, prints and draws them
/// (docs/re/ultima2/dos-presentation.md, "Surface effects").</summary>
internal static class Ultima2DosTurn
{
    // The original inverts the view word by word. IBM 5150 measurement.
    internal static readonly TimeSpan InversionInterval = TimeSpan.FromMilliseconds(53.8);
    private const int CenterIndex = Ultima2SurfaceView.CenterRow * Ultima2EndingFrame.ViewWidth + Ultima2SurfaceView.CenterColumn;

    internal static TimeSpan Length(IEnumerable<Ultima2DosTurnStep> steps) =>
        steps.Aggregate(TimeSpan.Zero, (sum, step) => sum + step.Duration);

    /// <param name="events">What the command and the turn after it reported.</param>
    /// <param name="before">The view on the screen when the command was given.</param>
    /// <param name="transfer">The disk time of the turn. A time door reads its map between its two sweeps, every other
    /// transfer comes before the others move.</param>
    /// <param name="muted">With sound off the effect routines return at once and only the pictures take time.</param>
    /// <param name="endsLine">Whether the text holds the carriage return that ends the command's line, one character
    /// after the text that <see cref="Ultima2DosTurnEvent.DialogueLength"/> counts.</param>
    internal static List<Ultima2DosTurnStep> Steps(IReadOnlyList<Ultima2DosTurnEvent> events, IReadOnlyList<byte>? before,
        TimeSpan transfer = default, bool muted = false, bool endsLine = false)
    {
        var steps = new List<Ultima2DosTurnStep>();
        var view = before;
        var arriving = false;
        var lineEnd = 0;
        foreach (var item in events)
        {
            var text = item.DialogueLength + lineEnd;
            switch (item.Event)
            {
                case Ultima2TurnEvent.TimeDoor:
                    // The traveller is gone from the picture before the first sweep.
                    var departure = item.View!.ToArray();
                    departure[CenterIndex] = GroundCode(item.View!);
                    view = departure;
                    arriving = true;
                    continue;
                case Ultima2TurnEvent.Redraw:
                    if (arriving)
                        Transfer(text);
                    arriving = false;
                    view = item.View;
                    continue;
                case Ultima2TurnEvent.WorldTurn:
                    Transfer(text);
                    if (endsLine)
                    {
                        lineEnd = 1;
                        Add(null, TimeSpan.Zero, text + 1);
                    }
                    continue;
            }
            if (item.Cue is not { } cue)
                continue;
            var length = muted ? TimeSpan.Zero : Ultima2Speaker.EffectInterval(cue);
            if (item.Picture == Ultima2EffectPicture.Inverted)
            {
                Add(null, InversionInterval, text, item.Picture);
                Add(cue, length, text, item.Picture);
                Add(null, InversionInterval, text);
            }
            else
                Add(cue, length, text, item.Picture, item.Offset);
        }
        // A command that ends the game has no turn after it.
        if (transfer > TimeSpan.Zero)
            Transfer(steps.Count == 0 ? 0 : steps[^1].TextLength);
        return steps;

        void Transfer(int text)
        {
            if (transfer > TimeSpan.Zero)
                Add(null, transfer, text);
            transfer = TimeSpan.Zero;
        }

        void Add(Ultima2SoundCue? cue, TimeSpan duration, int text,
            Ultima2EffectPicture picture = Ultima2EffectPicture.Plain, (int X, int Y) offset = default) =>
            steps.Add(new(muted ? null : cue, duration, text, picture, offset, view));
    }

    private static byte GroundCode(IReadOnlyList<byte> view) => view is Ultima2SurfaceView surface
        ? surface.GroundAt(Ultima2SurfaceView.CenterColumn, Ultima2SurfaceView.CenterRow) : view[CenterIndex];

    /// <summary>
    /// Puts the refusal of a step where the original prints it: after what the step itself reported, before the beep
    /// and everything that follows.
    /// </summary>
    internal static (string Dialogue, IReadOnlyList<Ultima2DosTurnEvent> Events) InsertRefusal(string? dialogue,
        IReadOnlyList<Ultima2DosTurnEvent> events, string refusal)
    {
        var first = 0;
        while (first < events.Count && events[first].Cue != Ultima2SoundCue.Refused &&
               events[first].Event != Ultima2TurnEvent.CommandRefused)
            first++;
        return Insert(dialogue, events, refusal, first);
    }

    /// <summary>Puts text into the reply at the event with the index <paramref name="first"/>.</summary>
    internal static (string Dialogue, IReadOnlyList<Ultima2DosTurnEvent> Events) Insert(string? dialogue,
        IReadOnlyList<Ultima2DosTurnEvent> events, string text, int first)
    {
        dialogue ??= "";
        var at = first < events.Count ? Math.Clamp(events[first].DialogueLength, 0, dialogue.Length) : dialogue.Length;
        return (dialogue.Insert(at, text), events.Select((item, index) => index < first ? item :
            item with { DialogueLength = item.DialogueLength + text.Length }).ToArray());
    }
}
