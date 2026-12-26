using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>
/// A game that keeps the original's screen and takes its keys: keyboard, mouse and gamepad, and the strip of prompts under the
/// screen. A gamepad and a mouse type the same keys.
/// </summary>
/// <param name="prefix">What the names of the game's own prompts start with.</param>
internal abstract class PromptedGame(string prefix) : ScaledGame(Ultima3Canvas.Width, Ultima3Canvas.Height)
{
    private static readonly System.Resources.ResourceManager CommandText =
        new("OpenSosaria.Client.CommandHudText", typeof(PromptedGame).Assembly);

    private sealed record StripButton(string Label, Rectangle Bounds, Action Activate, ushort? Key);
    /// <summary>A key that is held down, what it types, and the seconds until it is typed again.</summary>
    private sealed record HeldKey(Func<bool> IsDown, ushort Key, double Rest);

    private const int ButtonGap = 4, StripLeft = 4;
    /// <summary>The keyboard of an AT repeats a held key after half a second, ten times a second.</summary>
    private const double RepeatDelay = 0.5, RepeatInterval = 0.1;
    private readonly List<StripButton> buttons = [];
    private HeldKey? held;
    private Keys pressed;
    private readonly StripMarker marker = new();
    private bool capitals = true, optionsOpen, padUsed;

    /// <summary>Gives the running program a key, in the words it uses.</summary>
    private protected abstract void Type(ushort key);
    private protected abstract ushort? KeyFor(Keys key, bool shift, bool control, bool alt, KeyboardState state);
    private protected abstract ushort? KeyFor(StartupAction action);
    private protected abstract ushort SpaceKey { get; }
    /// <summary>Whether keys are typed ahead.</summary>
    private protected abstract bool HasKeys { get; }
    private protected abstract string? Failure { get; }
    private protected abstract bool HasEnded { get; }
    private protected abstract bool IsInTitle { get; }
    /// <summary>Whether the arrows mean directions now, so that a gamepad's cross gives them and does not choose a prompt.</summary>
    private protected abstract bool TakesDirections { get; }
    /// <summary>Whether the game asks for a command, where the strip's marker goes back to the last one.</summary>
    private protected virtual bool TakesCommand => false;
    /// <summary>The line of help for a gamepad whose cross gives the arrows.</summary>
    private protected virtual string SteeringHelp => "help-pad-game";
    private protected abstract bool TakesText { get; }
    private protected abstract IEnumerable<Ultima3Choice> Choices(bool capitals);
    /// <summary>The key whose prompt has the focus at first, where that is not the first one: the one that takes what a mark is on.</summary>
    private protected virtual ushort? FirstKey => null;
    /// <summary>A click on the original's screen, in its pixels.</summary>
    private protected abstract void ClickScreen(Point place);
    private protected abstract IEnumerable<(string Label, Action Activate)> SoundOptions();
    /// <summary>Gives the running program the map, or takes it away.</summary>
    private protected abstract void UseAutomap();
    private protected abstract void StopSound();
    private protected abstract IEnumerable<(string Name, Action Start)> Starts();

    /// <summary>What a prompt is called: the game's own words, or those it shares with Ultima III.</summary>
    private protected string Own(string name) =>
        CommandText.GetString(prefix + name) ?? CommandText.GetString("ultima3-" + name) ?? CommandText.GetString(name)!;

    private protected string SwitchLabel(string name, bool isOn) =>
        string.Format(CultureInfo.CurrentCulture, Own(name), Own(isOn ? "on" : "off"));

    /// <summary>Takes this moment's keys and clicks. True while the program goes on.</summary>
    private protected bool PollControls(double seconds)
    {
        controls.Poll(IsActive, HandleKey, HandleAction, Click);
        if (IsActive && !optionsOpen)
        {
            RepeatHeldKey(seconds);
            return true;
        }
        held = null;
        return false;
    }

    private bool HandleKey(Keys key)
    {
        padUsed = false;
        pressed = key;
        if (optionsOpen)
            return false;
        var state = Keyboard.GetState();
        var shift = state.IsKeyDown(Keys.LeftShift) || state.IsKeyDown(Keys.RightShift);
        var alt = state.IsKeyDown(Keys.LeftAlt) || state.IsKeyDown(Keys.RightAlt);
        var control = state.IsKeyDown(Keys.LeftControl) || state.IsKeyDown(Keys.RightControl);
        if (KeyFor(key, shift, control, alt, state) is not { } word)
            return false;
        TypeHeld(word, () => controls.IsDown(key));
        return true;
    }

    private void HandleAction(StartupAction action, bool pad)
    {
        padUsed = pad;
        if (action == StartupAction.Options)
            optionsOpen = !optionsOpen;
        else if (optionsOpen || Failure is not null)
            Navigate(action);
        else if (pad)
            HandlePad(action);
        else if (KeyFor(action) is { } word)
        {
            var key = pressed;
            TypeHeld(word, () => controls.IsDown(key));
        }
    }

    private void HandlePad(StartupAction action)
    {
        var steering = TakesDirections;
        switch (action)
        {
            case StartupAction.Exit when IsInTitle:
                optionsOpen = true;
                break;
            case StartupAction.Previous or StartupAction.Next or StartupAction.Left or StartupAction.Right when !steering:
            case StartupAction.Confirm:
                Navigate(action);
                break;
            case StartupAction.ShopHistoryOlder:
                marker.Move(-1);
                break;
            case StartupAction.Attack:
                marker.Move(1);
                break;
            case StartupAction.Pause:
                Type(SpaceKey);
                break;
            default:
                if (KeyFor(action) is { } key)
                {
                    var button = controls.ButtonFor(action);
                    TypeHeld(key, () => GamePad.GetState(PlayerIndex.One).IsButtonDown(button));
                }
                break;
        }
    }

