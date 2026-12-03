using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal static class Apple2Bell
{
    internal const int SampleRate = 48_000;
    private const int CpuFrequency = 1_021_800;
    private const int HalfPeriodCycles = 546;
    private const int ToneCycles = 192 * HalfPeriodCycles;
    private const int BellSpacingCycles = 116_109;
    private const int CharacterCycles = 163;
    private const short Amplitude = 4096;

    internal static byte[]? Synthesize(IReadOnlyList<ModuleTextToken> tokens)
    {
        List<int>? starts = null;
        var next = 0;
        foreach (var token in tokens)
        {
            if (token is ModuleTextToken.Control { Id: "bell" })
            {
                (starts ??= []).Add(next);
                next += BellSpacingCycles;
            }
            else if (starts is not null && token is ModuleTextToken.Text text)
            {
                next += text.Value.Length * CharacterCycles;
            }
        }
        if (starts is null)
            return null;

        var pcm = new byte[Samples(starts[^1] + BellSpacingCycles) * sizeof(short)];
        foreach (var start in starts)
        {
            var firstSample = Samples(start);
            var end = Samples(start + ToneCycles);
            for (var sample = firstSample; sample < end; sample++)
            {
                var halfPeriod = (long)(sample - firstSample) * CpuFrequency / (SampleRate * HalfPeriodCycles);
                var value = halfPeriod % 2 == 0 ? Amplitude : (short)-Amplitude;
                BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(sample * sizeof(short)), value);
            }
        }
        return pcm;
    }

    private static int Samples(int cycles) => (int)Math.Round((double)cycles * SampleRate / CpuFrequency);
}
