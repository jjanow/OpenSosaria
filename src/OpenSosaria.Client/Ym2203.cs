namespace OpenSosaria.Client;

/// <summary>
/// The YM2203 (OPN) of the PC-9801-26 sound board: three four-operator FM channels and a three-channel SSG with
/// noise and envelope. Written from the chip's public documentation (pc98-audio.md, synthesizer). Timers and
/// interrupts belong to whoever drives the chip; the prescaler is fixed at its power-on setting, and the FM
/// SSG-type envelope (registers 90 to 9E) and CSM mode are not implemented.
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
    private const int OperatorCount = 4;
    private const int Silent = 0x3ff;
    private const int FmChannel3 = 2;

    private enum Stage { Attack, Decay, Sustain, Release }

    private sealed class Operator
    {
        internal int Detune, Multiple, TotalLevel, KeyScale, AttackRate, DecayRate, SustainRate, ReleaseRate, SustainLevel;
        internal int Phase, Step, KeyCode, Attenuation = Silent;
        internal Stage Stage = Stage.Release;
        internal bool Keyed;
    }

    private sealed class Channel
    {
        // In signal order 1 to 4, not register order.
        internal readonly Operator[] Operators = [new(), new(), new(), new()];
        internal int Frequency, Block, Algorithm, Feedback, Last, BeforeLast;
    }

    private static readonly int[] LogSine = [.. Enumerable.Range(0, 256)
        .Select(index => (int)Math.Round(-Math.Log2(Math.Sin((2 * index + 1) * Math.PI / 1024)) * 256))];
    private static readonly int[] Power = [.. Enumerable.Range(0, 256)
        .Select(index => (int)Math.Round(Math.Pow(2, (255 - index) / 256.0) * 1024) << 2)];

    // Detune in phase units for each key code and detune magnitude 1 to 3 (the manual's detune table).
    private static readonly byte[][] DetuneSteps =
    [
        [0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 6, 6, 7, 8, 8, 8, 8],
        [1, 1, 1, 1, 2, 2, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 6, 6, 7, 8, 8, 9, 10, 11, 12, 13, 14, 16, 16, 16, 16],
        [2, 2, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 6, 6, 7, 8, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 20, 22, 22, 22, 22]
    ];

    // Envelope increments over eight steps for the four fractions of a rate.
    private static readonly byte[][] SlowIncrements =
        [[0, 1, 0, 1, 0, 1, 0, 1], [0, 1, 0, 1, 1, 1, 0, 1], [0, 1, 1, 1, 0, 1, 1, 1], [0, 1, 1, 1, 1, 1, 1, 1]];
    private static readonly byte[][] FastIncrements =
        [[1, 1, 1, 1, 1, 1, 1, 1], [1, 1, 1, 2, 1, 1, 1, 2], [1, 2, 1, 2, 1, 2, 1, 2], [1, 2, 2, 2, 1, 2, 2, 2]];

    // 1.5 dB for each of the 32 envelope levels. A fixed volume v uses level 2v + 1.
    private static readonly float[] SsgLevels = [0, .. Enumerable.Range(1, 31).Select(level => MathF.Pow(2, (level - 31) / 4f))];

    private readonly byte[] registers = new byte[256];
    private readonly Channel[] channels = [new(), new(), new()];
    private readonly PolyphaseResampler fmOutput =
        new(FmUp, FmDown, FmTaps, PassBand * FmClocks / ClockRate);
    private readonly PolyphaseResampler ssgOutput =
        new(SsgUp, SsgDown, SsgTaps, PassBand * SsgClocks / ClockRate);
    private readonly double coupling = Math.Exp(-2 * Math.PI * CouplingHertz / SampleRate);
    private int blockLatch;
    private int operatorBlockLatch;
    private int envelopeDivider;
    private int envelopeCounter;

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
        for (var index = 0; index < channels.Length; index++)
            channels[index] = new();
        (blockLatch, operatorBlockLatch, envelopeDivider, envelopeCounter) = (0, 0, 0, 0);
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
        else if (register == 0x27)
            UpdateFrequency(channels[FmChannel3], FmChannel3);
        else if (register == 0x28)
            KeyOperators(value);
        else if (register >= 0x30 && (register & 3) != 3)
            WriteFm(register, value);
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

    private void KeyOperators(byte value)
    {
        if ((value & 3) == 3)
            return;
        var channel = channels[value & 3];
        for (var index = 0; index < OperatorCount; index++)
        {
            var item = channel.Operators[index];
            var keyed = (value & (0x10 << index)) != 0;
            if (keyed == item.Keyed)
                continue;
            item.Keyed = keyed;
            if (!keyed)
            {
                item.Stage = Stage.Release;
                continue;
            }
            item.Phase = 0;
            item.Stage = Stage.Attack;
            if (Rate(item, item.AttackRate) >= 62)
                item.Attenuation = 0;
        }
    }

    private void WriteFm(int register, byte value)
    {
        var number = register & 3;
        var channel = channels[number];
        if (register < 0xa0)
        {
            // Registers run operator 1, 3, 2, 4.
            var item = channel.Operators[(register >> 2 & 3) switch { 1 => 2, 2 => 1, var same => same }];
            switch (register & 0xf0)
            {
                case 0x30:
                    (item.Detune, item.Multiple) = (value >> 4 & 7, value & 15);
                    UpdateFrequency(channel, number);
                    break;
                case 0x40:
                    item.TotalLevel = value & 0x7f;
                    break;
                case 0x50:
                    (item.KeyScale, item.AttackRate) = (value >> 6, value & 31);
                    break;
                case 0x60:
                    item.DecayRate = value & 31;
                    break;
                case 0x70:
                    item.SustainRate = value & 31;
                    break;
                case 0x80:
                    item.SustainLevel = value >> 4 == 15 ? 31 << 5 : value >> 4 << 5;
                    item.ReleaseRate = value & 15;
                    break;
            }
            return;
        }
        switch (register & 0xfc)
        {
            case 0xa0:
                (channel.Frequency, channel.Block) = ((blockLatch & 7) << 8 | value, blockLatch >> 3 & 7);
                UpdateFrequency(channel, number);
                break;
            case 0xa4:
                blockLatch = value;
                break;
            case 0xa8:
                registers[0xac + number] = (byte)operatorBlockLatch;
                UpdateFrequency(channels[FmChannel3], FmChannel3);
                break;
            case 0xac:
                operatorBlockLatch = value;
                break;
            case 0xb0:
                (channel.Algorithm, channel.Feedback) = (value & 7, value >> 3 & 7);
                break;
        }
    }

    private void UpdateFrequency(Channel channel, int number)
    {
        var separate = number == FmChannel3 && (registers[0x27] & 0xc0) != 0;
        for (var index = 0; index < OperatorCount; index++)
        {
            var (frequency, block) = (channel.Frequency, channel.Block);
            if (separate && index < 3)
            {
                // Channel 3's own operator frequencies: operator 1 at A9, 2 at AA, 3 at A8.
                var slot = index switch { 0 => 1, 1 => 2, _ => 0 };
                var high = registers[0xac + slot];
                (frequency, block) = ((high & 7) << 8 | registers[0xa8 + slot], high >> 3 & 7);
            }
            var item = channel.Operators[index];
            var top = frequency >> 7;
            var fraction = (top & 8) != 0 ? 2 | ((top & 7) != 0 ? 1 : 0) : top == 7 ? 1 : 0;
            item.KeyCode = block << 2 | fraction;
            var step = frequency << block >> 1;
            if ((item.Detune & 3) != 0)
            {
                int detune = DetuneSteps[(item.Detune & 3) - 1][item.KeyCode];
                step += (item.Detune & 4) != 0 ? -detune : detune;
            }
            step &= 0x1ffff;
            item.Step = item.Multiple == 0 ? step >> 1 : step * item.Multiple;
        }
    }

    private static int Rate(Operator item, int rate) =>
        rate == 0 ? 0 : Math.Min(63, 2 * rate + (item.KeyCode >> (3 - item.KeyScale)));

    private float ClockFm()
    {
        if (++envelopeDivider == 3)
        {
            envelopeDivider = 0;
            envelopeCounter++;
            foreach (var channel in channels)
                foreach (var item in channel.Operators)
                    ClockEnvelope(item);
        }
        var total = 0;
        foreach (var channel in channels)
            total += ClockChannel(channel);
        return ToFloatingDac(Math.Clamp(total, short.MinValue, short.MaxValue));
    }

    private void ClockEnvelope(Operator item)
    {
        if (item.Stage == Stage.Attack && item.Attenuation == 0)
            item.Stage = Stage.Decay;
        if (item.Stage == Stage.Decay && item.Attenuation >= item.SustainLevel)
            item.Stage = Stage.Sustain;
        var rate = item.Stage switch
        {
            Stage.Attack => Rate(item, item.AttackRate),
            Stage.Decay => Rate(item, item.DecayRate),
            Stage.Sustain => Rate(item, item.SustainRate),
            _ => Rate(item, 2 * item.ReleaseRate + 1)
        };
        var increment = Increment(rate);
        if (increment == 0)
            return;
        if (item.Stage != Stage.Attack)
            item.Attenuation = Math.Min(Silent, item.Attenuation + increment);
        else if (rate < 62)
            item.Attenuation += ~item.Attenuation * increment >> 4;
    }

    private int Increment(int rate)
    {
        if (rate < 2)
            return 0;
        var group = rate >> 2;
        var shift = Math.Max(0, 11 - group);
        if ((envelopeCounter & ((1 << shift) - 1)) != 0)
            return 0;
        var step = envelopeCounter >> shift & 7;
        return group switch
        {
            // The slowest rates have only two of the four fractions.
            < 2 => SlowIncrements[group == 0 ? 0 : rate & 2][step],
            < 12 => SlowIncrements[rate & 3][step],
            15 => 8,
            _ => FastIncrements[rate & 3][step] << (group - 12)
        };
    }

    private static int ClockChannel(Channel channel)
    {
        var (first, second, third, fourth) =
            (channel.Operators[0], channel.Operators[1], channel.Operators[2], channel.Operators[3]);
        var one = Output(first, channel.Feedback == 0 ? 0 : channel.Last + channel.BeforeLast >> (10 - channel.Feedback));
        (channel.BeforeLast, channel.Last) = (channel.Last, one);
        int two, three;
        switch (channel.Algorithm)
        {
            case 0:
                return Output(fourth, Output(third, Output(second, one >> 1) >> 1) >> 1);
            case 1:
                return Output(fourth, Output(third, one + Output(second, 0) >> 1) >> 1);
            case 2:
                return Output(fourth, one + Output(third, Output(second, 0) >> 1) >> 1);
            case 3:
                return Output(fourth, Output(second, one >> 1) + Output(third, 0) >> 1);
            case 4:
                two = Output(second, one >> 1);
                return two + Output(fourth, Output(third, 0) >> 1);
            case 5:
                (two, three) = (Output(second, one >> 1), Output(third, one >> 1));
                return two + three + Output(fourth, one >> 1);
            case 6:
                (two, three) = (Output(second, one >> 1), Output(third, 0));
                return two + three + Output(fourth, 0);
            default:
                (two, three) = (Output(second, 0), Output(third, 0));
                return one + two + three + Output(fourth, 0);
        }
    }

    /// <summary>One operator's 14-bit output for this sample. Modulation is in 1/1024 of a cycle.</summary>
    private static int Output(Operator item, int modulation)
    {
        var phase = (item.Phase >> 10) + modulation;
        item.Phase = item.Phase + item.Step & 0xfffff;
        var attenuation = item.Attenuation + (item.TotalLevel << 3);
        if (attenuation >= Silent)
            return 0;
        var index = (phase & 0x100) != 0 ? ~phase & 0xff : phase & 0xff;
        var level = LogSine[index] + (attenuation << 2);
        var value = Power[level & 0xff] >> (level >> 8);
        return (phase & 0x200) != 0 ? -value : value;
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
