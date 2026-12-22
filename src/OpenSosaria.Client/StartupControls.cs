using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace OpenSosaria.Client;

internal enum StartupAction
{
    Confirm, Erase, Previous, Next, Left, Right, South, EnterLocation, Pass, Statistics, Pause, Attack,
    ShopHistoryOlder, ShopHistoryNewer, Options, Exit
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

    internal Dictionary<Buttons, StartupAction> PadBindings { get; } = new()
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

    private KeyboardState keyboard;
    private GamePadState pad;
    private MouseState mouse;

    /// <summary>Whether Control was down when the keys now being handled were pressed.</summary>
    internal bool ControlDown { get; private set; }

    internal string KeyboardLabel(StartupAction action) => KeyboardBindings.First(binding => binding.Value == action).Key switch
    {
        Keys.PageUp => "PgUp",
        Keys.PageDown => "PgDn",
        var key => key.ToString()
    };

    internal string PadLabel(StartupAction action) => PadBindings.First(binding => binding.Value == action).Key switch
    {
        Buttons.LeftShoulder => "LB",
        Buttons.RightShoulder => "RB",
        var button => button.ToString()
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
                if (keyboard.IsKeyUp(key) && !onKey(key) && KeyboardBindings.TryGetValue(key, out var action))
                    onAction(action, false);
            }
            foreach (var (button, action) in PadBindings)
            {
                if (currentPad.IsButtonDown(button) && pad.IsButtonUp(button))
                    onAction(action, true);
            }
            if (currentMouse.LeftButton == ButtonState.Pressed && mouse.LeftButton == ButtonState.Released)
                onClick(currentMouse.Position);
        }

        keyboard = currentKeys;
        pad = currentPad;
        mouse = currentMouse;
    }
}
