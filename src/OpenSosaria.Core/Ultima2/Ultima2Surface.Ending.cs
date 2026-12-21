namespace OpenSosaria.Core;

public enum Ultima2EndingPhase { Collapse, StrangeForce, WorldScroll }
public enum Ultima2EndingSound { None, Rubble, StrangeForce }

/// <summary>One ending event. A null view keeps the previous redraw, and a null message adds no text.</summary>
public sealed record Ultima2EndingFrame(Ultima2EndingPhase Phase, int RubbleBatches, (int X, int Y) Center,
    IReadOnlyList<byte>? DisplayCodes, string? Message, Ultima2EndingSound Sound)
{
    public const int ViewWidth = 20;
    public const int ViewHeight = 10;
    public const int CollapseBatchCount = 64;
}

internal enum Ultima2EndingMessage { Death, StrangeForce, Completion }

internal sealed partial class Ultima2Surface
{
    internal const int EndingWorld = 3;
    private const int PlacementsPerBatch = 64;
    private const byte RubbleTile = 0x74;
    private const byte SettlementBorderCode = 4;
    private const byte FirstPlayerDisplayCode = 0x78;
    private const byte EndingCenterCode = 0x28;
    private const int ViewCenterX = 9;
    private const int ViewCenterY = 5;
    private byte[]? endingWorldCells;

    public Ultima2EndingFrame? Ending { get; private set; }

    public IReadOnlyList<byte> SurfaceView() => EndingView(Map.Cells, (X, Y), Area == Ultima2EarthArea.Surface,
        IsMounted ? (byte)(VehicleTile >> 1) : (byte)(FirstPlayerDisplayCode + 2 * race), Map.Actors, Planet);

    private void BeginEnding()
    {
        var message = endingText?.Invoke(Ultima2EndingMessage.Death);
        if (message is not null)
            LastDialogue += message;
        Ending = new(Ultima2EndingPhase.Collapse, 0, (X, Y), null, message, Ultima2EndingSound.None);
    }

    public Ultima2EndingFrame AdvanceEnding()
    {
        if (Ending is not { } frame)
            throw new InvalidOperationException("The ending has not begun.");

        LastDialogue = null;
        if (frame.Phase == Ultima2EndingPhase.Collapse)
        {
            if (frame.RubbleBatches < Ultima2EndingFrame.CollapseBatchCount)
            {
                for (var placement = 0; placement < PlacementsPerBatch; placement++)
                    Map.SetCell(Wrap(random()), Wrap(random()), RubbleTile);
                return Ending = frame with
                {
                    RubbleBatches = frame.RubbleBatches + 1,
                    DisplayCodes = EndingView(Map.Cells, frame.Center, Area == Ultima2EarthArea.Surface,
                        IsMounted ? (byte)(VehicleTile >> 1) : unchecked((byte)(FirstPlayerDisplayCode + 2 * race)),
                        Map.Actors, Planet),
                    Message = null,
                    Sound = Ultima2EndingSound.Rubble
                };
            }

            LastDialogue = endingText?.Invoke(Ultima2EndingMessage.StrangeForce);
            return Ending = frame with
            {
                Phase = Ultima2EndingPhase.StrangeForce,
                DisplayCodes = null,
                Message = LastDialogue,
                Sound = Ultima2EndingSound.StrangeForce
            };
        }

        var firstScroll = frame.Phase == Ultima2EndingPhase.StrangeForce;
        var center = firstScroll ? (X: 0, Y: 0) : frame.Center;
        if (firstScroll)
        {
            endingWorldCells = maps.TryGetValue((Earth, EndingWorld), out var visitedWorld)
                ? visitedWorld.Cells
                : loadEndingMap?.Invoke() ?? LoadArea(Earth, EndingWorld, Ultima2EarthArea.Surface).Cells;
            LastDialogue = endingText?.Invoke(Ultima2EndingMessage.Completion);
        }

        center.Y = Wrap(center.Y + 1);
        if (center.Y % 4 == 0)
            center.X = Wrap(center.X + 1);
        return Ending = new(Ultima2EndingPhase.WorldScroll, Ultima2EndingFrame.CollapseBatchCount, center,
            EndingView(endingWorldCells!, center, true, EndingCenterCode), LastDialogue,
            firstScroll ? Ultima2EndingSound.StrangeForce : Ultima2EndingSound.None);
    }

    private IReadOnlyList<byte> EndingView(byte[] cells, (int X, int Y) center, bool wraps, byte centerCode,
        Ultima2SurfaceActor[]? actors = null, int viewPlanet = Earth)
    {
        const int width = Ultima2EndingFrame.ViewWidth;
        const int height = Ultima2EndingFrame.ViewHeight;
        var view = new byte[width * height];
        var ground = new byte[(width + 2) * (height + 2)];
        var actorGround = new Dictionary<int, byte>();
        foreach (var actor in actors ?? [])
        {
            var index = actor.Y * Ultima2SurfaceMap.Width + actor.X;
            if (actor.Tile != 0 && (uint)index < cells.Length && cells[index] == actor.Tile)
                actorGround[index] = actor.Ground;
        }
        for (var row = -1; row <= height; row++)
        for (var column = -1; column <= width; column++)
        {
            var x = center.X + column - ViewCenterX;
            var y = center.Y + row - ViewCenterY;
            var inMap = wraps || (uint)x < Ultima2SurfaceMap.Width && (uint)y < Ultima2SurfaceMap.Width;
            var index = Wrap(y) * Ultima2SurfaceMap.Width + Wrap(x);
            var code = inMap ? (byte)DisplayCode(cells[index]) : SettlementBorderCode;
            var underlying = code;
            if (inMap && actorGround.TryGetValue(index, out var actorTile))
                underlying = (byte)DisplayCode(actorTile);
            else if (inMap && cells[index] == DoorTile && actors is not null)
                underlying = (byte)DisplayCode(DoorGround);
            else if (code == FrigateTile >> 1)
                underlying = (byte)DisplayCode(WaterTile);
            else if (code == HorseTile >> 1 || code == PlaneTile >> 1 || code == RocketTile >> 1)
                underlying = (byte)DisplayCode(GrassTile);
            ground[(row + 1) * (width + 2) + column + 1] = underlying;
            if ((uint)row < height && (uint)column < width)
                view[row * width + column] = code;
        }

        view[ViewCenterY * width + ViewCenterX] = centerCode;
        return new Ultima2SurfaceView(view, ground, viewPlanet);
    }
}
