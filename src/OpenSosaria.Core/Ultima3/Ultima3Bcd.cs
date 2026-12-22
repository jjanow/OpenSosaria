namespace OpenSosaria.Core;

/// <summary>The packed decimal arithmetic the records use. Words keep the low pair in the first byte.</summary>
internal static class Ultima3Bcd
{
    public static int ToInt(byte value) => (value >> 4) * 10 + (value & 15);
    public static int ToInt(ushort value) => ToInt((byte)(value >> 8)) * 100 + ToInt((byte)value);
    public static byte ToByte(int value) => (byte)((value / 10 % 10 << 4) | value % 10);
    public static ushort ToWord(int value) => (ushort)(ToByte(value / 100) << 8 | ToByte(value % 100));

    /// <summary>Adds as the processor's ADC and DAA do.</summary>
    public static byte Add(byte left, byte right, ref bool carry)
    {
        var low = (left & 15) + (right & 15) + (carry ? 1 : 0);
        var sum = left + right + (carry ? 1 : 0);
        var binary = sum & 0xFF;
        var over = sum > 0xFF || binary > 0x99;
        if (low > 9)
            sum += 6;
        if (over)
            sum += 0x60;
        carry = over;
        return (byte)sum;
    }

    /// <summary>Subtracts as the processor's SBB and DAS do.</summary>
    public static byte Subtract(byte left, byte right, ref bool borrow)
    {
        var low = (left & 15) - (right & 15) - (borrow ? 1 : 0);
        var difference = left - right - (borrow ? 1 : 0);
        var over = difference < 0 || (difference & 0xFF) > 0x99;
        if (low < 0 || (difference & 15) > 9)
            difference -= 6;
        if (over)
            difference -= 0x60;
        borrow = over;
        return (byte)difference;
    }

    public static ushort Add(ushort left, ushort right, out bool carry)
    {
        carry = false;
        var low = Add((byte)left, (byte)right, ref carry);
        var high = Add((byte)(left >> 8), (byte)(right >> 8), ref carry);
        return (ushort)(high << 8 | low);
    }

    public static ushort Subtract(ushort left, ushort right, out bool borrow)
    {
        borrow = false;
        var low = Subtract((byte)left, (byte)right, ref borrow);
        var high = Subtract((byte)(left >> 8), (byte)(right >> 8), ref borrow);
        return (ushort)(high << 8 | low);
    }

    /// <summary>Adds one, stopping at 99.</summary>
    public static byte Increment(byte value)
    {
        var carry = false;
        var sum = Add(value, 1, ref carry);
        return carry ? (byte)0x99 : sum;
    }
}
