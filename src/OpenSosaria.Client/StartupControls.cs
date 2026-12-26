using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace OpenSosaria.Client;

internal enum StartupAction
{
    Confirm, Erase, Previous, Next, Left, Right, South, EnterLocation, Pass, Statistics, Pause, Attack,
    ShopHistoryOlder, ShopHistoryNewer, Options, Exit, Map
}

internal sealed class StartupControls
{
    internal static readonly Keys[] ShopKeys = [Keys.F, Keys.R, Keys.A, Keys.S, Keys.B, Keys.M, Keys.Q];
    internal static readonly Keys[] WeaponKeys = [Keys.H, Keys.R, Keys.A, Keys.S, Keys.B, Keys.M];
    internal static readonly Keys[] AxeModeKeys = [Keys.S, Keys.T];

    internal Dictionary<Keys, StartupAction> KeyboardBindings { get; } = new()
    {
        [Keys.Enter] = StartupAction.Confirm,
        [Keys.Back] = StartupAction.Erase,
        [Keys.Up] = StartupAction.Previous,
        [Keys.Down] = StartupAction.Next,
        [Keys.Left] = StartupAction.Left,
        [Keys.Right] = StartupAction.Right,
        [Keys.OemQuestion] = StartupAction.South,
        [Keys.X] = StartupAction.EnterLocation,
        [Keys.Space] = StartupAction.Pass,
        [Keys.S] = StartupAction.Statistics,
        [Keys.P] = StartupAction.Pause,
        [Keys.A] = StartupAction.Attack,
        [Keys.PageUp] = StartupAction.ShopHistoryOlder,
        [Keys.PageDown] = StartupAction.ShopHistoryNewer,
        [Keys.F1] = StartupAction.Options,
        [Keys.Escape] = StartupAction.Exit
    };

    private static readonly Dictionary<Buttons, StartupAction> UsualPad = new()
    {
        [Buttons.A] = StartupAction.Confirm,
        [Buttons.B] = StartupAction.Erase,
        [Buttons.DPadUp] = StartupAction.Previous,
        [Buttons.DPadDown] = StartupAction.Next,
        [Buttons.DPadLeft] = StartupAction.Left,
        [Buttons.DPadRight] = StartupAction.Right,
        [Buttons.X] = StartupAction.Statistics,
        [Buttons.Y] = StartupAction.Pause,
        [Buttons.RightShoulder] = StartupAction.Attack,
        [Buttons.LeftShoulder] = StartupAction.ShopHistoryOlder,
        [Buttons.Start] = StartupAction.Options,
        [Buttons.Back] = StartupAction.Exit
    };

    internal Dictionary<Buttons, StartupAction> PadBindings { get; } = new(UsualPad);

    /// <summary>The actions whose key the player can choose. The letters are the games' own commands and stay.</summary>
    internal static readonly StartupAction[] KeyActions =
    [
        StartupAction.Previous, StartupAction.Next, StartupAction.Left, StartupAction.Right, StartupAction.Confirm,
        StartupAction.Erase, StartupAction.Exit, StartupAction.Pass, StartupAction.ShopHistoryOlder,
        StartupAction.ShopHistoryNewer, StartupAction.Options, StartupAction.Map
    ];

    /// <summary>The actions whose button the player can choose.</summary>
    internal static readonly StartupAction[] PadActions =
    [
        StartupAction.Previous, StartupAction.Next, StartupAction.Left, StartupAction.Right, StartupAction.Confirm,
        StartupAction.Erase, StartupAction.Exit, StartupAction.Pause, StartupAction.Statistics, StartupAction.ShopHistoryOlder,
        StartupAction.Attack, StartupAction.Options, StartupAction.Map
    ];

    /// <summary>The key the player presses for a key the games know, where they differ.</summary>
    private readonly Dictionary<Keys, Keys> chosenKeys = [];
    /// <summary>The key the games are told of for one that is pressed. Null for a key that has lost its work.</summary>
    private readonly Dictionary<Keys, Keys?> knownKeys = [];
    private readonly ClientSettings settings;
    private bool hasMap;
    /// <summary>
    /// Whether the map has its key and button. They never reach a game. Without a map they are as free as they always were, and
    /// what the player chose for the map is passed over.
    /// </summary>
    internal bool HasMap
    {
        get => hasMap;
        set
        {
            if (hasMap == value)
                return;
            hasMap = value;
            Reset(settings);
        }
    }
    private const Keys UsualMapKey = Keys.F2;
    private const Buttons UsualMapButton = Buttons.LeftTrigger;
    private IEnumerable<StartupAction> ChosenByKey => KeyActions.Where(action => hasMap || action != StartupAction.Map);

