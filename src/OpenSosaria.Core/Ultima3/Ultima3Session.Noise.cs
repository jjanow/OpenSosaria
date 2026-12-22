namespace OpenSosaria.Core;

/// <summary>The random numbers that noises use. See docs/re/ultima3/combat.md, "Sounds and chance".</summary>
public sealed partial class Ultima3Session
{
    /// <summary>
    /// The program makes its noises from the generator that decides everything else, so a noise that is heard moves
    /// chance on. With the sound off it does not.
    /// </summary>
    private void DrawNoise(byte cue, ushort argument)
    {
        const byte spellNoise = 0xF5, spellPitch = 15;
        var draws = cue switch
        {
            Humming => 128,
            Lava => 160,
            Blast => 255,
            Step => 8,
            spellNoise => (argument & spellPitch) * 2 + 8,
            _ => 0
        };
        for (; draws > 0; draws--)
            Random.Next(byte.MaxValue);
    }
}
