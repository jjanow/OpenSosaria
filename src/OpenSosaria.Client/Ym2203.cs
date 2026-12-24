namespace OpenSosaria.Client;

/// <summary>
/// The YM2203 (OPN) of the PC-9801-26 sound board: three four-operator FM channels and a three-channel SSG with
/// noise and envelope. Written from the chip's public documentation (pc98-audio.md, synthesizer); the FM half is
/// <see cref="OpnChannels"/>. Timers and
/// interrupts belong to whoever drives the chip; the prescaler is fixed at its power-on setting,
/// </summary>
internal sealed class Ym2203
{
    /// <summary>The sound board's chip clock.</summary>
    internal const int ClockRate = 3_993_600;
    /// <summary>Output rate of <see cref="Render"/>, signed 16-bit mono.</summary>
    internal const int SampleRate = 48_000;

    private const int FmClocks = 72;
    private const int SsgClocks = 16;
    // 3,993,600 / 72 to 48,000 is 45 for 52, and 3,993,600 / 16 to 48,000 is 5 for 26. Both filters span 0.58 ms.
    private const int FmUp = 45, FmDown = 52, FmTaps = 32;
    private const int SsgUp = 5, SsgDown = 26, SsgTaps = 144;
    private const double PassBand = 21_000;

    // The board's mix as MAME has it (pc98-audio.md, mix), with a common gain on top. The gain leaves room for one
    // SSG channel at full volume.
    private const float MasterGain = 3f;
    private const float FmGain = MasterGain;
    private const float SsgGain = 9017 * MasterGain;
    // The board's output is coupled through a capacitor; its value is not known. The corner is ours, below hearing.
    private const double CouplingHertz = 10;

    private const int ChannelCount = 3;

    // 1.5 dB for each of the 32 envelope levels. A fixed volume v uses level 2v + 1.
    private static readonly float[] SsgLevels = [0, .. Enumerable.Range(1, 31).Select(level => MathF.Pow(2, (level - 31) / 4f))];

    private readonly byte[] registers = new byte[256];
    private readonly OpnChannels fm = new();
    private readonly PolyphaseResampler fmOutput =
        new(FmUp, FmDown, FmTaps, PassBand * FmClocks / ClockRate);
    private readonly PolyphaseResampler ssgOutput =
        new(SsgUp, SsgDown, SsgTaps, PassBand * SsgClocks / ClockRate);
    private readonly double coupling = Math.Exp(-2 * Math.PI * CouplingHertz / SampleRate);

    private readonly int[] toneCounters = new int[ChannelCount];
    private readonly bool[] toneHigh = new bool[ChannelCount];
    private int noiseCounter;
    private int noiseShift = 1;
    private int ssgEnvelopeCounter;
    private int ssgEnvelopeStep;
    private double coupledInput;
    private double coupledOutput;

    internal Ym2203() => Reset();

    /// <summary>Returns the chip to its power-on state.</summary>
    internal void Reset()
    {
        Array.Clear(registers);
        fm.Reset();
        Array.Clear(toneCounters);
        Array.Clear(toneHigh);
        (noiseCounter, noiseShift, ssgEnvelopeCounter, ssgEnvelopeStep) = (0, 1, 0, 0);
        fmOutput.Clear();
        ssgOutput.Clear();
        (coupledInput, coupledOutput) = (0, 0);
    }

    /// <summary>The last value written to a register.</summary>
    internal byte Read(int register) => registers[register & 0xff];

    /// <summary>Writes a register. It takes effect at the next rendered sample.</summary>
    internal void Write(int register, byte value)
    {
        register &= 0xff;
        registers[register] = value;
        if (register == 0x0d)
            (ssgEnvelopeStep, ssgEnvelopeCounter) = (0, 0);
        else if (register == 0x28)
            fm.Key(value & 3, value >> 4);
        else
            fm.Write(register, value);
    }

    /// <summary>Runs the chip and fills the buffer with the next samples at <see cref="SampleRate"/>.</summary>
    internal void Render(Span<short> samples)
    {
        foreach (ref var sample in samples)
        {
            while (fmOutput.Needed > 0)
                fmOutput.Push(ClockFm());
            while (ssgOutput.Needed > 0)
                ssgOutput.Push(ClockSsg());
            var input = fmOutput.Read() * FmGain + ssgOutput.Read() * SsgGain;
            coupledOutput = input - coupledInput + coupling * coupledOutput;
            coupledInput = input;
            sample = (short)Math.Clamp(Math.Round(coupledOutput), short.MinValue, short.MaxValue);
        }
    }

    private float ClockFm()
    {
        var total = 0;
        foreach (var output in fm.Clock())
            total += output;
        return ToFloatingDac(Math.Clamp(total, short.MinValue, short.MaxValue));
    }

    /// <summary>The external DAC takes a 10-bit mantissa and an exponent, so loud samples lose their low bits.</summary>
    private static int ToFloatingDac(int value)
    {
        var shift = 0;
        while (value >> shift is > 511 or < -512)
            shift++;
        return value >> shift << shift;
    }

    private float ClockSsg()
    {
        for (var index = 0; index < ChannelCount; index++)
        {
            var period = (registers[index * 2 + 1] & 15) << 8 | registers[index * 2];
            if (++toneCounters[index] < period)
                continue;
            toneCounters[index] = 0;
            toneHigh[index] = !toneHigh[index];
        }
        if (++noiseCounter >= 2 * Math.Max(1, registers[6] & 31))
        {
            noiseCounter = 0;
            noiseShift = noiseShift >> 1 | ((noiseShift ^ noiseShift >> 3) & 1) << 16;
        }
        if (++ssgEnvelopeCounter >= (registers[12] << 8 | registers[11]))
        {
            ssgEnvelopeCounter = 0;
            // Both 64-step halves look alike to the repeating shapes, so wrap within the second pair of ramps.
            ssgEnvelopeStep = ssgEnvelopeStep == 127 ? 64 : ssgEnvelopeStep + 1;
        }
        var total = 0f;
        for (var index = 0; index < ChannelCount; index++)
        {
            var mixer = registers[7] >> index;
            if ((toneHigh[index] || (mixer & 1) != 0) && ((noiseShift & 1) != 0 || (mixer & 8) != 0))
            {
                var volume = registers[8 + index];
                total += SsgLevels[(volume & 16) != 0 ? SsgEnvelopeLevel() : (volume & 15) == 0 ? 0 : 2 * (volume & 15) + 1];
            }
        }
        return total;
    }

    private int SsgEnvelopeLevel()
    {
        var shape = registers[13];
        var ramp = ssgEnvelopeStep >> 5;
        var position = ssgEnvelopeStep & 31;
        var (resumes, attack, alternates, holds) =
            ((shape & 8) != 0, (shape & 4) != 0, (shape & 2) != 0, (shape & 1) != 0);
        if (ramp > 0 && !resumes)
            return 0;
        if (ramp > 0 && holds)
            return attack != alternates ? 31 : 0;
        var rising = attack != (alternates && (ramp & 1) != 0);
        return rising ? position : 31 - position;
    }
}
