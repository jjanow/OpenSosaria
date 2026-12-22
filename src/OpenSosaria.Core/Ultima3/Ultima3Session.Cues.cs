namespace OpenSosaria.Core;

/// <summary>The sound numbers the world commands use. Refused is with the shared routines.</summary>
public sealed partial class Ultima3Session
{
    private const byte Unable = 0xFF, Transition = 0xFD, Humming = 0xFC, Shot = 0xFB, Escaped = 0xFA, Lava = 0xF8, Blast = 0xF7,
        Step = 0xF6, Sinking = 0xF4;

    private static ushort Tone(byte pitch, byte length) => (ushort)(length << 8 | pitch);
}
