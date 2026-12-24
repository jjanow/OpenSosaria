namespace OpenSosaria.Client;

/// <summary>
/// Three four-operator FM channels of Yamaha's OPN family, of which the YM2203 has one set and the YM2612 two. Written from the
/// chips' public documentation (docs/re/ultima2/pc98-audio.md, synthesizer). The SSG-type envelope (registers 90 to 9E), the slow
/// oscillator of the later chips and CSM mode are not implemented: no game here uses them.
/// </summary>
internal sealed class OpnChannels
{
    internal const int Count = 3;
    private const int OperatorCount = 4;
    private const int Silent = 0x3ff;
    private const int ThirdChannel = 2;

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

    private readonly Channel[] channels = [new(), new(), new()];
    private readonly int[] outputs = new int[Count], operatorBlocks = new int[Count], operatorFrequencies = new int[Count];
    private int blockLatch, operatorBlockLatch, envelopeDivider, envelopeCounter;
    private bool isThirdSeparate;

    /// <summary>Returns to the power-on state.</summary>
    internal void Reset()
    {
        for (var index = 0; index < channels.Length; index++)
            channels[index] = new();
        Array.Clear(operatorBlocks);
        Array.Clear(operatorFrequencies);
        (blockLatch, operatorBlockLatch, envelopeDivider, envelopeCounter, isThirdSeparate) = (0, 0, 0, 0, false);
    }

    /// <summary>Presses and lets go a channel's operators, a bit each. Channel 3 does not exist.</summary>
    internal void Key(int number, int operators)
    {
        if (number >= Count)
            return;
        var channel = channels[number];
        for (var index = 0; index < OperatorCount; index++)
        {
            var item = channel.Operators[index];
            var keyed = (operators >> index & 1) != 0;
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

    /// <summary>Writes a register from 27 to B2. Others are not of these channels.</summary>
    internal void Write(int register, byte value)
    {
        if (register == 0x27)
        {
            isThirdSeparate = (value & 0xc0) != 0;
            UpdateFrequency(channels[ThirdChannel], ThirdChannel);
            return;
        }
        var number = register & 3;
        if (register is < 0x30 or > 0xff || number >= Count)
            return;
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
                operatorBlocks[number] = operatorBlockLatch;
                operatorFrequencies[number] = value;
                UpdateFrequency(channels[ThirdChannel], ThirdChannel);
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
        var separate = number == ThirdChannel && isThirdSeparate;
        for (var index = 0; index < OperatorCount; index++)
        {
            var (frequency, block) = (channel.Frequency, channel.Block);
            if (separate && index < 3)
            {
                // Channel 3's own operator frequencies: operator 1 at A9, 2 at AA, 3 at A8.
                var slot = index switch { 0 => 1, 1 => 2, _ => 0 };
                var high = operatorBlocks[slot];
                (frequency, block) = ((high & 7) << 8 | operatorFrequencies[slot], high >> 3 & 7);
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

    /// <summary>The channels' next samples, of 14 bits.</summary>
    internal ReadOnlySpan<int> Clock()
    {
        if (++envelopeDivider == 3)
        {
            envelopeDivider = 0;
            envelopeCounter++;
            foreach (var channel in channels)
                foreach (var item in channel.Operators)
                    ClockEnvelope(item);
        }
        for (var index = 0; index < Count; index++)
            outputs[index] = ClockChannel(channels[index]);
        return outputs;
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
}
