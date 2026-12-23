using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>Turns today's keys into those of the program (1d5e).</summary>
internal static class Ultima5ClientKeys
{
    /// <summary>The numbers' block by digit: the four arrows, and the diagonals that aim in fights.</summary>
    private static readonly ushort?[] block = [null, Ultima5Keys.End, Ultima5Keys.Down, Ultima5Keys.PageDown, Ultima5Keys.Left, null, Ultima5Keys.Right,
        Ultima5Keys.Home, Ultima5Keys.Up, Ultima5Keys.PageUp];

    internal static ushort? ForKey(Keys key, bool shift, bool control, bool alt, bool capsLock, bool numLock)
    {
        switch (key)
        {
            case Keys.Home: return Ultima5Keys.Home;
            case Keys.End: return Ultima5Keys.End;
            case Keys.PageUp: return Ultima5Keys.PageUp;
            case Keys.PageDown: return Ultima5Keys.PageDown;
            // As on a PC, Shift gives the other meaning of the block.
            case >= Keys.NumPad0 and <= Keys.NumPad9 when numLock == shift: return block[key - Keys.NumPad0];
            case >= Keys.A and <= Keys.Z when control: return (ushort)(key - Keys.A + 1);
        }
        return Ultima3Keys.ForKey(key, shift, alt, capsLock) is { } word && (byte)word != 0 ? (byte)word : null;
    }

    internal static ushort? For(StartupAction action) => action switch
    {
        StartupAction.Confirm => Ultima5Keys.Enter,
        StartupAction.Erase => Ultima5Keys.Backspace,
        StartupAction.Previous => Ultima5Keys.Up,
        StartupAction.Next => Ultima5Keys.Down,
        StartupAction.Left => Ultima5Keys.Left,
        StartupAction.Right => Ultima5Keys.Right,
        StartupAction.Pass => Ultima5Keys.Space,
        StartupAction.Exit => Ultima5Keys.Escape,
        _ => null
    };
}