    private KeyboardState keyboard;
    private GamePadState pad;
    private MouseState mouse;

    internal StartupControls() : this(new()) { }

    /// <summary>The usual keys and buttons, changed as the player's settings say. What cannot be used in them is passed over.</summary>
    internal StartupControls(ClientSettings settings)
    {
        this.settings = settings;
        Reset(settings);
    }

    /// <summary>Goes back to the usual keys and buttons, changed as the settings say.</summary>
    internal void Reset(ClientSettings settings)
    {
        chosenKeys.Clear();
        knownKeys.Clear();
        PadBindings.Clear();
        foreach (var (button, action) in UsualPad)
            PadBindings.Add(button, action);
        if (hasMap)
            PadBindings.Add(UsualMapButton, StartupAction.Map);
        foreach (var action in ChosenByKey)
            if (settings.Keyboard.TryGetValue(action.ToString(), out var name) && Enum.TryParse<Keys>(name, out var key))
                ChooseKey(action, key);
        foreach (var (name, buttonName) in settings.Gamepad)
            if (Enum.TryParse<StartupAction>(name, out var action) && Enum.TryParse<Buttons>(buttonName, out var button))
                ChooseButton(action, button);
    }

    /// <summary>Writes the keys and buttons that are not the usual ones into the settings.</summary>
    internal void Keep(ClientSettings settings)
    {
        settings.Keyboard.Clear();
        foreach (var action in ChosenByKey.Where(action => KeyFor(action) != UsualKey(action)))
            settings.Keyboard.Add(action.ToString(), KeyFor(action).ToString());
        settings.Gamepad.Clear();
        foreach (var (button, action) in PadBindings.Where(binding => !UsualPad.Contains(binding) && binding is not { Key: UsualMapButton, Value: StartupAction.Map }))
            settings.Gamepad.Add(action.ToString(), button.ToString());
    }

    /// <summary>Turns a point of the window into one of the game's picture, or null outside it.</summary>
    internal Func<Point, Point?> ToPicture { get; init; } = point => point;

    /// <summary>
    /// Whether a key can stand for an action. A key that types something is needed for the games' commands and for names,
    /// but for the number pad's; others belong to the keyboard or to the window.
    /// </summary>
    internal static bool CanChoose(Keys key) => key switch
    {
        Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Enter or Keys.Back or Keys.Escape or Keys.Space or Keys.PageUp or
            Keys.PageDown or Keys.Home or Keys.End or Keys.Insert or Keys.Delete or Keys.Tab => true,
        >= Keys.NumPad0 and <= Keys.NumPad9 => true,
        Keys.Decimal or Keys.Add or Keys.Subtract or Keys.Multiply or Keys.Divide => true,
        ScaledGame.FullScreenKey or ScaledGame.LeaveKey => false,
        >= Keys.F1 and <= Keys.F24 => true,
        _ => false
    };

    /// <summary>Gives an action a key. An action that had it gets the one that is free now.</summary>
    internal bool ChooseKey(StartupAction action, Keys key)
    {
        if (!CanChoose(key) || !ChosenByKey.Contains(action))
            return false;
        var mine = KeyFor(action);
        foreach (var other in ChosenByKey)
            if (other != action && KeyFor(other) == key)
                chosenKeys[UsualKey(other)] = mine;
        chosenKeys[UsualKey(action)] = key;

        knownKeys.Clear();
        foreach (var (usual, _) in chosenKeys)
            // The space bar also types a space.
            if (usual != Keys.Space)
                knownKeys[usual] = null;
        foreach (var (usual, chosen) in chosenKeys)
            knownKeys[chosen] = usual;
        return true;
    }

    /// <summary>Gives an action a button of the gamepad. An action that had it gets the one that is free now.</summary>
    internal bool ChooseButton(StartupAction action, Buttons button)
    {
        if (!PadBindings.ContainsValue(action) || !PadButtons.Contains(button))
            return false;
        var mine = ButtonFor(action);
        PadBindings.Remove(mine);
        if (PadBindings.Remove(button, out var other))
            PadBindings.Add(mine, other);
        PadBindings.Add(button, action);
        return true;
    }

