namespace OpenSosaria.Core;

/// <summary>The view of 11 by 11 cells: what is in sight, the creatures' animation, and what is heard near by.</summary>
public sealed partial class Ultima5Session
{
    private const int ViewSide = Ultima5State.ViewSide, ViewMiddle = 5, ViewStride = Ultima5State.MapSide, ShownStride = 16;
    private const byte Unseen = 0xFF, StandsStill = 0, LeavesCreatures = 0xFF;
    /// <summary>The letter of the spell that stops time.</summary>
    internal const byte TimeStop = (byte)'T';
    private const int CellPixels = 16;

    /// <summary>Whether the light and the sight must be worked out again (24e6): any bit.</summary>
    internal byte SightChanged { get; set; }
    /// <summary>The step of the fountains' and clocks' sound (6a34), of the harpsichord's tune (6a08) and of the tiles' flicker (6a7e).</summary>
    internal byte AmbientStep { get; set; }
    internal byte TuneStep { get; set; }
    internal byte FlickerStep { get; set; }

    /// <summary>
    /// Moves the world's looks on and draws the view (routine 5910). It uses up random numbers, so rules must call it
    /// where the program does.
    /// </summary>
    internal void Redraw()
    {
        if (State.Aura == TimeStop)
            State.Animates = StandsStill;
        if (State.ViewShown != 0)
        {
            var moves = State.Animates != StandsStill;
            if (moves)
            {
                if (State.Animates != LeavesCreatures)
                    Animate();
                ChangeWind();
                if (!State.IsInFight)
                {
                    MoveGates();
                    TurnBeams();
                }
            }
            if (State.IsInFight)
                State.Field[..State.View.Length].CopyTo(State.View);
            else if (SightChanged == 0)
                FillEmptiedCells();
            else
            {
                FindSight(State.X - State.CornerX, State.Y - State.CornerY, State.Light);
                SightChanged = 0;
            }
            PlaceObjects();
            ReportView();
            if (moves)
                SoundSurroundings();
        }
        State.Animates = 1;
    }

    /// <summary>Redraws and waits a tick, a number of times (routine 3ae6).</summary>
    private void Watch(int turns)
    {
        if (State.ViewShown == 0)
            return;
        for (; turns > 0; turns--)
        {
            Redraw();
            Pause(1);
        }
    }

    /// <summary>Cells that an object stood in show the ground again.</summary>
    private void FillEmptiedCells()
    {
        for (var row = 0; row < ViewSide; row++)
            for (var column = 0; column < ViewSide; column++)
                if (State.View[row * ViewStride + column] == 0)
                    State.View[row * ViewStride + column] = State.Cell(row + State.Y - ViewMiddle, column + State.X - ViewMiddle);
    }

    // Tiles that the rules of the view name.
    private const byte GateTile = 0xDC, GrassTile = 5, MirrorTile = 0xDD, MirrorWithParty = 0x1C;

    /// <summary>Creatures and things change their pictures (routine 4552).</summary>
    private void Animate()
    {
        const byte rests = 15, firstWithSteps = 0x34, musician = 0x5C, guest = 0xA8;
        for (var index = 0; index < Ultima5Object.Count; index++)
        {
            var thing = State.Object(index);
            if (thing.Tile == 0)
                continue;
            var delay = thing.Animation & 15;
            if (delay == rests)
                continue;
            if (delay != 0)
            {
                thing.Animation--;
                continue;
            }
            var kind = (byte)(thing.Tile & 0xFC);
            if (thing.Shown is 0 or 0x1D or 0x1E || kind is < firstWithSteps or 0xE8 or 0xB4)
                continue;
            if (kind is not (musician or guest) && Random.Next(0xFF) < 0x80)
                continue;
            var steps = rules.AnimationSteps.Slice(rules.AnimationKinds[(kind - firstWithSteps) / 4] * 16);
            var step = thing.Animation >> 4;
            for (var isDone = false; !isDone;)
            {
                var action = steps[step];
                switch (action)
                {
                    case 0:
                        step = 0;
                        break;
                    case <= 4:
                        thing.Shown = (byte)(kind + action - 1);
                        (step, isDone) = (step + 1, true);
                        break;
                    case 5 when Random.Next(0xFF) < 0x40:
                        thing.Shown = thing.Tile;
                        if (kind == musician)
                            step++;
                        else
                            delay = 6;
                        isDone = true;
                        break;
                    case 6 when Random.Next(0xFF) < 0xC0:
                        step = 0;
                        break;
                    case 5 or 6:
                        step++;
                        break;
                    case 7:
                        step = 2;
                        break;
                    default:
                        delay = action - 0x80;
                        (step, isDone) = (step + 1, true);
                        break;
                }
            }
            thing.Animation = (byte)((step << 4) + delay);
        }
        AnimateTiles();
        Draw(Ultima5Drawing.Flow);
    }

