using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Core.Ultima1DungeonFloor;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// The automap over the player's own modules, named in OPENSOSARIA_U1_MODULE to OPENSOSARIA_U5_MODULE and OPENSOSARIA_AK_MODULE: what is recorded is what the
/// view shows, secrets stay hidden, and a game plays the same with it and without. Without a module its test does nothing.
/// </summary>
public sealed class AutomapGamesTests
{
    private static string? Module(string game) => Environment.GetEnvironmentVariable($"OPENSOSARIA_{game}_MODULE");
    private static string Told(object value) => value is Ultima3StatusEvent status ? Convert.ToHexString(status.Party.ToFile()) : JsonSerializer.Serialize(value, value.GetType());

    private sealed class Files(Func<string, byte[]?> original) : IUltima3Files, IUltima4Files, IUltima5Files, IAutomapStore
    {
        internal Dictionary<string, byte[]> Written { get; } = [];
        internal byte[]? Map { get; private set; }
        public byte[] Read(string name) => Written.TryGetValue(name, out var bytes) ? [.. bytes] : original(name)!;
        public void Write(string name, ReadOnlySpan<byte> content) => Written[name] = content.ToArray();
        public byte[]? Read() => Map;
        public void Write(byte[] content) => Map = content;
    }

    [Fact]
    public void Without_a_map_the_keys_and_buttons_are_as_they_were()
    {
        var controls = new StartupControls();
        Assert.DoesNotContain(StartupAction.Map, controls.PadBindings.Values);
        Assert.DoesNotContain(Keys.F2, controls.KeyboardBindings.Keys);
        Assert.Equal(Keys.F2, controls.Known(Keys.F2));
        Assert.False(controls.ChooseKey(StartupAction.Map, Keys.F5));

        // The map's own choice, and that of an action that has taken its key, come through both ways.
        var settings = new ClientSettings();
        var chosen = new StartupControls(settings) { HasMap = true };
        Assert.True(chosen.ChooseKey(StartupAction.Options, Keys.F2));
        Assert.True(chosen.ChooseButton(StartupAction.Map, Buttons.RightStick));
        Assert.Equal(Keys.F1, chosen.KeyFor(StartupAction.Map));
        chosen.Keep(settings);
        var without = new StartupControls(settings);
        Assert.Equal((Keys.F2, null), (without.KeyFor(StartupAction.Options), without.Known(Keys.F1)));
        without.HasMap = true;
        Assert.Equal((Keys.F1, Keys.F2, Buttons.RightStick), (without.KeyFor(StartupAction.Map), without.KeyFor(StartupAction.Options), without.ButtonFor(StartupAction.Map)));
    }

