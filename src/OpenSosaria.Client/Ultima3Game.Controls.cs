using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>Keyboard, mouse and gamepad, and the strip of prompts under the original's screen.</summary>
internal sealed partial class Ultima3Game
{
    private sealed record StripButton(string Label, Rectangle Bounds, Action Activate);

    private const int ButtonGap = 4, StripLeft = 4;
    private readonly List<StripButton> buttons = [];
    private int focus;
    private bool capitals = true, optionsOpen, padUsed;

    private bool HandleKey(Keys key)
    {
        padUsed = false;
        if (optionsOpen)
            return false;
        var state = Keyboard.GetState();
        var shift = state.IsKeyDown(Keys.LeftShift) || state.IsKeyDown(Keys.RightShift);
        var alt = state.IsKeyDown(Keys.LeftAlt) || state.IsKeyDown(Keys.RightAlt);
        if (Ultima3Keys.ForKey(key, shift, alt, state.CapsLock) is not { } word)
            return false;
        Type(word);
        return true;
    }

    private void HandleAction(StartupAction action, bool pad)
    {
        padUsed = pad;
        if (action == StartupAction.Options)
            optionsOpen = !optionsOpen;
        else if (optionsOpen)
            Navigate(action);
        else if (pad)
            HandlePad(action);
        else if (KeyFor(action) is { } key)
            Type(key);
    }

    /// <summary>The DOS key that an action of the keyboard stands for.</summary>
    internal static ushort? KeyFor(StartupAction action) => action switch
    {
        StartupAction.Confirm => Ultima3Keys.Enter,
        StartupAction.Erase => Ultima3Keys.Backspace,
        StartupAction.Previous => Ultima3Keys.Up,
        StartupAction.Next => Ultima3Keys.Down,
        StartupAction.Left => Ultima3Keys.Left,
        StartupAction.Right => Ultima3Keys.Right,
        StartupAction.Pass => Ultima3Keys.Space,
        StartupAction.Exit => Ultima3Keys.Escape,
        _ => null
    };

    private void HandlePad(StartupAction action)
    {
        var travelling = page == Page.Journey;
        var steering = travelling && Ultima3Choices.TakesDirections(session!);
        switch (action)
        {
            case StartupAction.Exit when !travelling:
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
                Type(Ultima3Keys.Space);
                break;
            default:
                if (KeyFor(action) is { } key)
                    Type(key);
                break;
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
        if (buttons.Find(button => button.Bounds.Contains(point)) is { } pressed)
        {
            pressed.Activate();
            return;
        }
        if (optionsOpen)
            return;
        var place = new Point((point.X - Ultima3Canvas.ScreenLeft) / Ultima3Canvas.Scale, point.Y / Ultima3Canvas.Scale);
        if (page != Page.Journey || session!.Waiting == Ultima3Wait.AnyKey)
            Type(Ultima3Keys.Space);
        else if (Ultima3Choices.TakesDirections(session) && DirectionAt(place) is { } direction)
            Type(direction);
    }

    /// <summary>The arrow key towards a point of the view, seen from the party in the middle.</summary>
    internal static ushort? DirectionAt(Point place)
    {
        const int middle = Ultima3Hud.ViewPixels / 2, half = Ultima3Tiles.Size / 2;
        var (x, y) = (place.X - Ultima3Hud.ViewLeft - middle, place.Y - Ultima3Hud.ViewTop - middle);
        if (Math.Abs(x) >= middle || Math.Abs(y) >= middle || Math.Abs(x) <= half && Math.Abs(y) <= half)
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
                () => speaker.Muted = !speaker.Muted);
            Add(Own("back"), () => optionsOpen = false);
            Add(Own("restart"), Restart);
            Add(Own("quit"), Exit);
        }
        else
        {
            foreach (var choice in Choices())
                Add(choice.IsNamed ? Own(choice.Label) : choice.Label, () => Type(choice.Key));
            if (page == Page.Startup ? startup!.Expects == Ultima3StartupInput.Text :
                page == Page.Journey && session!.Expects == Ultima3Input.Text)
                Add(Own("capitals"), () => capitals = !capitals);
            Add(Own("options"), () => optionsOpen = true);
        }
        focus = Math.Min(focus, buttons.Count - 1);
        for (var index = 0; index < buttons.Count; index++)
            target.Button(buttons[index].Label, buttons[index].Bounds, index == focus);
        target.CommitStrip();

        void Add(string label, Action activate)
        {
            var width = target.ButtonWidth(label);
            if (x + width > Ultima3Canvas.Width)
                (x, y) = (StripLeft, y + Ultima3Canvas.RowHeight);
            buttons.Add(new(label, new(x, y, width, Ultima3Canvas.RowHeight - 2), activate));
            x += width + ButtonGap;
        }
    }

    private Ultima3Choice[] Choices() => page switch
    {
        Page.Startup => Ultima3Choices.For(startup!, capitals),
        Page.Journey => Ultima3Choices.For(session!, capitals),
        _ => [new("space", Ultima3Keys.Space, true)]
    };

    private string Help()
    {
        if (page == Page.Journey && session!.Waiting == Ultima3Wait.None && !optionsOpen)
            return Format("ended", StartupAction.Options);
        if (!padUsed)
            return Format("help-keyboard", StartupAction.Options);
        return page == Page.Journey && !optionsOpen && Ultima3Choices.TakesDirections(session!)
            ? Format("help-pad-game", StartupAction.ShopHistoryOlder, StartupAction.Attack, StartupAction.Confirm,
                StartupAction.Pause, StartupAction.Exit, StartupAction.Options)
            : Format("help-pad", StartupAction.Confirm, StartupAction.Erase, StartupAction.Options);
    }

    private string Format(string name, params StartupAction[] actions) => string.Format(CultureInfo.CurrentCulture, Own(name),
        [.. actions.Select(action => padUsed ? controls.PadLabel(action) : controls.KeyboardLabel(action))]);
}
