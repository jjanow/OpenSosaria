using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>What the journey needs of the keyboard. The original looks for a key, and reads it later.</summary>
internal interface IUltima3Keyboard
{
    bool HasKey();
    ushort Read();
    void Forget();
}

/// <summary>
/// Plays a session as EXODUS.COM does: what the session reports is shown and sounded in turn, and between commands it
/// waits as the original's loops do, looking for a key once a pass. It needs no window. See docs/re/ultima3/game-screen.md.
/// </summary>
internal sealed class Ultima3Journey
{
    private const int LoopClocks = 18;
    /// <summary>
    /// In a dungeon and on a plan the original looks thousands of times a second. Once a frame of the monitor is as good.
    /// </summary>
    private const int FrameOfMonitor = Ultima1DosAudio.ClockRate / 60;
    private const int FirstMemberTurn = 2;
    private readonly Ultima3Screen screen;
    private readonly Ultima3Hud hud;
    private readonly Ultima3Pace pace;
    private readonly bool amiga;
    private readonly Action<Ultima3Occasion>? notice;
    private readonly Action<int>? playEffect;
    private readonly IUltima3Keyboard keyboard;
    private readonly Func<string, byte[]> picture;
    private readonly Action<long> spend;
    private readonly Action<Ultima3SoundEvent> play;
    private readonly Queue<Ultima3Event> events = new();
    /// <summary>A picture in place of the session's view.</summary>
    private byte[]? pictured;
    private long idleAt;
    private int planTurn, memberTurn;
    private bool waiting, reading, looked, drifted, pointerShown, planShown, pageShown, shopping, pointerOnly;

    /// <param name="picture">Reads one of the original's pictures by its file name.</param>
    /// <param name="spend">Is told how many clocks the original needs for what was just done.</param>
    /// <param name="play">Sounds a cue. It keeps the program busy until it ends.</param>
    /// <param name="amigaArt">The Amiga edition's art, or null for the DOS edition. It goes with the kind of screen.</param>
    /// <param name="notice">Is told of occasions that have no sound in the DOS edition.</param>
    /// <param name="playEffect">Sounds one of the Amiga edition's effects by its number.</param>
    internal Ultima3Journey(Ultima3Session session, Ultima3Screen screen, Ultima3Text text, IUltima3Keyboard keyboard,
        Func<string, byte[]> picture, Action<long> spend, Action<Ultima3SoundEvent> play, Ultima3AmigaArt? amigaArt = null,
        Action<Ultima3Occasion>? notice = null, Action<int>? playEffect = null)
    {
        (Session, this.screen, this.keyboard, this.picture, this.spend, this.play) = (session, screen, keyboard, picture, spend, play);
        (this.notice, this.playEffect) = (notice, playEffect);
        amiga = amigaArt is not null;
        (hud, pace) = amigaArt is null ? (new Ultima3Hud(screen, text), Ultima3Pace.Dos) :
            (new Ultima3AmigaHud((Ultima3AmigaScreen)screen, amigaArt, text), Ultima3Pace.Amiga);
        hud.DrawFrame();
        hud.DrawWind((int)session.Wind);
        hud.DrawStatus(session.Party);
        hud.Print("\n");
        spend(pace.Frame);
        session.StartWorld();
        TakeEvents();
    }

    internal Ultima3Session Session { get; }
    /// <summary>Everything the session reported has been shown.</summary>
    internal bool CaughtUp => events.Count == 0;
    /// <summary>A key is looked for, or nothing more comes. While it shows what happened the player waits for it.</summary>
    internal bool KeepsTime => CaughtUp && (waiting || Session.Waiting == Ultima3Wait.None);
    internal bool PlanShown => planShown;
    /// <summary>A picture is up in place of the view.</summary>
    internal bool PictureShown => pictured is not null;

    /// <summary>Does the next piece of work. False when the session has ended.</summary>
    internal bool Advance(long now)
    {
        if (events.TryDequeue(out var value))
        {
            Show(value);
            return true;
        }
        if (Session.Waiting == Ultima3Wait.None)
            return false;
        if (!waiting)
            BeginWaiting(now);
        if (reading)
            LookToRead();
        else if (planShown)
            BlinkOnPlan();
        else
            LookInLoop(now);
        return true;
    }