    /// <summary>The next pictures of the ground's moving tiles (routine 44b8).</summary>
    private void AnimateTiles()
    {
        Cycle(0xD4);
        Cycle(0xD8);
        if ((FlickerStep & 1) != 0)
        {
            Swap(0x80);
            Cycle(0xEC);
            if ((FlickerStep & 2) != 0)
                Swap(0xFA);
        }
        FlickerStep++;

        void Cycle(int first)
        {
            foreach (ref var frame in State.Frames.Slice(first, 4))
                if (++frame == first + 4)
                    frame = (byte)first;
        }
        void Swap(int first)
        {
            foreach (ref var frame in State.Frames.Slice(first, 4))
                frame ^= 1;
        }
    }

    /// <summary>The wind may turn (routine 2f62).</summary>
    private void ChangeWind()
    {
        if (Random.Next(0x3F) != 0)
            return;
        int direction;
        do
            direction = Random.Next(4);
        while (direction == 0 && Random.Next(0xFF) < 0xC0);
        SetWind(direction);
    }

    /// <summary>Moongates rise from eight in the evening and sink from five in the morning (routine 475a).</summary>
    private void MoveGates()
    {
        const int full = 16;
        var tile = GateTile;
        if (State.Hour is < 20 and > 4)
        {
            if (State.GateHeight > 0)
                State.GateHeight--;
            if (State.GateHeight == 0)
                tile = GrassTile;
        }
        else
            State.GateHeight = (byte)Math.Min(State.GateHeight + 1, full);
        for (var stone = 0; stone < Moonstones; stone++)
        {
            if (!IsGateNear(stone))
                continue;
            ref var cell = ref State.Cell(StoneY(stone), StoneX(stone));
            var changes = cell != tile;
            cell = tile;
            SightChanged |= 2;
            if (changes)
                FindLight();
        }
    }

    internal const int Moonstones = 8;
    internal ref byte StoneX(int stone) => ref State.At(0x5830 + stone);
    internal ref byte StoneY(int stone) => ref State.At(0x5838 + stone);
    /// <summary>The location a moonstone is buried in, or FF while the party has it.</summary>
    internal ref byte StoneLocation(int stone) => ref State.At(0x5840 + stone);
    internal ref byte StoneFloor(int stone) => ref State.At(0x5848 + stone);

    /// <summary>Whether a buried moonstone is in the loaded map (routine 4702).</summary>
    private bool IsGateNear(int stone) => StoneLocation(stone) == State.Location && StoneFloor(stone) == State.Floor &&
        (!State.IsOutdoors || (byte)(StoneX(stone) - State.CornerX) < Ultima5State.MapSide && (byte)(StoneY(stone) - State.CornerY) < Ultima5State.MapSide);

    /// <summary>A lighthouse's beam turns by a sixteenth (routine 70a6).</summary>
    private void TurnBeams()
    {
        const int directions = 16, width = 3;
        if (State.Light >= Daylight || State.Lamps[0].X == -1)
        {
            State.BeamStep = Unseen;
            return;
        }
        SightChanged = 1;
        if (State.BeamStep == Unseen)
        {
            State.BeamStep = 0;
            foreach (var lamp in Lit())
                for (var i = 0; i < width; i++)
                    LightBeam(lamp, i, true);
        }
        else
        {
            foreach (var lamp in Lit())
                LightBeam(lamp, State.BeamStep, false);
            State.BeamStep++;
            foreach (var lamp in Lit())
                LightBeam(lamp, State.BeamStep + width - 1, true);
        }
        if (State.BeamStep >= directions)
            State.BeamStep = 0;

        IEnumerable<(int X, int Y)> Lit() => State.Lamps.TakeWhile(lamp => lamp.X != -1);
    }

