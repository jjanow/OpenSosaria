using System.Runtime.InteropServices;

namespace OpenSosaria.Client;

/// <summary>
/// Makes the sounds that a game stands still for as much shorter as the wait, at the same pitch: of every stretch it keeps the piece in which the
/// most happens, and blends the pieces into each other. One of these follows one stream of 16-bit samples.
/// </summary>
internal sealed class SoundShortener
{
    // Samples at 48,000 a second or somewhat less: 15 ms, 1.5 ms and 0.1 ms.
    internal const int Piece = 720;
    private const int Blend = 72, Step = 5;
    /// <summary>How far short sounds, which are kept whole, may put the stream behind the game before later ones make up for it.</summary>
    private const int LongestLag = 2 * Piece;

    private short[] rest = [];
    private double lag;

    /// <param name="follows">Whether the last sound is still playing, so that this one goes on from it.</param>
    internal byte[] Shorten(byte[] sound, int factor, bool follows)
    {
        if (!follows)
            (rest, lag) = ([], 0);
        if (factor <= 1 || sound.Length < 2 * sizeof(short))
        {
            rest = [];
            return sound;
        }
        ReadOnlySpan<short> source = MemoryMarshal.Cast<byte, short>(sound);
        var wanted = source.Length / (double)factor;
        var least = lag < LongestLag ? Math.Min(source.Length, Piece) : 0;
        var length = (int)Math.Clamp(Math.Round(wanted - lag), least, source.Length);
        lag += length - wanted;
        if (length == 0)
            return [];
        var result = new byte[length * sizeof(short)];
        Fill(source, MemoryMarshal.Cast<byte, short>(result.AsSpan()));
        return result;
    }

    private void Fill(ReadOnlySpan<short> source, Span<short> target)
    {
        // What happens up to each sample, as the way that the level goes.
        var ways = new long[source.Length];
        for (var i = 1; i < source.Length; i++)
            ways[i] = ways[i - 1] + Math.Abs(source[i] - source[i - 1]);
        var pieces = (target.Length + Piece - 1) / Piece;
        for (var piece = 0; piece < pieces; piece++)
        {
            var (start, end) = ((int)((long)target.Length * piece / pieces), (int)((long)target.Length * (piece + 1) / pieces));
            var from = (int)((long)source.Length * piece / pieces);
            var to = Math.Max(from, (int)((long)source.Length * (piece + 1) / pieces) - (end - start));
            var at = Choose(source, ways, from, to, end - start);
            source.Slice(at, end - start).CopyTo(target[start..]);
            var blended = Math.Min(rest.Length, end - start);
            for (var i = 0; i < blended; i++)
                target[start + i] = (short)(rest[i] + (target[start + i] - rest[i]) * (i + 1) / (blended + 1));
            var next = at + end - start;
            rest = source.Slice(next, Math.Min(Blend, source.Length - next)).ToArray();
        }
        // The device holds the last level, so a sound that ends at rest does so here too.
        if (source[^1] != 0)
            return;
        var fade = Math.Min(Blend, target.Length);
        for (var i = 0; i < fade; i++)
            target[^(i + 1)] = (short)(target[^(i + 1)] * i / fade);
    }

    /// <summary>Where a piece is taken from: among the places where about the most happens, the one that goes on best from the piece before.</summary>
    private int Choose(ReadOnlySpan<short> source, long[] ways, int from, int to, int length)
    {
        long most = 0;
        for (var at = from; at <= to; at += Step)
            most = Math.Max(most, ways[at + length - 1] - ways[at]);
        var (best, least) = (from, long.MaxValue);
        for (var at = from; at <= to; at += Step)
        {
            if (ways[at + length - 1] - ways[at] < most * 9 / 10)
                continue;
            long apart = 0;
            for (var i = 0; i < Math.Min(rest.Length, length); i++)
                apart += Math.Abs(source[at + i] - rest[i]);
            if (apart >= least)
                continue;
            (best, least) = (at, apart);
        }
        return best;
    }
}
