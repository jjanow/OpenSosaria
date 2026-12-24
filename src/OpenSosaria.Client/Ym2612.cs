namespace OpenSosaria.Client;

/// <summary>
/// The YM2612 (OPN2) of the FM Towns: six four-operator FM channels, each on the left, the right or both. Written from the chip's
/// public documentation. Its timers belong to whoever drives it. The slow oscillator, the sample channel and the SSG-type
/// envelope are not implemented: Ultima V never switches them on (docs/re/ultima5/fmtowns-audio.md, chips).
/// </summary>
internal sealed class Ym2612
{
    internal const int ChannelCount = 2 * OpnChannels.Count;
    /// <summary>The machine's chip clock, and how many of its clocks a sample takes.</summary>
    internal const int ClockRate = 8_000_000, ClocksPerSample = 144;
    private const int KeyRegister = 0x28, ModeRegister = 0x27, FirstPan = 0xB4, LastPan = 0xB6, Left = 0x80, Right = 0x40;
    /// <summary>The chip's converter takes the upper nine bits of a channel's fourteen.</summary>
    private const int ConverterStep = 32;

    private readonly OpnChannels[] banks = [new(), new()];
    private readonly byte[] pans = new byte[ChannelCount];

    internal Ym2612() => Array.Fill(pans, (byte)(Left | Right));

    /// <summary>Writes a register of the first or the second three channels. The keys of all six are in the first.</summary>
    internal void Write(int bank, int register, byte value)
    {
        const int secondBankKeys = 4, operatorShift = 4;
        if (register == KeyRegister && bank == 0)
            banks[(value & secondBankKeys) != 0 ? 1 : 0].Key(value & 3, value >> operatorShift);
        else if (register is >= FirstPan and <= LastPan)
            pans[bank * OpnChannels.Count + register - FirstPan] = value;
        else if (register != ModeRegister || bank == 0)
            banks[bank].Write(register, value);
    }

    /// <summary>The next sample of both sides.</summary>
    internal (int Left, int Right) Clock()
    {
        int left = 0, right = 0, channel = 0;
        foreach (var bank in banks)
            foreach (var output in bank.Clock())
            {
                var heard = output & -ConverterStep;
                if ((pans[channel] & Left) != 0)
                    left += heard;
                if ((pans[channel++] & Right) != 0)
                    right += heard;
            }
        return (left, right);
    }
}