    /// <summary>The cells of one direction become light or dark (routine 7040).</summary>
    private void LightBeam((int X, int Y) lamp, int direction, bool isLit)
    {
        const int cells = 16;
        var steps = rules.BeamCells.Slice(direction % 16 * cells * 2, cells * 2);
        for (var i = 0; i < cells; i++)
        {
            var place = Ultima5State.FieldInSight + (lamp.Y + (sbyte)steps[i * 2 + 1]) * ViewStride + lamp.X + (sbyte)steps[i * 2];
            State.Sight[place] = isLit ? (byte)0xFF : (byte)0;
        }
    }

    /// <summary>The square of the distance from the middle of the view (routine 6ff0). 0 past its lower and right edge.</summary>
    private int Distance(int row, int column)
    {
        const int half = 6, last = 10;
        if (row > last || column > last)
            return 0;
        return rules.Distances[Fold(row) * half + Fold(column)];
        static int Fold(int value) => value > ViewMiddle ? last - value : value;
    }

    /// <summary>What the party sees from a cell of the loaded map (routine 5d0a).</summary>
    /// <param name="light">The square of the sight's length. Less than 0 shows all.</param>
    internal void FindSight(int x, int y, int light)
    {
        var (steps, cells) = (0, 0);
        for (var row = 0; row < ViewSide; row++)
            State.View.Slice(row * ViewStride, ViewSide).Fill(Unseen);
        if (light > 0)
        {
            (steps, cells) = SpreadSight(x - ViewMiddle, y - ViewMiddle, light);
            for (var row = 0; row < ViewSide; row++)
                State.View.Slice(row * ViewStride, ViewSide).Replace((byte)0, Unseen);
        }
        if (light < 0)
            for (var row = 0; row < ViewSide; row++)
                for (var column = 0; column < ViewSide; column++)
                    State.View[row * ViewStride + column] =
                        State.Cell(State.CornerY + y - ViewMiddle + row, x - ViewMiddle + column + State.CornerX);
        Report(new Ultima5WorkEvent(Ultima5Work.Sight, steps, cells));
    }

    /// <summary>The cells next to one, as steps from one to the next: from the left one down and round.</summary>
    private static ReadOnlySpan<sbyte> SearchSteps => [-1, 0, 0, 1, 1, 0, 1, 0, 0, -1, 0, -1, -1, 0, -1, 0];

    /// <summary>
    /// Sight goes from the middle to every cell it can reach past see-through tiles, as far as the light goes. Beyond, a
    /// cell is seen if lamps light it, and one that cannot be seen past only from a lit cell (routine 5a28).
    /// </summary>
    private (int Steps, int Cells) SpreadSight(int x, int y, int light)
    {
        var sight = State.Sight;
        var beyond = 0;
        var (steps, cells) = Spread(x, y, (row, column, fromRow, fromColumn) =>
        {
            var place = Ultima5State.ViewInSight + row * ViewStride + column;
            if (row is < 0 or >= ViewSide || column is < 0 or >= ViewSide || sight[place] != Unseen)
                return null;
            var tile = CellFrom(x + column, y + row);
            var distance = Distance(row, column);
            if (distance > light)
            {
                beyond++;
                if (!IsClear(distance, tile))
                {
                    if (sight[Ultima5State.ViewInSight + fromRow * ViewStride + fromColumn] == 0 ||
                        !IsLit(y + fromRow, x + fromColumn) || !IsLit(y + row, x + column))
                        tile = Unseen;
                }
                else if (rules.PlaysAsProgram && (y + row is < 0 or >= Ultima5State.MapSide || x + column is < 0 or >= Ultima5State.MapSide) || !IsLit(y + row, x + column))
                {
                    sight[place] = 0;
                    return tile;
                }
            }
            sight[place] = tile;
            return tile;
        }, middle => sight[Ultima5State.ViewInSight + ViewMiddle * ViewStride + ViewMiddle] = middle);
        // Beyond the light the program looks at a cell twice.
        return (steps, cells + beyond);
    }

