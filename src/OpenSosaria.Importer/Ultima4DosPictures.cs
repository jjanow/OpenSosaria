using OpenSosaria.Data;

namespace OpenSosaria.Importer;

/// <summary>Turns the EGA art of the Origin DOS edition into palette indices. See docs/re/ultima4/dos-formats.md, "Pictures".</summary>
internal static class Ultima4DosPictures
{
    private const int ScreenBytes = Ultima4DosFiles.ScreenWidth * Ultima4DosFiles.ScreenHeight / 2;
    private const byte RunMark = 2;

    internal static byte[] Decode(Ultima4DosFile file, ReadOnlySpan<byte> content) => file.IsCga ? Ultima4CgaPictures.Decode(file, content) : file.Kind switch
    {
        Ultima4DosFileKind.Tiles or Ultima4DosFileKind.Font => Nibbles(content),
        Ultima4DosFileKind.Picture => Nibbles(Screen(file, content)),
        _ => throw new ArgumentException($"{file.Name} holds no art.", nameof(file))
    };

    private static byte[] Screen(Ultima4DosFile file, ReadOnlySpan<byte> content)
    {
        var bytes = file.IsPacked ? Unpack(content) : ExpandRuns(content);
        return bytes.Length == ScreenBytes ? bytes :
            throw new InvalidDataException($"{file.Name} must hold {ScreenBytes} bytes of picture; found {bytes.Length}.");
    }

    /// <summary>Two pixels a byte, the left one in the high half.</summary>
    internal static byte[] Nibbles(ReadOnlySpan<byte> bytes)
    {
        var pixels = new byte[bytes.Length * 2];
        for (var i = 0; i < bytes.Length; i++)
            (pixels[i * 2], pixels[i * 2 + 1]) = ((byte)(bytes[i] >> 4), (byte)(bytes[i] & 15));
        return pixels;
    }

    /// <summary>A mark, a count and a value stand for a run. Any other byte stands for itself.</summary>
    internal static byte[] ExpandRuns(ReadOnlySpan<byte> content)
    {
        var result = new List<byte>(ScreenBytes);
        for (var i = 0; i < content.Length; i++)
        {
            if (content[i] != RunMark)
            {
                result.Add(content[i]);
                continue;
            }
            if (i + 2 >= content.Length || content[i + 1] == 0)
                throw new InvalidDataException("A run in a picture is not complete.");
            result.AddRange(Enumerable.Repeat(content[i + 2], content[i + 1]));
            i += 2;
        }
        return [.. result];
    }

    private const int Codes = 4096, FirstPair = 256, PairsBeforeClear = 0xCCC, PlaceStep = 0x1FD;

    /// <summary>
    /// Text packed with codes of twelve bits. A code below 256 is a byte. Any other is a place in a table of pairs, of an
    /// earlier code and a byte. The place of a new pair is found by hashing it, so both sides must hash alike.
    /// </summary>
    internal static byte[] Unpack(ReadOnlySpan<byte> content)
    {
        var codes = new Queue<int>();
        for (var i = 0; i + 1 < content.Length; i += 3)
        {
            codes.Enqueue(content[i] << 4 | content[i + 1] >> 4);
            if (i + 2 < content.Length)
                codes.Enqueue((content[i + 1] & 15) << 8 | content[i + 2]);
        }
        var result = new List<byte>(ScreenBytes);
        var before = new int[Codes];
        var last = new byte[Codes];
        var used = new bool[Codes];
        var spelled = new Stack<byte>();
        while (codes.TryDequeue(out var previous))
        {
            // The table is empty here: at the start, and each time it has become too full.
            Array.Clear(used);
            var first = Literal(previous);
            result.Add(first);
            for (var pairs = 0; pairs <= PairsBeforeClear && codes.TryDequeue(out var code); pairs++)
            {
                var at = code;
                if (code >= FirstPair && !used[code])
                {
                    // The pair about to be added: the previous code and its own first byte.
                    spelled.Push(first);
                    at = previous;
                }
                for (; at >= FirstPair; at = before[at])
                    spelled.Push(used[at] ? last[at] : throw new InvalidDataException("A picture uses a code it has not made."));
                first = (byte)at;
                result.Add(first);
                while (spelled.TryPop(out var value))
                    result.Add(value);
                var place = Place(previous, first);
                (before[place], last[place], used[place]) = (previous, first, true);
                previous = code;
            }
        }
        return [.. result];

        static byte Literal(int code) => code < FirstPair ? (byte)code :
            throw new InvalidDataException("A packed picture must begin with a byte.");

        int Place(int code, byte value)
        {
            var place = (value << 4 ^ code) & Codes - 1;
            if (Fits(place))
                return place;
            var square = (long)((value * 2 + code) | 0x800);
            place = (int)(square * square >> 6) & Codes - 1;
            while (!Fits(place))
                place = place + PlaceStep & Codes - 1;
            return place;

            bool Fits(int at) => at >= FirstPair && (!used[at] || before[at] == code && last[at] == value);
        }
    }
}