    private void BeginWaiting(long now)
    {
        (waiting, looked, drifted) = (true, false, false);
        // A command and a pause have a loop of their own that shows no pointer. The key is read after it.
        // The Amiga does that only for amounts, words and in shops. For other keys it goes on with its loop.
        pointerOnly = amiga && Session.ShowsPointer &&
            (shopping || Session.Expects is Ultima3Input.Number or Ultima3Input.Text);
        reading = amiga ? pointerOnly : Session.ShowsPointer;
        idleAt = IdleEnd(now);
        if (Session.Waiting == Ultima3Wait.Command)
            memberTurn = FirstMemberTurn;
    }

    private long IdleEnd(long now) => now / pace.IdleUnit + pace.IdleUnits;

    /// <summary>One turn of the loop that waits for a command or at a pause.</summary>
    private void LookInLoop(long now)
    {
        var command = Session.Waiting == Ultima3Wait.Command;
        if (command && looked && now / pace.IdleUnit >= idleAt)
        {
            ShowMember();
            Press(Ultima3Session.IdleKey);
            return;
        }
        looked = false;
        if (command && !drifted)
        {
            drifted = true;
            Session.Drift();
            TakeEvents();
            if (events.Count > 0)
            {
                // Only the whirlpool that takes the party has something to say. The time to idle starts again.
                if (events.Any(value => value is Ultima3TextEvent))
                    idleAt = IdleEnd(now);
                return;
            }
        }
        drifted = false;
        looked = true;
        if (!LookForKey())
            return;
        // The Amiga takes the key that its loop has found. The DOS edition looks for it again.
        if (amiga)
            TakeKey();
        else
            reading = true;
    }

    /// <summary>One turn of the routine that reads a key. The pointer appears when none is there yet.</summary>
    private void LookToRead()
    {
        if (!LookForKey())
        {
            if (!pointerShown || pointerOnly)
                hud.ShowCursor(pointerShown = true);
            return;
        }
        TakeKey();
    }

    private void TakeKey()
    {
        if (pointerShown)
            hud.ShowCursor(pointerShown = false);
        ShowMember();
        memberTurn = FirstMemberTurn;
        planShown = false;
        Press(keyboard.Read());
    }

    /// <summary>
    /// Looks at the keyboard and makes the pass that goes with it everywhere but in a dungeon or while a plan is up: the
    /// wind, the tiles and the view.
    /// </summary>
    private bool LookForKey()
    {
        var found = keyboard.HasKey();
        if (planShown)
            return found;
        if (pointerOnly)
        {
            spend(pace.Look);
            return found;
        }
        // Nothing moves in a dungeon or behind the page about a character.
        if (pageShown || Session.Place == Ultima3Place.Dungeon)
        {
            spend(FrameOfMonitor);
            return found;
        }
        var windy = Session.Place is not (Ultima3Place.Combat or Ultima3Place.Shrine);
        spend(windy && (!amiga || Session.Waiting == Ultima3Wait.Command) ? pace.Pass : pace.PassWithoutWind);
        Session.TurnWind();
        if (windy)
            hud.DrawWind((int)Session.Wind);
        if (screen.Tiles is Ultima3AmigaTiles tiles)
            tiles.Windy = Session.Wind != Ultima3Wind.Calm;
        screen.Tiles.Step();
        hud.DrawView(BlinkMember(pictured ?? Session.View));
        return found;
    }

    /// <summary>
    /// The party's place on the plan. The original changes it as fast as it can, which on a monitor is a flicker.
    /// </summary>
    private void BlinkOnPlan()
    {
        spend(FrameOfMonitor);
        if (Session.Place != Ultima3Place.Dungeon)
            hud.BlinkOnPlan(Session.X, Session.Y, planTurn++);
        else
        {
            hud.BlinkOnDungeonPlan(Session.X, Session.Y, planTurn++);
            // It looks for a key only after the mark is gone.
            if (planTurn % 2 != 0)
                return;
        }
        reading = LookForKey();
    }

    /// <summary>Puts the member back in sight before the program goes on.</summary>
    private void ShowMember()
    {
        if (Session.Place == Ultima3Place.Combat)
            hud.DrawView(Session.View);
    }

