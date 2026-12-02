using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace OpenSosaria.Client;

internal enum StartupAction { Confirm, Erase, Previous, Next, Exit }

internal sealed class StartupControls
{
    internal Dictionary<Keys, StartupAction> KeyboardBindings { get; } = new()
    {
        [Keys.Enter] = StartupAction.Confirm,
        [Keys.Back] = StartupAction.Erase,
        [Keys.Up] = StartupAction.Previous,
        [Keys.Down] = StartupAction.Next,
        [Keys.Escape] = StartupAction.Exit
    };

    internal Dictionary<Buttons, StartupAction> PadBindings { get; } = new()
    {
        [Buttons.A] = StartupAction.Confirm,
        [Buttons.B] = StartupAction.Erase,
        [Buttons.DPadUp] = StartupAction.Previous,
        [Buttons.DPadDown] = StartupAction.Next,
        [Buttons.DPadLeft] = StartupAction.Previous,
        [Buttons.DPadRight] = StartupAction.Next,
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
