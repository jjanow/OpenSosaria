namespace OpenSosaria.Core;

/// <summary>The battle on the view, played from DEMO.ULT and MOVES.ULT.</summary>
public sealed partial class Ultima3Startup
{
    public const int ViewWidth = 19, ViewHeight = 6;
    /// <summary>The program draws the view, and steps its tile animation, this many times for each beat.</summary>
    public const int DrawsPerBeat = 6;
    private const int MoveCount = 512;
    private const byte Pause = 0xFF;
    /// <summary>Tiles below this one are ground. Putting ground back takes no beat of its own.</summary>
    private const int FirstFigureTile = 8;
    private readonly byte[] demoMap;
    private readonly byte[] demoMoves;
    private int move;

    /// <summary>The tile numbers of the view, row by row.</summary>
    public IReadOnlyList<byte> View => demoMap;

    /// <summary>
    /// Plays moves up to the next one that is shown, and returns how many beats it stays. The program looks for a key
    /// only after them.
    /// </summary>
    public int AdvanceView()
    {
        while (true)
        {
            move = (move + 1) % MoveCount;
            var position = demoMoves[move];
            var value = demoMoves[MoveCount + move];
            if (position == Pause)
                return value == 0 ? 256 : value;
            var tile = (byte)(value >> 1);
            if (position < demoMap.Length)
                demoMap[position] = tile;
            if (tile >= FirstFigureTile)
                return 1;
        }
    }
}
