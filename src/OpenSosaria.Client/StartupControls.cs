using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace OpenSosaria.Client;

internal enum StartupAction
{
    Confirm, Erase, Previous, Next, Left, Right, South, EnterLocation, Pass, Statistics, Pause, Attack, Exit
}

internal sealed class StartupControls
{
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
        [Buttons.Back] = StartupAction.Exit
    };

    private KeyboardState keyboard;
    private GamePadState pad;
    private MouseState mouse;

    internal void Poll(bool active, Action<StartupAction, bool> onAction, Action<Point> onClick)
    {
        var currentKeys = Keyboard.GetState();
        var currentPad = GamePad.GetState(PlayerIndex.One);
        var currentMouse = Mouse.GetState();

        if (active)
        {
            foreach (var (key, action) in KeyboardBindings)
            {
                if (currentKeys.IsKeyDown(key) && keyboard.IsKeyUp(key))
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
