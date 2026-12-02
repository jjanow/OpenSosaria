namespace OpenSosaria.Core;

/// <summary>Converts an Applesoft string field using the numeric rules of VAL.</summary>
internal static class ApplesoftNumericInput
{
    private const int StoredBits = 32;
    private const int WorkingBits = 40;
    private static readonly double MinimumMagnitude = Math.ScaleB(1, -128);
    private static readonly double OverflowMagnitude = Math.ScaleB(1, 127);

    internal static double Parse(string field)
    {
        var input = field.Replace(" ", "", StringComparison.Ordinal).AsSpan();
        var negative = ConsumeSign(ref input);
        var magnitude = 0d;
        var fractionalDigits = 0;
        var afterPoint = false;

        while (!input.IsEmpty)
        {
            var next = input[0];
            if (char.IsAsciiDigit(next))
            {
                // Applesoft rounds when moving an operand into the arithmetic argument register.
                var shifted = RoundMagnitude(magnitude) * 10;
                magnitude = Quantize(RoundMagnitude(shifted) + (next - '0'), WorkingBits, 0);
                if (afterPoint)
                {
                    fractionalDigits++;
                }
            }
            else if (next == '.' && !afterPoint)
            {
                afterPoint = true;
            }
            else
            {
                break;
            }

            input = input[1..];
        }

        // The ROM keeps the combined decimal scale in a signed byte.
        var scale = unchecked((sbyte)(ReadExponent(input) - fractionalDigits));
        for (var digit = 0; digit < Math.Abs((int)scale); digit++)
        {
            var operand = RoundMagnitude(magnitude);
            magnitude = Quantize(scale < 0 ? operand / 10 : operand * 10, WorkingBits, 0);
        }

        return negative ? -magnitude : magnitude;
    }

    internal static double RoundForStorage(double value) =>
        Math.CopySign(RoundMagnitude(Math.Abs(value)), value);

    internal static double TruncateWorking(double value) =>
        Math.CopySign(Quantize(Math.Abs(value), WorkingBits, 0), value);

    private static bool ConsumeSign(ref ReadOnlySpan<char> input)
    {
        if (input.IsEmpty || input[0] is not ('+' or '-'))
        {
            return false;
        }

        var negative = input[0] == '-';
        input = input[1..];
        return negative;
    }

    private static int ReadExponent(ReadOnlySpan<char> input)
    {
        if (input.IsEmpty || input[0] is not ('E' or 'e'))
        {
            return 0;
        }

        input = input[1..];
        var negative = ConsumeSign(ref input);
        var exponent = 0;
        foreach (var next in input)
        {
            if (!char.IsAsciiDigit(next))
            {
                break;
            }
            if (exponent >= 10)
            {
                // The ROM saturates large negative exponents and signals overflow for positive ones.
                return negative ? -100 : throw new OverflowException();
            }
            exponent = exponent * 10 + (next - '0');
        }

        return negative ? -exponent : exponent;
    }

    private static double RoundMagnitude(double magnitude) => Quantize(magnitude, StoredBits, 0.5);

    private static double Quantize(double magnitude, int bits, double rounding)
    {
        if (magnitude < MinimumMagnitude)
        {
            return 0;
        }

        var shift = bits - 1 - Math.ILogB(magnitude);
        var fraction = Math.Floor(Math.ScaleB(magnitude, shift) + rounding);
        var value = Math.ScaleB(fraction, -shift);
        return value < OverflowMagnitude ? value : throw new OverflowException();
    }
}