    /// <summary>
    /// Whether a lamp lights a cell. Where the world's edge runs through the loaded map the party's place in it can be below 0. The program then takes
    /// memory far before its table for light, texts among it; ours goes round the world. See docs/re/ultima5/original-bugs.md, "Light at the edge of the world".
    /// </summary>
    private bool IsLit(int row, int column)
    {
        const int world = 0xFF;
        if (!rules.PlaysAsProgram)
            return IsInLoadedMap(row & world, column & world) && State.Field[(row & world) * Ultima5State.MapSide + (column & world)] != 0;
        var place = Ultima5State.FieldInSight + row * ViewStride + column;
        if (place >= 0)
            return place < State.Sight.Length && State.Sight[place] != 0;
        var texts = rules.TextsTakenForLight;
        var inTexts = place + Ultima5State.SightStart - Ultima5Rules.TextsTakenForLightStart;
        return inTexts >= 0 && inTexts < texts.Length && texts[inTexts] != 0;
    }

    private static bool IsInLoadedMap(int row, int column) => row is >= 0 and < Ultima5State.MapSide && column is >= 0 and < Ultima5State.MapSide;

    /// <summary>
    /// The cells a lamp lights. The search keeps its marks in the view. The program's also goes just outside it, and lights cells beyond the map's left
    /// and right edges on the row before or after.
    /// </summary>
    private (int Steps, int Cells) SpreadLight(int x, int y)
    {
        const int reach = 10;
        var sight = State.Sight;
        return Spread(x, y, (row, column, _, _) =>
        {
            if (!rules.PlaysAsProgram && (row is < 0 or >= ViewSide || column is < 0 or >= ViewSide || !IsInLoadedMap(y + row, x + column)))
                return null;
            var mark = Ultima5State.ViewInSight + row * ViewStride + column;
            if (sight[mark] == 0 || y + row >= Ultima5State.MapSide)
                return null;
            sight[mark] = 0;
            if (row is < 0 or >= ViewSide || column is < 0 or >= ViewSide)
                return null;
            var tile = CellFrom(x + column, y + row);
            if (Distance(row, column) > reach)
                return Unseen;
            sight[Ultima5State.FieldInSight + (y + row) * ViewStride + x + column] = tile;
            return tile;
        }, middle => sight[Ultima5State.FieldInSight + (y + ViewMiddle) * ViewStride + x + ViewMiddle] = middle);
    }

    private byte CellFrom(int x, int y) => State.Cell(y + State.CornerY, x + State.CornerX);

    /// <summary>
    /// A search from the middle of 11 by 11 cells. `visit` gives the tile of a cell, or null for one that is done with.
    /// </summary>
    /// <returns>The steps taken and the cells whose tile was looked at.</returns>
    private (int Steps, int Cells) Spread(int x, int y, Func<int, int, int, int, byte?> visit, Action<byte> start)
    {
        start(CellFrom(x + ViewMiddle, y + ViewMiddle));
        var open = new Queue<(int Row, int Column)>([(ViewMiddle, ViewMiddle)]);
        var (steps, cells) = (0, 0);
        while (open.TryDequeue(out var from))
        {
            var (row, column) = from;
            for (var i = 0; i < SearchSteps.Length; i += 2)
            {
                (column, row) = (column + SearchSteps[i], row + SearchSteps[i + 1]);
                steps++;
                if (visit(row, column, from.Row, from.Column) is not { } tile)
                    continue;
                cells++;
                if (IsClear(Distance(row, column), tile))
                    open.Enqueue((row, column));
            }
        }
        return (steps, cells);
    }

