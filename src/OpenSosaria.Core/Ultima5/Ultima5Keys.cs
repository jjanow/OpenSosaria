namespace OpenSosaria.Core;

/// <summary>
/// Keys as the program's keyboard routine gives them (1d5e): a character, or a code with <see cref="Block"/> added for the
/// cursor block and for digits typed with Shift.
/// </summary>
public static class Ultima5Keys
{
    public const ushort Block = 0x100;
    public const ushort Left = Block | 1, Right = Block | 2, Up = Block | 3, Down = Block | 4,
        Home = Block | 0xD3, End = Block | 0xD4, PageUp = Block | 0xD5, PageDown = Block | 0xD6,
        Enter = 0x0D, Escape = 0x1B, Space = 0x20, Backspace = 0x08;


    internal static ushort UpperCase(ushort key) => (byte)key is >= (byte)'a' and <= (byte)'z' ? (ushort)(key - 0x20) : key;
}
