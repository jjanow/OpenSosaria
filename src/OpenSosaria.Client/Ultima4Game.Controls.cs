using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>Keyboard, mouse and gamepad, and the strip of prompts under the original's screen.</summary>
internal sealed partial class Ultima4Game
{
    private sealed record StripButton(string Label, Rectangle Bounds, Action Activate);
    /// <summary>A key that is held down, what it types, and the seconds until it is typed again.</summary>
    private sealed record HeldKey(Func<bool> IsDown, ushort Key, double Rest);

    private const int ButtonGap = 4, StripLeft = 4;
    /// <summary>The keyboard of an AT repeats a held key after half a second, ten times a second.</summary>
    private const double RepeatDelay = 0.5, RepeatInterval = 0.1;
    private readonly List<StripButton> buttons = [];
    private HeldKey? held;
    private Keys pressed;
    private int focus;
    private string offered = "";
    private bool capitals = true, optionsOpen, padUsed;

    private bool HandleKey(Keys key)
    {
        padUsed = false;
        pressed = key;
        if (optionsOpen)
            return false;
        var state = Keyboard.GetState();
        var shift = state.IsKeyDown(Keys.LeftShift) || state.IsKeyDown(Keys.RightShift);
        var alt = state.IsKeyDown(Keys.LeftAlt) || state.IsKeyDown(Keys.RightAlt);
        if (Ultima3Keys.ForKey(key, shift, alt, state.CapsLock) is not { } word)
            return false;
        TypeHeld(word, () => Keyboard.GetState().IsKeyDown(key));
        return true;
    }

    private void HandleAction(StartupAction action, bool pad)
    {
        padUsed = pad;
        if (action == StartupAction.Options)
            optionsOpen = !optionsOpen;
        else if (optionsOpen || host.Failure is not null)
            Navigate(action);
        else if (pad)
            HandlePad(action);
        else if (Ultima3Game.KeyFor(action) is { } word)
        {
            var key = pressed;
            TypeHeld(word, () => Keyboard.GetState().IsKeyDown(key));
        }
    }

    private void HandlePad(StartupAction action)
    {
        var steering = host.Session is { } session && Ultima4Choices.TakesDirections(session);
        switch (action)
        {
            case StartupAction.Exit when host.Title is not null:
                optionsOpen = true;
                break;
            case StartupAction.Previous or StartupAction.Next or StartupAction.Left or StartupAction.Right when !steering:
            case StartupAction.Confirm:
                Navigate(action);
                break;
            case StartupAction.ShopHistoryOlder:
                MoveFocus(-1);
                break;
            case StartupAction.Attack:
                MoveFocus(1);
                break;
            case StartupAction.Pause:
                host.Type(Ultima3Keys.Space);
                break;
            default:
                if (Ultima3Game.KeyFor(action) is { } key)
                {
                    var button = controls.PadBindings.First(binding => binding.Value == action).Key;
                    TypeHeld(key, () => GamePad.GetState(PlayerIndex.One).IsButtonDown(button));
                }
                break;
        }
    }

    private void TypeHeld(ushort key, Func<bool> isDown)
    {
        host.Type(key);
        held = new(isDown, key, RepeatDelay);
    }

    /// <summary>Types a key that stays down again, unless the game is still busy with the last one.</summary>
    private void RepeatHeldKey(double seconds)
    {
        if (held is null)
            return;
        if (!held.IsDown())
            held = null;
        else if (held.Rest > seconds)
            held = held with { Rest = held.Rest - seconds };
        else
        {
            if (!host.HasKeys)
                host.Type(held.Key);
            held = held with { Rest = RepeatInterval };
        }
    }

    /// <summary>Moves among the buttons shown, or presses the one in focus.</summary>
    private void Navigate(StartupAction action)
    {
        switch (action)
        {
            case StartupAction.Confirm or StartupAction.Pass when focus < buttons.Count:
                buttons[focus].Activate();
                break;
            case StartupAction.Left: MoveFocus(-1); break;
            case StartupAction.Right: MoveFocus(1); break;
            case StartupAction.Previous: MoveFocusByRow(-1); break;
            case StartupAction.Next: MoveFocusByRow(1); break;
            case StartupAction.Exit or StartupAction.Erase: optionsOpen = false; break;
        }
    }

    private void MoveFocus(int by)
    {
        if (buttons.Count > 0)
            focus = (focus + by + buttons.Count) % buttons.Count;
    }

    private void MoveFocusByRow(int by)
    {
        if (focus >= buttons.Count)
            return;
        var from = buttons[focus].Bounds;
        var nearest = buttons.Where(button => button.Bounds.Y == from.Y + by * Ultima3Canvas.RowHeight)
            .MinBy(button => Math.Abs(button.Bounds.Center.X - from.Center.X));
        if (nearest is not null)
            focus = buttons.IndexOf(nearest);
    }