    /// <summary>The buttons that can stand for an action.</summary>
    internal static readonly Buttons[] PadButtons =
    [
        Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.DPadUp, Buttons.DPadDown, Buttons.DPadLeft, Buttons.DPadRight,
        Buttons.LeftShoulder, Buttons.RightShoulder, Buttons.LeftTrigger, Buttons.RightTrigger, Buttons.LeftStick, Buttons.RightStick,
        Buttons.LeftThumbstickUp, Buttons.LeftThumbstickDown, Buttons.LeftThumbstickLeft, Buttons.LeftThumbstickRight,
        Buttons.Start, Buttons.Back
    ];

    internal Buttons ButtonFor(StartupAction action) => PadBindings.First(binding => binding.Value == action).Key;
    internal Keys KeyFor(StartupAction action) => chosenKeys.GetValueOrDefault(UsualKey(action), UsualKey(action));
    private Keys UsualKey(StartupAction action) => action == StartupAction.Map ? UsualMapKey : KeyboardBindings.First(binding => binding.Value == action).Key;

    /// <summary>The key the games are told of for a pressed one, or null for none.</summary>
    internal Keys? Known(Keys pressed) => knownKeys.TryGetValue(pressed, out var known) ? known : pressed;

    /// <summary>Whether a key as the games know it is down.</summary>
    internal bool IsDown(Keys known) => Keyboard.GetState().GetPressedKeys().Any(key => Known(key) == known);

    /// <summary>
    /// Whether a character that the window reports was meant to be typed. A key of the number pad that stands for an action also
    /// types its digit.
    /// </summary>
    internal bool Types() => knownKeys.Count == 0 || !Keyboard.GetState().GetPressedKeys()
        .Any(key => key is >= Keys.NumPad0 and <= Keys.Divide && knownKeys.ContainsKey(key));

    /// <summary>Whether Control was down when the keys now being handled were pressed.</summary>
    internal bool ControlDown { get; private set; }

    internal string KeyboardLabel(StartupAction action) => Label(KeyFor(action));
    internal string PadLabel(StartupAction action) => Label(ButtonFor(action));

    internal static string Label(Keys key) => key switch
    {
        Keys.PageUp => "PgUp",
        Keys.PageDown => "PgDn",
        Keys.Back => "Backspace",
        _ => key.ToString()
    };

    internal static string Label(Buttons button) => button switch
    {
        Buttons.LeftTrigger => "LT",
        Buttons.RightTrigger => "RT",
        Buttons.LeftShoulder => "LB",
        Buttons.RightShoulder => "RB",
        Buttons.DPadUp => "D-pad up",
        Buttons.DPadDown => "D-pad down",
        Buttons.DPadLeft => "D-pad left",
        Buttons.DPadRight => "D-pad right",
        _ => button.ToString()
    };

    internal void Poll(bool active, Func<Keys, bool> onKey, Action<StartupAction, bool> onAction, Action<Point> onClick)
    {
        var currentKeys = Keyboard.GetState();
        var currentPad = GamePad.GetState(PlayerIndex.One);
        var currentMouse = Mouse.GetState();
        ControlDown = currentKeys.IsKeyDown(Keys.LeftControl) || currentKeys.IsKeyDown(Keys.RightControl);

        if (active)
        {
            foreach (var key in currentKeys.GetPressedKeys())
            {
                if (key is not (ScaledGame.FullScreenKey or ScaledGame.LeaveKey) && keyboard.IsKeyUp(key) && Known(key) is { } known &&
                    !(hasMap && known == UsualMapKey) && !onKey(known) &&
                    KeyboardBindings.TryGetValue(known, out var action))
                    onAction(action, false);
            }
            foreach (var (button, action) in PadBindings.ToArray())
            {
                if (action != StartupAction.Map && currentPad.IsButtonDown(button) && pad.IsButtonUp(button))
                    onAction(action, true);
            }
            if (currentMouse.LeftButton == ButtonState.Pressed && mouse.LeftButton == ButtonState.Released &&
                ToPicture(currentMouse.Position) is { } point)
                onClick(point);
        }

        keyboard = currentKeys;
        pad = currentPad;
        mouse = currentMouse;
    }
}