    [Fact]
    public void The_folder_keeps_the_file_whole_and_a_fault_stops_nothing()
    {
        var folder = Directory.CreateTempSubdirectory("sosaria-automap-").FullName;
        try
        {
            var store = new AutomapFolder(Path.Combine(folder, "saves"));
            Assert.Null(store.Read());
            store.Write([1, 2, 3]);
            store.Write([4]);
            Assert.Equal([4], store.Read()!);
            Assert.Equal([AutomapFolder.FileName], Directory.GetFiles(Path.Combine(folder, "saves")).Select(Path.GetFileName));
            File.WriteAllText(Path.Combine(folder, "file"), "");
            new AutomapFolder(Path.Combine(folder, "file")).Write([1]);
            Assert.Null(new AutomapFolder(Path.Combine(folder, "file")).Read());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_map_moves_within_its_edges_and_a_small_one_stands_in_the_middle()
    {
        Assert.Equal(new Vector2(-50, 0), AutomapBox.Limit(new(30, -10), new(100, 400), new(200, 200)));
        Assert.Equal(new Vector2(-50, 200), AutomapBox.Limit(new(30, 900), new(100, 400), new(200, 200)));
    }

    /// <summary>
    /// A cell that was not recorded can hold anything without a change of the picture, and what was recorded is what the picture has.
    /// </summary>
    [Fact]
    public void Ultima1_records_the_corridor_that_is_drawn()
    {
        if (Module("U1") is not { } module || Ultima1DosArt.Load(module).Dungeon is not { } art)
            return;
        var random = new Random(5);
        var unseen = 0;
        for (var round = 0; round < 400; round++)
        {
            ushort[] kinds = [Open, Open, Open, Wall, ConcealedDoor, Doorway, DownLadder, UpLadder, ForceField];
            short[] creatures = [NoCreature, NoCreature, NoCreature, NoCreature, 3, 9, 11, 20];
            var cells = new Ultima1DungeonCell[Side * Side];
            for (var i = 0; i < cells.Length; i++)
            {
                var isEdge = i % Side is 0 or Side - 1 || i / Side is 0 or Side - 1;
                var kind = isEdge ? Wall : kinds[random.Next(kinds.Length)];
                var isOpen = kind is not (Wall or ConcealedDoor);
                cells[i] = new(kind, isOpen ? creatures[random.Next(creatures.Length)] : NoCreature, isOpen && random.Next(5) == 0 ? Chest : NoFixture, 1);
            }
            var (x, y, facing) = (random.Next(1, Side - 1), random.Next(1, Side - 1), (OverworldAction)random.Next(4));
            cells[y * Side + x] = new(random.Next(4) == 0 ? Doorway : Open, NoCreature, NoFixture, 0);
            var map = new Automap("test");
            Ultima1Session.Observe(new(new(50, default, ""), (x, y), default, 1, facing, 0, new(Side, Side, cells)), map, Ultima1Session.DosSight);
            var place = map.Position!.Place;
            var picture = Picture(cells);
            for (var i = 0; i < cells.Length; i++)
            {
                var kept = cells[i];
                if (map[place, i % Side, i / Side] is { } seen)
                {
                    Assert.NotEqual((ConcealedDoor, (int)AutomapCell.Door), (kept.Geometry, seen));
                    if (kept.Geometry == ConcealedDoor)
                        Assert.Equal((int)AutomapCell.Wall, seen);
                    continue;
                }
                // From a doorway a door ahead looks like a wall, and one five cells away is not drawn. Nothing is told of either.
                if (kept.Geometry == Doorway && Math.Abs(i % Side - x) + Math.Abs(i / Side - y) == Ultima1Session.DosSight ||
                    cells[y * Side + x].Geometry == Doorway && Math.Abs(i % Side - x) + Math.Abs(i / Side - y) == 1)
                    continue;
                unseen++;
                foreach (var other in new Ultima1DungeonCell[] { new(Open, NoCreature, Chest, 0), new(Wall, NoCreature, NoFixture, 0) })
                {
                    cells[i] = other;
                    Assert.True(picture.AsSpan().SequenceEqual(Picture(cells)), $"Round {round}: {i % Side},{i / Side} is in sight from {x},{y} to the {facing}.");
                }
                cells[i] = kept;
            }

            byte[] Picture(Ultima1DungeonCell[] floor)
            {
                var view = new Ultima1DosDungeonView(art);
                view.Compose(at => (uint)at.X < Side && (uint)at.Y < Side ? floor[at.Y * Side + at.X] : new(Wall, NoCreature, NoFixture, 0), (x, y), facing);
                return view.Pixels.ToArray();
            }
        }
        Assert.True(unseen > 0);
    }

    private static ushort Key(char character) => Ultima3Keys.ForCharacter(character)!.Value;
    private static readonly ushort[] walk = [Ultima3Keys.Up, Ultima3Keys.Up, Ultima3Keys.Up, Ultima3Keys.Left, Ultima3Keys.Right, Ultima3Keys.Down, Ultima3Keys.Space];

    [Fact]
    public void Ultima3_records_the_view_and_plays_the_same()
    {
        if (Module("U3") is not { } directory)
            return;
        var module = Ultima3DosModule.Load(directory);
        var rules = module.Rules();
        (int Index, byte X, byte Y)[] places = [(-1, 44, 20), .. Enumerable.Range(0, 64 * 64).Select(cell => (rules.FindPlace((byte)(cell % 64), (byte)(cell / 64)), (byte)(cell % 64), (byte)(cell / 64)))
            .Where(place => place.Item1 >= 0)];
        var land = module.OriginalFile("SOSARIA.ULT")!;
        var (dungeons, townes) = (0, 0);
        foreach (var (index, x, y) in places)
        {
            var isDungeon = index >= 0 && land[y * 64 + x] >> 2 == 5;
            if (isDungeon ? dungeons++ > 2 : index >= 0 && townes++ > 3)
                continue;
            ushort[] first = index < 0 ? [] : isDungeon ? [Key('e'), Key('i'), Key('1')] : [Key('e')];
            var (plain, _, plainFiles) = Play(null);
            var files = new Files(name => module.OriginalFile(name));
            var (told, session, mapped) = Play(new Automap("test", files));
            Assert.Equal(plain, told);
            Assert.Equal(plainFiles.Written.Keys.Order(), mapped.Written.Keys.Order());
            Assert.All(plainFiles.Written, file => Assert.Equal(file.Value, mapped.Written[file.Key]));
            var map = session.Automap!;
            Assert.False(map.IsEmpty);
            if (!isDungeon)
                continue;
            var dungeon = new Ultima3Dungeon(module.OriginalFile(module.GameText()[$"place-file-{index}"])!);
            var floor = new AutomapPlace(FormattableString.Invariant($"place {x},{y}/0"), 16, 16, Level: 1);
            var hidden = 0;
            for (var cell = 0; cell < 256; cell++)
                if (map[floor, cell % 16, cell / 16] is { } seen)
                {
                    var content = dungeon[0, cell % 16, cell / 16];
                    Assert.Equal(content >= 0xC0 ? AutomapCell.Door : content >= 0x80 ? AutomapCell.Wall : AutomapCell.Floor,
                        (AutomapCell)seen & (AutomapCell.Door | AutomapCell.Wall | AutomapCell.Floor));
                    hidden += content is 0xA0 or 4 ? 1 : 0;
                }
            Assert.True(Enumerable.Range(0, 256).Count(cell => map[floor, cell % 16, cell / 16] is not null) > 3);

            (List<string> Told, Ultima3Session Session, Files Files) Play(Automap? map)
            {
                var files = new Files(name => module.OriginalFile(name));
                var party = new byte[Ultima3Party.Length];
                (party[0], party[7], party[8], party[9], party[10]) = (63, 1, x, y, 1);
                (party[18], party[18 + 0x0F], party[18 + 0x11]) = ((byte)'A', 0x50, (byte)'G');
                (party[18 + 0x1A], party[18 + 0x1B], party[18 + 0x1C], party[18 + 0x1D], party[18 + 0x21], party[18 + 0x22]) = (0x99, 0x99, 0x99, 0x99, 0x99, 0x99);
                files.Written["PARTY.ULT"] = party;
                var session = module.CreateSession(files, new byte[16]);
                session.UseAutomap(map);
                session.StartWorld();
                if (map is not null)
                {
                    // At first exactly what the view shows is known.
                    var sosaria = map.Position!.Place;
                    for (var cell = 0; cell < 64 * 64; cell++)
                    {
                        var (column, row) = ((cell % 64 - x + 5 + 64) % 64, (cell / 64 - y + 5 + 64) % 64);
                        Assert.Equal(column < 11 && row < 11 && session.View[row * 11 + column] != 36, map[sosaria, cell % 64, cell / 64] is not null);
                    }
                }
                List<string> told = [];
                var random = new Random(index);
                for (var step = 0; step < 150 && session.Waiting != Ultima3Wait.None; step++)
                {
                    told.AddRange(session.TakeEvents().Select(Told));
                    session.Press(step < first.Length ? first[step] : walk[random.Next(walk.Length)]);
                }
                told.Add($"{session.Random.Next(255)}");
                return (told, session, files);
            }
        }
        Assert.True(dungeons > 0 && townes > 0);
    }

    [Fact]
    public void Ultima4_records_the_view_and_plays_the_same()
    {
        if (Module("U4") is not { } directory)
            return;
        var module = Ultima4DosModule.Load(directory);
        // In Britannia before Britain's castle, which the party enters, and on the first level of the dungeon Deceit.
        foreach (var (location, x, y) in new[] { (0, 86, 108), (17, 1, 1) })
        {
            var (plain, _) = Play(null);
            var (told, session) = Play(new Automap("test"));
            Assert.Equal(plain, told);
            var map = session.Automap!;
            Assert.False(map.IsEmpty);
            if (location == 0)
                continue;
            var floor = new AutomapPlace($"dungeon {location}/0", 8, 8, Level: 1);
            var cells = module.OriginalFile(module.GameText()["dungeon-file", 0].ToUpperInvariant())!;
            var known = 0;
            for (var cell = 0; cell < 64; cell++)
                if (map[floor, cell % 8, cell / 8] is { } seen)
                {
                    known++;
                    Assert.Equal((cells[cell] & 0xF0) switch { 0xC0 or 0xD0 => AutomapCell.Door, 0xE0 or 0xF0 => AutomapCell.Wall, _ => AutomapCell.Floor },
                        (AutomapCell)seen & (AutomapCell.Door | AutomapCell.Wall | AutomapCell.Floor));
                    if ((cells[cell] & 0xF0) == 0x80)
                        Assert.Equal(AutomapCell.Floor, (AutomapCell)seen);
                }
            Assert.True(known > 3);

            (List<string>, Ultima4Session) Play(Automap? map)
            {
                var files = new Files(name => module.OriginalFile(name));
                var party = new Ultima4Party(files.Read("PARTY.NEW")) { Size = 1, X = (byte)x, Y = (byte)y, Location = (ushort)location, Level = 0, Lit = (ushort)(location == 0 ? 0 : 200) };
                files.Written["PARTY.SAV"] = party.ToFile();
                files.Written["MONSTERS.SAV"] = files.Written["OUTMONST.SAV"] = new byte[Ultima4Objects.Length];
                if (location != 0)
                    files.Written["DNGMAP.SAV"] = module.OriginalFile(module.GameText()["dungeon-file", location - 17].ToUpperInvariant())![..512];
                var session = module.CreateSession(files, new byte[16]);
                session.UseAutomap(map);
                session.Play();
                if (map is not null && location == 0)
                {
                    var land = map.Position!.Place;
                    var seen = Enumerable.Range(0, 256 * 256).Where(cell => map[land, cell % 256, cell / 256] is not null).ToHashSet();
                    var shown = Enumerable.Range(0, 121).Where(cell => session.Shown[cell] != 0x7E).Select(cell => (y - 5 + cell / 11) * 256 + x - 5 + cell % 11);
                    Assert.Superset(shown.ToHashSet(), seen);
                    Assert.All(seen, cell => Assert.Equal(session.Britannia((byte)(cell % 256), (byte)(cell / 256)), map[land, cell % 256, cell / 256]));
                }
                List<string> told = [];
                var random = new Random(3);
                for (var step = 0; step < 600 && session.Waiting != Ultima4Wait.None; step++)
                {
                    told.AddRange(session.TakeEvents().Select(Told));
                    if (session.Waiting != Ultima4Wait.Delay && step % 4 == 0)
                        session.Press(step == 0 ? Key('e') : walk[random.Next(walk.Length)]);
                    else
                        session.TickEndsWait(0.5);
                }
                told.Add($"{session.Random.Next()}");
                told.Add(Convert.ToHexString(session.Party.ToFile()));
                return (told, session);
            }
        }
    }

    [Fact]
    public void Ultima5_records_the_view_and_plays_the_same()
    {
        if (Module("U5") is not { } directory)
            return;
        var module = Ultima5DosModule.Load(directory);
        // Outdoors at noon and at night, a castle, and the dungeon Deceit.
        foreach (var (location, x, y, hour) in new[] { (0, 86, 108, 12), (0, 86, 108, 1), (0x11, 15, 20, 12), (0x21, 1, 1, 12) })
        {
            var (plain, _) = Play(null);
            var (told, session) = Play(new Automap("test"));
            Assert.Equal(plain, told);
            var map = session.Automap!;
            Assert.False(map.IsEmpty);
            if (location < 0x21)
                continue;
            var floor = new AutomapPlace($"place {location}/0", 8, 8, Level: 1);
            var known = 0;
            for (var cell = 0; cell < 64; cell++)
                if (map[floor, cell % 8, cell / 8] is { } seen)
                {
                    known++;
                    var content = module.OriginalFile("DUNGEON.DAT")![cell];
                    Assert.Equal((content & 0xF0) switch { 0xA0 or 0xE0 or 0xF0 => AutomapCell.Door, >= 0xB0 => AutomapCell.Wall, _ => AutomapCell.Floor },
                        (AutomapCell)seen & (AutomapCell.Door | AutomapCell.Wall | AutomapCell.Floor));
                    if (content is 0x61 or 0x62)
                        Assert.Equal(AutomapCell.Floor, (AutomapCell)seen);
                }
            Assert.True(known > 3);

            (List<string>, Ultima5Session) Play(Automap? map)
            {
                var files = new Files(name => module.OriginalFile(name == "SAVED.GAM" ? "INIT.GAM" : name));
                var party = new Ultima5State();
                module.OriginalFile("INIT.GAM")!.AsSpan(0, Ultima5State.SaveLength).CopyTo(party.Save);
                "Ann\0"u8.CopyTo(party.Save.AsSpan(2));
                (party.Location, party.X, party.Y, party.Floor, party.Vehicle, party.Hour, party.Minute) = ((byte)location, (byte)x, (byte)y, 0, 0x1C, (byte)hour, 0);
                // A saved game holds the cells of the dungeon it was saved in.
                module.OriginalFile("DUNGEON.DAT")!.AsSpan(0, party.Dungeon.Length).CopyTo(party.Dungeon);
                party.TorchLight = (byte)(location < 0x21 ? 0 : 200);
                files.Written["SAVED.GAM"] = party.Save[..Ultima5State.SaveLength];
                files.Written["SAVED.OOL"] = new byte[0x200];
                var session = new Ultima5Session(files, module.Text(), module.Rules(), 77) { Clock = () => new(12, 0) };
                session.UseAutomap(map);
                session.Begin();
                List<string> told = [];
                var (random, typed) = (new Random(3), 0);
                ushort[] steps = [Ultima5Keys.Up, Ultima5Keys.Up, Ultima5Keys.Left, Ultima5Keys.Right, Ultima5Keys.Down, Ultima5Keys.Space];
                for (var step = 0; step < 4000 && typed < 120 && session.Waiting != Ultima5Wait.None; step++)
                {
                    told.AddRange(session.TakeEvents().Select(Told));
                    if ((session.Waiting is Ultima5Wait.Key or Ultima5Wait.StillKey || typed == 0) && step % 5 == 4)
                        session.Press(typed++ == 0 ? 'J' : steps[random.Next(steps.Length)]);
                    else
                        session.Tick();
                    // What stands in the view was recorded, and it is the ground of the map.
                    if (map?.Position is { Place.IsDungeon: false } here && !session.State.IsInFight && (here.X, here.Y) == (session.State.X, session.State.Y) && location == 0)
                        for (var cell = 0; cell < 121; cell++)
                            if (session.State.View[cell / 11 * 32 + cell % 11] is not (0xFF or 0))
                                Assert.NotNull(map[here.Place, (byte)(here.X - 5 + cell % 11), (byte)(here.Y - 5 + cell / 11)]);
                }
                Assert.True(typed > 20, $"{session.Waiting} after {typed} keys");
                told.Add(Convert.ToHexString(session.State.Save));
                told.Add($"{session.Random.Next(0xFFFF)}");
                return (told, session);
            }
        }
    }

    /// <summary>Each tile that the map takes from a display is the one that the display shows.</summary>
    [Fact]
    public void Tiles_come_from_the_art_that_is_shown()
    {
        if (Module("AK") is { } akalabeth)
        {
            var art = new AkalabethAutomapArt(Apple2TitlePack.Load(akalabeth).Overworld);
            Check(art, new("land", 21, 21), [1, 2, 3, 4, 5]);
        }
        if (Module("U1") is { } first)
        {
            var art = Ultima1DosArt.Load(first);
            Check(new Ultima1AutomapArt(art), new("land", 9, 9), [0, 1, 2, 3, 4]);
            Check(new Ultima1AutomapArt(art), new("place", 9, 9, Look: 1), [0, 1, 2]);
            if (Ultima1IigsPresentation.Load(first)?.ReadArt() is { } iigs)
            {
                Check(new Ultima1AutomapArt(art with { Iigs = iigs }), new("land", 9, 9), [0, 1, 2, 3]);
                Check(new Ultima1AutomapArt(art with { Iigs = iigs }), new("place", 9, 9, Look: 1), [0, 1, 2]);
            }
        }
        if (Module("U2") is { } second)
        {
            var module = Ultima2DosModule.Load(second);
            Check(new Ultima2AutomapArt(module, null), new("0", 9, 9), [0, 4, 8, 12]);
            if (Ultima2Pc98Presentation.Load(second) is { } pc98)
                Check(new Ultima2AutomapArt(module, pc98), new("0", 9, 9), [0, 4, 8, 12]);
        }

        static void Check(AutomapArt art, AutomapPlace place, int[] values)
        {
            var map = new Automap("test");
            for (var i = 0; i < values.Length; i++)
                map.SeeTile(place, i % place.Width, i / place.Width, values[i]);
            var tiles = values.Select((_, i) => art.Tile(map, place, i % place.Width, i / place.Width)).ToArray();
            Assert.All(tiles, tile => Assert.Equal(art.TileSize * art.TileSize, tile.Length));
            Assert.Equal(tiles.Length, tiles.Select(tile => string.Join(',', tile)).Distinct().Count());
        }
    }
}
