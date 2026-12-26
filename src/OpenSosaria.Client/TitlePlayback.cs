using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal enum TitleStage { Welcome, Preload, Plates, Loading, Startup }

internal sealed class TitlePlayback(Apple2TitlePack pack)
{
    // Reference Apple II cold-boot frame counts. Update from elapsed time so dropped draws do not slow the title.
    private const int BaseFrame = 414;
    private const int FirstWipeFrame = 952;
    private const int SecondWipeFrame = 1408;
    private const int LoadingFrame = 1768;
    private const int StartupFrame = 2805;
    private const int TicksPerFrame = 17_008;
    private const int TicksPerColumn = 22_593;
    private const int TicksFromFirstToLastWrite = 21_144;

    private TimeSpan elapsed;
    private int frame;

    internal TitleStage Stage => !Started ? TitleStage.Welcome : frame switch
    {
        < BaseFrame => TitleStage.Preload,
        < LoadingFrame => TitleStage.Plates,
        < StartupFrame => TitleStage.Loading,
        _ => TitleStage.Startup
    };

    internal bool Started { get; private set; }

    internal bool Continue()
    {
        if (Started)
            return false;
        Started = true;
        return true;
    }

    /// <summary>Leaves the title out, for a saved game.</summary>
    internal void Skip() => (Started, frame) = (true, StartupFrame);

    internal void Advance(TimeSpan delta)
    {
        if (!Started || Stage == TitleStage.Startup)
            return;
        elapsed += delta;
        frame = (int)Math.Min(StartupFrame, elapsed.TotalSeconds * 60);
    }

    internal (int Plate, int BytesWritten) Image => frame switch
    {
        < FirstWipeFrame => (0, 0),
        < SecondWipeFrame => (1, WipeProgress(frame - FirstWipeFrame, 256)),
        _ => (2, WipeProgress(frame - SecondWipeFrame, -651))
    };

    private static int WipeProgress(int wipeFrame, int offset)
    {
        var ticks = wipeFrame * TicksPerFrame + offset;
        if (ticks < 0)
            return 0;

        var column = Math.DivRem(ticks, TicksPerColumn, out var columnTicks);
        var rows = Math.Min(Apple2TitlePack.Rows,
            1 + columnTicks * (Apple2TitlePack.Rows - 1) / TicksFromFirstToLastWrite);
        return Math.Min(Apple2TitlePack.PlateBytes, column * Apple2TitlePack.Rows + rows);
    }

    internal void Compose(Span<byte> destination)
    {
        var (plate, written) = Image;
        var (previous, donor) = plate switch
        {
            0 => (pack.Initial, pack.Initial),
            1 => (pack.Initial, pack.FirstWipe),
            _ => (pack.FirstWipe, pack.SecondWipe)
        };
        previous.Span.CopyTo(destination);

        // Each byte replaces seven dots and their phase. The color decoder sees the entire composite row.
        for (var index = 0; index < written; index++)
        {
            var column = index / Apple2TitlePack.Rows;
            if (plate == 2)
                column = Apple2TitlePack.BytesPerRow - 1 - column;
            var offset = index % Apple2TitlePack.Rows * Apple2TitlePack.BytesPerRow + column;
            destination[offset] = donor.Span[offset];
        }
    }
}
