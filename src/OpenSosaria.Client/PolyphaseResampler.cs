using System.Numerics;

namespace OpenSosaria.Client;

/// <summary>
/// Streaming rational-rate converter: <c>up</c> output samples for every <c>down</c> input samples, through a
/// Kaiser-windowed low-pass filter. The filter is causal, so output lags by half its length.
/// </summary>
internal sealed class PolyphaseResampler
{
    private const double KaiserBeta = 8;
    private readonly int up;
    private readonly int down;
    private readonly int taps;
    private readonly float[] coefficients;
    private readonly float[] history;
    private int newest;
    private int phase;

    /// <param name="taps">Filter length in input samples.</param>
    /// <param name="cutoff">The -6 dB point as a fraction of the input rate.</param>
    internal PolyphaseResampler(int up, int down, int taps, double cutoff)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(up);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(down);
        ArgumentOutOfRangeException.ThrowIfLessThan(taps, 2);
        (this.up, this.down, this.taps) = (up, down, taps);
        coefficients = new float[up * taps];
        history = new float[taps * 2];
        var centre = taps / 2.0;
        for (var fraction = 0; fraction < up; fraction++)
        {
            var row = new double[taps];
            for (var tap = 0; tap < taps; tap++)
            {
                // Tap 0 weighs the newest input sample.
                var distance = tap + (double)fraction / up - centre;
                var window = distance / centre;
                row[tap] = Math.Abs(window) > 1 ? 0
                    : Sinc(2 * cutoff * distance) * Bessel(KaiserBeta * Math.Sqrt(1 - window * window));
            }
            var sum = row.Sum();
            for (var tap = 0; tap < taps; tap++)
                coefficients[fraction * taps + tap] = (float)(row[tap] / sum);
        }
    }

    /// <summary>Input samples to push before the next <see cref="Read"/>.</summary>
    internal int Needed => phase / up;

    internal void Push(float sample)
    {
        newest = newest == 0 ? taps - 1 : newest - 1;
        history[newest] = history[newest + taps] = sample;
        phase -= up;
    }

    internal float Read()
    {
        var weights = coefficients.AsSpan(phase * taps, taps);
        var total = 0f;
        var samples = history.AsSpan(newest, taps);
        var tap = 0;
        for (; tap <= taps - Vector<float>.Count; tap += Vector<float>.Count)
            total += Vector.Dot(new(weights[tap..]), new Vector<float>(samples[tap..]));
        for (; tap < taps; tap++)
            total += weights[tap] * samples[tap];
        phase += down;
        return total;
    }

    internal void Clear()
    {
        Array.Clear(history);
        (newest, phase) = (0, 0);
    }

    private static double Sinc(double x) => x == 0 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x);

    private static double Bessel(double x)
    {
        double sum = 1, term = 1;
        for (var k = 1; k < 32; k++)
        {
            term *= x / (2 * k) * (x / (2 * k));
            sum += term;
        }
        return sum;
    }
}