    /// <summary>Whether one sees past a tile (routine 5dfe). Windows and the like are for those who stand next to them.</summary>
    private bool IsClear(int distance, byte tile) =>
        tile is 0x4A or 0x4B or 0xBA or 0xBB or 0x98 ? distance == 1 : !rules.OpaqueTiles.Contains(tile);

    /// <summary>Finds the lamps in the loaded map and what they light (routine 5e4a).</summary>
    internal void FindLight()
    {
        const int side = Ultima5State.MapSide;
        State.Field.Fill(Unseen);
        var lamps = new List<(int X, int Y)>();
        var (steps, cells) = (0, 0);
        for (var row = 0; row < side; row++)
            for (var column = 0; column < side; column++)
            {
                var tile = CellFrom(column, row);
                if (!rules.LightTiles.Contains(tile))
                    continue;
                lamps.Add((column, row));
                State.Field[row * side + column] = tile;
            }
        foreach (var (x, y) in lamps)
        {
            for (var row = 0; row < ViewSide; row++)
                State.View.Slice(row * ViewStride, ViewSide).Fill(Unseen);
            var (taken, seen) = SpreadLight(x - ViewMiddle, y - ViewMiddle);
            (steps, cells) = (steps + taken, cells + seen);
        }
        State.Field.Replace(Unseen, (byte)0);
        Report(new Ultima5WorkEvent(Ultima5Work.Light, steps, cells, lamps.Count));
    }

    /// <summary>Puts the party, creatures and things into the view (routine 5394).</summary>
    private void PlaceObjects()
    {
        const int near = 5;
        const byte pool = 0x87, musician = 0x5C, musicianSeat = 0x92;
        if (!State.IsInFight)
        {
            var party = State.Object(0);
            (party.X, party.Y, party.Floor) = (State.X, State.Y, State.Floor);
            party.Tile = party.Shown = State.Vehicle;
            for (var row = 0; row < ViewSide; row++)
                for (var column = 0; column < ViewSide; column++)
                {
                    ref var cell = ref State.View[row * ViewStride + column];
                    if (cell == MirrorTile && Distance(row, column) > near)
                        cell = MirrorWithParty;
                    else if (cell == MirrorWithParty && Distance(row, column) <= near)
                        cell = MirrorTile;
                }
        }
        for (var index = Ultima5Object.Count - 1; index >= 0; index--)
        {
            var thing = State.Object(index);
            if (thing.Tile == 0)
                continue;
            int column = thing.X, row = thing.Y;
            if (!State.IsInFight)
            {
                column = (byte)(column - (State.X - ViewMiddle));
                row = (byte)(row - (State.Y - ViewMiddle));
                if (thing.Floor != State.Floor || column >= ViewSide || row >= ViewSide)
                    continue;
            }
            ref var cell = ref State.View[row * ViewStride + column];
            if (thing.Shown == 0 || cell is Unseen or pool)
                continue;
            if ((thing.Tile & 0xFC) == 0xE8 || thing.Tile is 0x1E or 0x1F)
            {
                if (cell == 0)
                    continue;
            }
            else if (thing.Shown is not (0x1D or 0x1E) && !(thing.Tile == musician && cell == musicianSeat))
            {
                PlaceSitter(thing.Tile == musician ? thing.Shown - 8 : thing.Shown, thing.X, thing.Y, row, column);
                continue;
            }
            State.Shown[row * ShownStride + column] = thing.Shown;
            cell = 0;
        }
        ObserveView();
        Report(new Ultima5WorkEvent(Ultima5Work.Objects));
    }