    /// <summary>In combat the member whose turn it is goes from sight for three passes in thirteen.</summary>
    private IReadOnlyList<byte> BlinkMember(IReadOnlyList<byte> tiles)
    {
        const int shown = 10, hidden = 3;
        if (Session.Battlefield is not { } field || Session.ActingMember < 0)
            return tiles;
        if (--memberTurn <= -hidden)
            memberTurn = shown;
        if (memberTurn > 0)
            return tiles;
        var member = field.Members[Session.ActingMember];
        var changed = tiles.ToArray();
        changed[member.Y * Ultima3Hud.ViewSize + member.X] = member.Ground;
        return changed;
    }

    private void Press(ushort key)
    {
        waiting = false;
        Session.Press(key);
        TakeEvents();
    }

    private void TakeEvents()
    {
        var taken = Session.TakeEvents();
        foreach (var value in amiga ? Ultima3AmigaEvents.Translate(taken) : taken)
            events.Enqueue(value);
    }

    /// <summary>Shows one event and keeps the program busy for as long as the original is.</summary>
    private void Show(Ultima3Event value)
    {
        switch (value)
        {
            case Ultima3TextEvent print:
                if (print.OneByOne)
                    hud.Type(print.Text);
                else
                    hud.Print(print.Text);
                spend(print.Text.Length * pace.Character + print.Text.Count(character => character == '\n') * (long)pace.Line);
                break;
            case Ultima3BlankEvent blank:
                hud.Type(new string(' ', blank.Count) + new string('\b', blank.Count));
                break;
            case Ultima3PlacedTextEvent placed:
                hud.Write(placed.Column, placed.Row, placed.Text);
                break;
            case Ultima3SoundEvent sound:
                play(sound);
                break;
            case Ultima3StatusEvent status:
                hud.DrawStatus(status.Party);
                break;
            case Ultima3MoonsEvent moons:
                hud.DrawMoons(moons.Trammel, moons.Felucca);
                break;
            case Ultima3FlashMemberEvent flash:
                hud.InvertBox(flash.Member);
                spend(pace.Flash);
                break;
            case Ultima3MarkMemberEvent mark:
                hud.InvertMark(mark.Member);
                break;
            case Ultima3DelayEvent delay:
                // The Amiga does not wait for its steps to sound.
                if (!amiga)
                    spend((long)delay.LoopCount * LoopClocks);
                break;
            case Ultima3ViewEvent drawn:
                pictured = null;
                hud.DrawView(drawn.Tiles);
                // The Amiga leaves the view at the end of a turn to the loop that waits for the next command.
                spend(amiga && Session.Waiting == Ultima3Wait.Command && events.All(later => later is Ultima3TextEvent) ? pace.Turn : pace.View);
                break;
            case Ultima3PictureEvent shown:
                pictured = picture(shown.File);
                hud.DrawView(pictured);
                spend(pace.View);
                break;
            case Ultima3DungeonViewEvent dungeon:
                hud.DrawDungeon(dungeon.View);
                break;
            case Ultima3DungeonHeaderEvent header:
                hud.DrawDungeonHeader(header.Level, header.Facing);
                break;
            case Ultima3PlanEvent:
                planShown = true;
                planTurn = 0;
                if (Session.Place == Ultima3Place.Dungeon)
                    hud.DrawPlan(Session.DungeonPlan());
                else
                    hud.DrawPlan(Session.Map);
                break;
            case Ultima3ClearViewEvent:
                hud.ClearView();
                break;
            case Ultima3InvertViewEvent:
                hud.InvertView();
                spend(pace.Invert);
                break;
            case Ultima3ViewPatternEvent pattern:
                hud.CombineView(pattern.Even, pattern.Odd);
                spend(pace.Invert);
                break;
            case Ultima3AmigaPauseEvent pause:
                spend(pause.Clocks);
                break;
            case Ultima3AmigaEffectEvent effect:
                playEffect?.Invoke(effect.Number);
                break;
            case Ultima3FrameEvent:
                hud.DrawFrame();
                spend(pace.Frame);
                break;
            case Ultima3OccasionEvent occasion:
                shopping = occasion.Occasion switch
                {
                    Ultima3Occasion.ShopEntered => true,
                    Ultima3Occasion.ShopLeft => false,
                    _ => shopping
                };
                notice?.Invoke(occasion.Occasion);
                break;
            case Ultima3CharacterPageEvent page:
                (hud as Ultima3AmigaHud)?.ShowPage(page.Member);
                pageShown = page.Member is not null;
                break;
            case Ultima3ForgetKeysEvent:
                keyboard.Forget();
                break;
        }
    }
}