    private void Click(Point point)
    {
        padUsed = false;
        if (buttons.Find(button => button.Bounds.Contains(point)) is { } clicked)
        {
            clicked.Activate();
            return;
        }
        if (optionsOpen || host.Failure is not null)
            return;
        var place = new Point((point.X - Ultima3Canvas.ScreenLeft) / Ultima3Canvas.Scale, point.Y / Ultima3Canvas.Scale);
        if (host.Title is not null || host.Session is { Waiting: Ultima4Wait.AnyKey } or { DelayEndsOnKey: true, Waiting: Ultima4Wait.Delay })
            host.Type(Ultima3Keys.Space);
        else if (host.Session is { } session && Ultima4Choices.TakesDirections(session) && DirectionAt(place, host.StandingCell, display.ViewTop) is { } direction)
            host.Type(direction);
    }

    /// <summary>The arrow key from a cell of the view towards a point of the screen. None outside the view or on the cell.</summary>
    internal static ushort? DirectionAt(Point place, (int Row, int Column) from, int viewTop = Ultima4Screen.ViewTop)
    {
        const int size = Ultima4Screen.TileSize, half = size / 2, view = Ultima4Screen.ViewPixels;
        if (!new Rectangle(Ultima4Screen.ViewLeft, viewTop, view, view).Contains(place))
            return null;
        var (x, y) = (place.X - Ultima4Screen.ViewLeft - from.Column * size - half,
            place.Y - viewTop - from.Row * size - half);
        if (Math.Abs(x) <= half && Math.Abs(y) <= half)
            return null;
        return Math.Abs(x) > Math.Abs(y) ? x > 0 ? Ultima3Keys.Right : Ultima3Keys.Left :
            y > 0 ? Ultima3Keys.Down : Ultima3Keys.Up;
    }

    /// <summary>Lays out this moment's buttons from left to right and draws them under a line of help.</summary>
    private void DrawStrip(Ultima3Canvas target)
    {
        buttons.Clear();
        target.ClearStrip();
        target.Text(Help(), StripLeft, Ultima3Canvas.StripTop, new SKColor(170, 170, 170));
        var (x, y) = (StripLeft, Ultima3Canvas.StripTop + Ultima3Canvas.RowHeight);
        if (optionsOpen)
        {
            Add(string.Format(CultureInfo.CurrentCulture, Own("sound"), Own(speaker.Muted ? "off" : "on")),
                () =>
                {
                    speaker.Muted = !speaker.Muted;
                    amigaSound?.Muted = speaker.Muted;
                });
            if (amigaSound is not null)
                Add(string.Format(CultureInfo.CurrentCulture, Own("music"), Own(amigaSound.MusicOff ? "off" : "on")),
                    () => amigaSound.MusicOff = !amigaSound.MusicOff);
            Add(Own("back"), () => optionsOpen = false);
            AddStarts();
            Add(Own("quit"), Exit);
        }
        else if (host.Failure is not null)
            AddStarts();
        else
        {
            foreach (var choice in Ultima4Choices.For(host, capitals))
                Add(choice.IsNamed ? Own(choice.Label) : choice.Label, () => host.Type(choice.Key));
            if (Ultima4Choices.TakesText(host))
                Add(Own("capitals"), () => capitals = !capitals);
            Add(Own("options"), () => optionsOpen = true);
        }
        // The focus stays while the same keys are offered, so that a word can be spelled from letter to letter.
        var labels = string.Join('\n', buttons.Select(button => button.Label)).ToUpperInvariant();
        if (labels != offered)
            (offered, focus) = (labels, 0);
        for (var index = 0; index < buttons.Count; index++)
            target.Button(buttons[index].Label, buttons[index].Bounds, index == focus);
        target.CommitStrip();

        void AddStarts()
        {
            Add(Own("load"), () => StartAgain(host.LoadGame));
            Add(Own("restart"), () => StartAgain(host.ShowTitle));
        }

        void Add(string label, Action activate)
        {
            var width = target.ButtonWidth(label);
            if (x + width > Ultima3Canvas.Width)
                (x, y) = (StripLeft, y + Ultima3Canvas.RowHeight);
            buttons.Add(new(label, new(x, y, width, Ultima3Canvas.RowHeight - 2), activate));
            x += width + ButtonGap;
        }
    }

    private void StartAgain(Action start)
    {
        speaker.Stop();
        amigaSound?.Stop();
        (optionsOpen, focus) = (false, 0);
        start();
    }

    private string Help()
    {
        if (!optionsOpen && host.Failure is { } failure)
            return string.Format(CultureInfo.CurrentCulture, Own("failed"), failure);
        if (!optionsOpen && host.HasEnded)
            return Format("ended", StartupAction.Options);
        if (!padUsed)
            return Format("help-keyboard", StartupAction.Options);
        return !optionsOpen && host.Session is { } session && Ultima4Choices.TakesDirections(session)
            ? Format("help-pad-game", StartupAction.ShopHistoryOlder, StartupAction.Attack, StartupAction.Confirm,
                StartupAction.Pause, StartupAction.Exit, StartupAction.Options)
            : Format("help-pad", StartupAction.Confirm, StartupAction.Erase, StartupAction.Pause, StartupAction.Options);
    }

    private string Format(string name, params StartupAction[] actions) => string.Format(CultureInfo.CurrentCulture, Own(name),
        [.. actions.Select(action => padUsed ? controls.PadLabel(action) : controls.KeyboardLabel(action))]);
}