    /// <summary>
    /// People on chairs, in beds, stocks and the like have pictures for it, and are not seen in others (routine 51b8).
    /// </summary>
    private void PlaceSitter(int picture, int x, int y, int row, int column)
    {
        var place = row * ViewStride + column;
        if (picture is 0x1C or >= 0x12 and <= 0x15 or >= 0x40 or >= 0x28 and <= 0x2B)
        {
            var tile = State.Cell(y, x);
            switch (tile)
            {
                case 0xEC or 0x0A:
                    return;
                case 0x57:
                    State.View[place] = 0x38;
                    return;
                case 0x6A or 0x6B:
                    if ((picture & 0xF0) == 0x80 || (picture & 0xFC) == 0x28)
                        return;
                    break;
                case var _ when picture > 0x7F:
                    break;
                case 0x92:
                    picture = State.Cell(y + 1, x) is 0x9A or 0x9C ? Pose() + 0x34 : 0x32;
                    break;
                case 0x84:
                    picture = Pose() + 0x60;
                    break;
                case 0x85:
                    picture = Pose() + 0x64;
                    break;
                case 0x90:
                    picture = State.Cell(y - 1, x) is 0x9B or 0x9C ? Pose() + 0x38 : 0x30;
                    break;
                case 0x91 or 0x93:
                    picture = (tile & 3) + 0x30;
                    break;
                case 0x9D or 0x9E:
                    picture = Pose() + 0x3C;
                    break;
                case 0xAB:
                    picture = 0x1A;
                    break;
                case 0xC8:
                    picture = 0x17;
                    break;
                case 0xC9:
                    picture = 0x18;
                    break;
                default:
                    if (State.Cell(y - 1, x) == 0x9D && row != 0)
                        State.View[place - ViewStride] = 0x9E;
                    break;
            }
        }
        State.Shown[row * ShownStride + column] = (byte)picture;
        State.View[place] = 0;

        int Pose() => State.Aura == TimeStop ? 0 : Random.Next(3);
    }

    /// <summary>
    /// Draws the view (routine 56ac). In a fight every second time, the one whose turn it is gets a frame, and the sight for aiming
    /// is drawn.
    /// </summary>
    private void ReportView()
    {
        const byte nothing = 0x16;
        const int full = 16;
        var cells = new ushort[ViewSide * ViewSide];
        for (var row = 0; row < ViewSide; row++)
            for (var column = 0; column < ViewSide; column++)
            {
                var tile = State.View[row * ViewStride + column];
                var shown = State.Shown[row * ShownStride + column];
                cells[row * ViewSide + column] = tile switch
                {
                    0 => shown == nothing ? Ultima5ViewEvent.Hidden : (ushort)(ObjectTiles | shown),
                    GateTile when State.GateHeight is > 0 and < full => (ushort)((State.Location == Nowhere ? Ultima5ViewEvent.RisingIndoors : Ultima5ViewEvent.Rising) | State.GateHeight),
                    _ => State.Frames[tile]
                };
            }
        Report(new Ultima5ViewEvent(cells));
        if (!State.IsInFight)
            return;
        State.FrameBlinks = (byte)(State.FrameBlinks == 0 ? 1 : 0);
        if (State.FrameBlinks != 0 && State.Acting != None && !IsHostile(State.Acting))
        {
            var actor = Actor(State.Acting);
            DrawActorFrame(actor.X * CellPixels + 8, actor.Y * CellPixels + 8);
            if (State.Aims != 0)
                DrawAim(State.AimX * CellPixels, State.AimY * CellPixels);
        }
        if (State.Aims != 0)
            Report(new Ultima5SightEvent(State.AimX, State.AimY));
    }

    private void DrawActorFrame(int x, int y)
    {
        const int width = 15, inner = 14;
        SetColour(White);
        for (var i = 0; i < 2; i++)
            for (var side = 0; side <= inner; side += inner)
            {
                DrawRow(x, y + i + side, x + width);
                DrawColumn(x + i + side, y, y + width);
            }
    }

    /// <summary>The four corners of the sight, each white with a black edge.</summary>
    private void DrawAim(int left, int top)
    {
        int cornerY = top + 10, whiteY = top + 14, blackY = top + 13;
        for (var i = 0; i < 2; i++)
        {
            int cornerX = left + 10, whiteX = left + 14, blackX = left + 13, edgeY = top + i + 15;
            for (var j = 0; j < 2; j++)
            {
                SetColour(White);
                Line(cornerX, whiteY, whiteX, whiteY);
                LineTo(whiteX, cornerY);
                SetColour(Black);
                Line(cornerX, blackY, blackX, blackY);
                LineTo(blackX, cornerY);
                Line(cornerX, edgeY, whiteX, edgeY);
                var edgeX = left + j + 15;
                Line(edgeX, whiteY, edgeX, cornerY);
                (cornerX, whiteX, blackX) = (cornerX + 11, whiteX + 3, blackX + 5);
            }
            (cornerY, whiteY, blackY) = (cornerY + 11, whiteY + 3, blackY + 5);
        }
    }