    private void TypeHeld(ushort key, Func<bool> isDown)
    {
        Type(key);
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
            if (!HasKeys)
                Type(held.Key);
            held = held with { Rest = RepeatInterval };
        }
    }

    /// <summary>Moves among the buttons shown, or presses the one in focus.</summary>
    private void Navigate(StartupAction action)
    {
        switch (action)
        {
            case StartupAction.Confirm or StartupAction.Pass when marker.Index < buttons.Count:
                buttons[marker.Index].Activate();
                break;
            case StartupAction.Left: marker.Move(-1); break;
            case StartupAction.Right: marker.Move(1); break;
            case StartupAction.Previous: MoveFocusByRow(-1); break;
            case StartupAction.Next: MoveFocusByRow(1); break;
            case StartupAction.Exit or StartupAction.Erase: optionsOpen = false; break;
        }
    }

    private void MoveFocusByRow(int by)
    {
        if (marker.Index >= buttons.Count)
            return;
        var from = buttons[marker.Index].Bounds;
        var nearest = buttons.Where(button => button.Bounds.Y == from.Y + by * Ultima3Canvas.RowHeight)
            .MinBy(button => Math.Abs(button.Bounds.Center.X - from.Center.X));
        if (nearest is not null)
            marker.MoveTo(buttons.IndexOf(nearest));
    }

    private void Click(Point point)
    {
        padUsed = false;
        if (buttons.Find(button => button.Bounds.Contains(point)) is { } clicked)
        {
            clicked.Activate();
            return;
        }
        if (optionsOpen || Failure is not null)
            return;
        ClickScreen(new((point.X - Ultima3Canvas.ScreenLeft) / Ultima3Canvas.Scale, point.Y / Ultima3Canvas.Scale));
    }

    /// <summary>Lays out this moment's buttons from left to right and draws them under a line of help.</summary>
    private protected void DrawStrip(Ultima3Canvas target)
    {
        buttons.Clear();
        var first = 0;
        target.ClearStrip();
        target.Text(Help(), StripLeft, Ultima3Canvas.StripTop, new SKColor(170, 170, 170));
        var (x, y) = (StripLeft, Ultima3Canvas.StripTop + Ultima3Canvas.RowHeight);
        if (optionsOpen)
        {
            foreach (var (label, activate) in SoundOptions())
                Add(label, activate);
            Add(SwitchLabel("automap", Automap is not null), () =>
            {
                SwitchAutomap();
                UseAutomap();
            });
            foreach (var option in SharedOption.All)
                Add(option.Label, option.Next);
            Add(Own("back"), () => optionsOpen = false);
            AddStarts();
            Add(Own("quit"), Exit);
        }
        else if (Failure is not null)
            AddStarts();
        else
        {
            foreach (var choice in Choices(capitals))
            {
                if (choice.Key == FirstKey)
                    first = buttons.Count;
                Add(choice.IsNamed ? Own(choice.Label) : choice.Label, () => Type(choice.Key), choice.Key);
            }
            if (TakesText)
                Add(Own("capitals"), () => capitals = !capitals);
            Add(Own("options"), () => optionsOpen = true);
        }
        marker.Offer([.. buttons.Select(button => (button.Label, button.Key))], TakesCommand && !optionsOpen && Failure is null, first);
        for (var index = 0; index < buttons.Count; index++)
            target.Button(buttons[index].Label, buttons[index].Bounds, index == marker.Index);
        target.CommitStrip();

        void AddStarts()
        {
            foreach (var (name, start) in Starts())
                Add(Own(name), () => StartAgain(start));
        }

        void Add(string label, Action activate, ushort? key = null)
        {
            var width = target.ButtonWidth(label);
            if (x + width > Ultima3Canvas.Width)
                (x, y) = (StripLeft, y + Ultima3Canvas.RowHeight);
            buttons.Add(new(label, new(x, y, width, Ultima3Canvas.RowHeight - 2), activate, key));
            x += width + ButtonGap;
        }
    }

    private void StartAgain(Action start)
    {
        StopSound();
        optionsOpen = false;
        marker.Forget();
        start();
    }

    private string Help()
    {
        if (!optionsOpen && Failure is { } failure)
            return string.Format(CultureInfo.CurrentCulture, Own("failed"), failure);
        if (!optionsOpen && HasEnded)
            return Format("ended", StartupAction.Options);
        if (optionsOpen)
            return Format(padUsed ? "help-options-pad" : "help-options", StartupAction.Confirm, StartupAction.Erase);
        if (!padUsed)
            return Format("help-keyboard", StartupAction.Options);
        return TakesDirections
            ? Format(SteeringHelp, StartupAction.ShopHistoryOlder, StartupAction.Attack, StartupAction.Confirm,
                StartupAction.Pause, StartupAction.Exit, StartupAction.Options)
            : Format("help-pad", StartupAction.Confirm, StartupAction.Erase, StartupAction.Pause, StartupAction.Options);
    }

    private string Format(string name, params StartupAction[] actions) => string.Format(CultureInfo.CurrentCulture, Own(name),
        [.. actions.Select(action => padUsed ? controls.PadLabel(action) : controls.KeyboardLabel(action))]);
}