    /// <summary>
    /// Whether one in a fight is moved by the program and fights the party (routine 5646): a foe, or a member who is charmed, but not a charmed
    /// foe. A member other than the first whose name has a j for its fifth letter always is; none of the game's companions has one.
    /// </summary>
    internal bool IsHostile(int index)
    {
        const byte letter = (byte)'j';
        var actor = Actor(index);
        if (actor.Is(Ultima5ActorFlags.Gone))
            return false;
        var isCharmed = actor.Is(Ultima5ActorFlags.Charmed);
        return actor.IsMember ? isCharmed || actor.Number != 0 && State.Save[actor.Number * Ultima5Character.Length + 6] == letter : !isCharmed;
    }

    /// <summary>The nearest fountain, clock, waterfall or harpsichord is heard (routine 4102).</summary>
    private void SoundSurroundings()
    {
        const int clock = 1, waterfall = 2, fountain = 3, harpsichord = 4, tuneLength = 53, steps = 8, back = 4;
        var (x, y) = State.IsInFight ? (ViewMiddle, ViewMiddle) : (State.X, (int)State.Y);
        var (nearest, sound) = (51, 0);
        for (var column = 0; column < ViewSide; column++)
            for (var row = 0; row < ViewSide; row++)
            {
                var distance = (row - ViewMiddle) * (row - ViewMiddle) + (column - ViewMiddle) * (column - ViewMiddle);
                if (distance >= nearest)
                    continue;
                var tile = State.Cell(y - ViewMiddle + row, x - ViewMiddle + column);
                var found = (tile & 0xFE) == 0xFA ? clock : (tile & 0xFC) == 0xD4 ? waterfall : (tile & 0xFC) == 0xD8 ? fountain :
                    State.View[row * ViewStride + column] == 0 && (State.Shown[row * ShownStride + column] & 0xFC) == 0x5C ? harpsichord : 0;
                if (found != 0)
                    (nearest, sound) = (distance, found);
            }
        Report(new Ultima5WorkEvent(Ultima5Work.Surroundings));
        if (sound is 0 or harpsichord)
            HearHarpsichord(sound == harpsichord);
        if (sound is waterfall or fountain)
            hearsWater = true;
        else if (sound == 0 && hearsWater)
        {
            hearsWater = false;
            Cue(Ultima5Cue.Quiet);
        }
        switch (sound)
        {
            case clock when State.Strokes != 0 && AmbientStep is 0 or back:
                Cue(Ultima5Cue.ClockStrikes);
                Sweep(-10, 20000, 2000, 1, 0xC2C);
                break;
            case clock when AmbientStep is 0 or back:
                Cue(Ultima5Cue.Clock, AmbientStep == 0 ? 0 : 1);
                Tone(3, AmbientStep == 0 ? 3000 : 2000);
                break;
            case waterfall:
                Noise(10000, 60, 20);
                break;
            case fountain:
                Noise(25000, 30, 10);
                break;
            case harpsichord:
                var note = rules.TuneNotes[TuneStep];
                if (note != 0)
                {
                    Cue(Ultima5Cue.TuneNote, note);
                    Sweep(-10, 20000, 2000, 1, rules.TunePitch(note));
                }
                TuneStep = (byte)(TuneStep + 1 >= tuneLength ? 0 : TuneStep + 1);
                break;
        }
        if (State.Strokes != 0 && AmbientStep is 0 or back)
            State.Strokes--;
        AmbientStep = (byte)(AmbientStep + 1 >= steps ? 0 : AmbientStep + 1);
    }
}
