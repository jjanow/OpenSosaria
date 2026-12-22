using OpenSosaria.Core;
using OpenSosaria.Data;
using Xunit.Abstractions;
using static OpenSosaria.Data.Tests.Ultima3Driver;

namespace OpenSosaria.Data.Tests;

/// <summary>
/// Ultima III from the register to its ending, one part at a time, on the player's own files. Import them and name the
/// module's directory in OPENSOSARIA_U3_MODULE; without it these tests do nothing. See docs/re/ultima3/manual-check.md.
/// </summary>
public class Ultima3JourneyTests(ITestOutputHelper output)
{
    private const int Castles = 2, FirstDungeon = 12, Places = 19, ExodusCastle = 1, LordBritishsCastle = 0;
    private const byte Horse = 0x28, Ship = 0x2C, Whirlpool = 0x30, Pirates = 0x3C, Shopkeeper = 0x40, LordBritish = 0x4C, Orcs = 0x60,
        Grass = 0x04, Water = 0x00, Chest = 0x24, Panel = 0x7C, Shrine = 0xF8, Door = 0xB8;
    private static readonly (char Key, int X, int Y)[] directions = [('^', 0, -1), ('_', 0, 1), ('>', 1, 0), ('<', -1, 0)];
    private readonly Ultima3DosModule? module = LoadModule();
    private Ultima3Text Strings => field ??= module!.GameText();
    private Ultima3Rules Rules => field ??= module!.Rules();

    [Fact]
    public void ANewPartyIsFormedAndStartsItsJourney()
    {
        if (module is null)
            return;
        var driver = new Ultima3Driver(module);
        Write(driver, Roster, new byte[20 * Ultima3Character.Length]);
        Write(driver, Party, new byte[Ultima3Party.Length]);
        var startup = new Ultima3Startup(driver, module.StartupText());
        Assert.Equal(Ultima3StartupStage.InsertDisk, startup.Stage);
        Type(startup, " ");
        Assert.Equal(Ultima3StartupStage.View, startup.Stage);
        Type(startup, " o\r");
        for (var i = 1; i <= 4; i++)
            Type(startup, $"c\r0{i}\rHERO{i}\rm\rh\r{"fcwt"[i - 1]}\r15\r15\r10\r10\ry\r ");
        Type(startup, "f\r01\r02\r03\r04\r m\r");
        Assert.Equal(Ultima3StartupStage.Menu, startup.Stage);
        Type(startup, "j\r");
        Assert.Equal(Ultima3StartupStage.Journey, startup.Stage);
        driver.Begin();
        Assert.Equal((44, 20), driver.At);
        Assert.Equal("HERO1 HERO2 HERO3 HERO4", string.Join(' ', driver.Session.Party.Members.Select(member => member.Name)));
        driver.StopCreatures();
        driver.Type("<>^_ q");
        Assert.Contains(Strings["moves"], driver.Text);
        Assert.True(driver.Session.HasQuit);
        Assert.Equal(20, driver.Session.Party.Moves);

        // The party program takes the saved party back and disperses it into the register.
        startup = new Ultima3Startup(driver, module.StartupText());
        Type(startup, "  o\rd\r ");
        Assert.All(Enumerable.Range(0, 4), i => Assert.Equal(0, new Ultima3Character(Entry(driver, i)).InParty));
        Assert.Equal(0, driver.Written[Party][7]);

        // Terminating asks first.
        Type(startup, "t\r01\rn\r ");
        Assert.Equal("HERO1", new Ultima3Character(Entry(driver, 0)).Name);
        Type(startup, "t\r01\ry\r ");
        Assert.Equal("", new Ultima3Character(Entry(driver, 0)).Name);
        Assert.Equal("HERO2", new Ultima3Character(Entry(driver, 1)).Name);
    }

    [Fact]
    public void EveryTowneCastleAndDungeonIsEnteredAndLeft()
    {
        if (module is null)
            return;
        for (var place = 0; place < Places; place++)
        {
            var (x, y) = PlaceAt(place);
            var driver = Enter(place);
            var expected = place < Castles ? Ultima3Place.Castle : place < FirstDungeon ? Ultima3Place.Towne : Ultima3Place.Dungeon;
            Assert.Equal(expected, driver.Session.Place);
            var saved = (byte[])[.. driver.Written[Party]];
            Assert.Equal(((byte)0, (byte)x, (byte)y), (saved[2], saved[8], saved[9]));
            driver.StopCreatures();
            driver.Type(expected switch { Ultima3Place.Castle => "__", Ultima3Place.Towne => "<", _ => "k" });
            Assert.Equal((Ultima3Place.Sosaria, (x, y)), (driver.Session.Place, driver.At));
            driver.Type(" q");
            output.WriteLine($"{Strings[$"place-file-{place}"]}: entered and left");
        }
    }

    [Fact]
    public void EveryShopServes()
    {
        if (module is null)
            return;
        (string Shop, string Welcome, string Keys, string Farewell)[] shops =
        [
            ("tavern", "tavern-welcome", "17\rn\r", "tavern-pleasure"), ("grocer", "grocer-welcome", "10\r", "grocer-thanks"),
            ("healer", "healer-welcome", "1\ry\r2", "healer-farewell"), ("weapons", "weapons-welcome", "y\r\rb\rb\rq\r", "shop-bought"),
            ("armour", "armour-welcome", "n\rb\rb\rq\r", "shop-bought"), ("guild", "guild-welcome", "t\r01\rn\r", "guild-thanks"),
            ("oracle", "oracle-welcome", "01\rn\r", "oracle-farewell"), ("stable", "horses-welcome", "y\r", "horses-sold")
        ];
        var seen = new Dictionary<string, List<string>>();
        for (var place = 0; place < FirstDungeon; place++)
        {
            var name = Strings[$"place-file-{place}"];
            var original = new Ultima3Map(module.OriginalFile(name)!);
            for (var slot = 0; slot < Ultima3Map.CreatureCount; slot++)
            {
                if (original.CreatureTiles[slot] != Shopkeeper)
                    continue;
                var served = 0;
                foreach (var (key, dx, dy) in directions)
                {
                    int x = original.CreatureX[slot] - 2 * dx, y = original.CreatureY[slot] - 2 * dy;
                    if (x is < 0 or > 63 || y is < 0 or > 63 || original[x + dx, y + dy] is < 0x94 or > 0xE4 || !IsWalkable(original[x, y]))
                        continue;
                    var driver = Enter(place).Visit(x, y);
                    driver.Member(1).Status = Ultima3Character.Poisoned;
                    driver.Forget();
                    driver.Type($"t1{key}");
                    var shop = Array.Find(shops, entry => driver.Text.Contains(Strings[entry.Welcome]));
                    Assert.True(shop.Shop is not null, $"{name} {x},{y}: {driver.Text}");
                    if (shop.Shop == "weapons" && place == 8)
                        shop.Keys = "y\r\r\rb\rb\rq\r";
                    driver.Type(shop.Keys);
                    Assert.True(driver.Text.Contains(Strings[shop.Farewell]), $"{name} {shop.Shop}: {driver.Text}");
                    Assert.Equal(Ultima3Wait.Command, driver.Session.Waiting);
                    if (!seen.TryGetValue(shop.Shop, out var towns))
                        seen.Add(shop.Shop, towns = []);
                    towns.Add(name);
                    served++;
                }
                output.WriteLine($"{name} shopkeeper {original.CreatureX[slot]},{original.CreatureY[slot]}: {served} sides");
            }
        }
        foreach (var (shop, towns) in seen)
            output.WriteLine($"{shop}: {string.Join(' ', towns)}");
        Assert.Equal(shops.Length, seen.Count);
    }

    [Fact]
    public void EveryoneInTheTownesAndCastlesAnswers()
    {
        if (module is null)
            return;
        for (var place = 0; place < FirstDungeon; place++)
        {
            var answers = 0;
            var driver = Enter(place);
            for (var slot = 0; slot < Ultima3Map.CreatureCount; slot++)
            {
                var map = driver.Session.Map;
                if (map.CreatureTiles[slot] == 0)
                    continue;
                int x = map.CreatureX[slot], y = map.CreatureY[slot];
                driver.Jump(x + 1 & 63, y);
                driver.Forget();
                driver.StopCreatures();
                driver.Type("t1<");
                Assert.DoesNotContain(Strings["not-here"], driver.Text);
                answers++;
                if (driver.Session.Place is Ultima3Place.Sosaria)
                    driver = Enter(place);
            }
            output.WriteLine($"{Strings[$"place-file-{place}"]}: {answers} answers");
        }
    }

    [Fact]
    public void LordBritishRaisesLevels()
    {
        if (module is null)
            return;
        var driver = Enter(LordBritishsCastle);
        var slot = driver.Session.Map.CreatureTiles.IndexOf(LordBritish);
        Assert.True(slot >= 0);
        driver.Visit(driver.Session.Map.CreatureX[slot], driver.Session.Map.CreatureY[slot] + 1);
        var member = driver.Member(0);
        (member.MaximumHitPoints, member.Experience, member.MarksAndCards) = (0x0150, 0x0100, 0);
        driver.Type("t1^");
        Assert.Equal(0x0250, member.MaximumHitPoints);
        driver.Forget();
        driver.Type("t1^");
        Assert.Contains(Strings["lord-experience"], driver.Text);
        (member.MaximumHitPoints, member.Experience) = (0x0550, 0x0900);
        driver.Forget();
        driver.Type("t1^");
        Assert.Contains(Strings["lord-seek-mark"], driver.Text);
        member.MarksAndCards = 0x80;
        driver.Type("t1^");
        Assert.Equal(0x0650, member.MaximumHitPoints);
        (member.MaximumHitPoints, member.Experience) = (0x2550, 0x9900);
        driver.Forget();
        driver.Type("t1^");
        Assert.Contains(Strings["lord-no-more"], driver.Text);
    }

    [Fact]
    public void AFightIsWonAndLeavesItsChest()
    {
        if (module is null)
            return;
        var driver = OnGrass();
        PlaceCreature(driver, 1, 0, Orcs, Grass);
        var experience = Experience(driver);
        driver.Type("a>");
        Assert.Equal(Ultima3Place.Combat, driver.Session.Place);
        WinFight(driver);
        Assert.Equal(Ultima3Place.Sosaria, driver.Session.Place);
        Assert.True(Experience(driver) > experience);
        var (x, y) = driver.At;
        Assert.Equal(Chest >> 2, driver.Session.Map[x + 1, y] >> 2);
        driver.StopCreatures();
        driver.Type(">");
        driver.Forget();
        driver.Type("g1");
        Assert.Contains(Strings["loot-gold"], driver.Text);
        Assert.Equal(Grass, driver.Session.Map[x + 1, y]);
        driver.Type("q");
    }

    [Fact]
    public void AFightIsLostAndTheSavedPartyIsDead()
    {
        if (module is null)
            return;
        var driver = OnGrass();
        PlaceCreature(driver, 1, 0, Orcs, Grass);
        foreach (var member in driver.Session.Party.Members)
            (member.HitPoints, member.Armour[0]) = (1, 0);
        driver.Type("a>");
        for (var i = 0; i < 5000 && !driver.Session.Ended; i++)
            driver.Type(" ");
        Assert.True(driver.Session.Ended);
        Assert.Equal(Ultima3Wait.None, driver.Session.Waiting);
        Assert.Contains(Strings["all-out"], driver.Text);
        Assert.Equal(0, driver.Written[Party][2]);

        // The menu refuses the dead party until it is dispersed and someone is brought back.
        var startup = new Ultima3Startup(driver, module.StartupText());
        Type(startup, "  j\r");
        Assert.Equal(Ultima3StartupStage.Menu, startup.Stage);
        Type(startup, " o\rd\r ");
        Assert.Equal(0, driver.Written[Party][7]);
    }

    [Fact]
    public void AHorseIsRiddenLeftAndSaved()
    {
        if (module is null)
            return;
        var driver = OnGrass();
        var (x, y) = driver.At;
        driver.Session.Map[x, y] = Horse;
        driver.Type("b");
        Assert.Equal(Ultima3Transport.Horse, driver.Session.Party.Transport);
        driver.Type("q");
        driver.Begin();
        Assert.Equal(Ultima3Transport.Horse, driver.Session.Party.Transport);
        driver.Type("x");
        Assert.Equal(Horse, driver.Session.Map[x, y]);
    }

    [Fact]
    public void AFrigateIsCapturedSailedThroughTheWhirlpoolAndBack()
    {
        if (module is null)
            return;
        var driver = new Ultima3Driver(module).Prepare(44, 20).Begin();
        var (x, y) = Find(driver.Session.Map, (map, column, row) => map[column, row] == Grass && map[column + 1, row] == Water &&
            map[column + 2, row] == Water && map[column + 3, row] == Water && column < 58);
        driver.Visit(x, y);
        PlaceCreature(driver, 1, 0, Pirates, Water);
        driver.StopCreatures();
        driver.Type("a>");
        WinFight(driver);
        Assert.Equal(Ship, driver.Session.Map[x + 1, y]);
        driver.StopCreatures();
        driver.Type(">b");
        Assert.Equal(Ultima3Transport.Ship, driver.Session.Party.Transport);
        WaitForWind(driver);
        driver.StopCreatures();
        driver.Type(">");
        Assert.Equal((x + 2, y), driver.At);
        // The whirlpool comes to the ship.
        driver.Session.Map[driver.Session.Map.WhirlpoolX, driver.Session.Map.WhirlpoolY] = Water;
        (driver.Session.Map.WhirlpoolX, driver.Session.Map.WhirlpoolY) = ((byte)(x + 3), (byte)y);
        driver.Session.Map[x + 3, y] = Whirlpool;
        for (var i = 0; i < 20000 && driver.Session.Place == Ultima3Place.Sosaria; i++)
        {
            driver.Session.Map.WhirlpoolDriftX = 0xFF;
            driver.Session.Map.WhirlpoolDriftY = 0;
            driver.Tick();
        }
        Assert.Equal((Ultima3Place.Ambrosia, (0x20, 0x36)), (driver.Session.Place, driver.At));
        Assert.Contains(Strings["awaken-ambrosia"], driver.Text);
        // A game closed in Ambrosia goes on in Sosaria where the ship sank.
        Assert.Equal(0, driver.Written[Party][2]);
        var pool = Find(driver.Session.Map, (map, column, row) => map[column, row] == Whirlpool);
        driver.Session.Party.Transport = Ultima3Transport.Ship;
        driver.Visit(pool.X, pool.Y);
        Assert.Equal(Ultima3Place.Sosaria, driver.Session.Place);
        Assert.Equal((x + 2, y), driver.At);
        Assert.Equal(Ultima3Transport.Ship, driver.Session.Party.Transport);
    }

    [Fact]
    public void EveryShrineRaisesItsAttributeAndHidesItsCard()
    {
        if (module is null)
            return;
        var ambrosia = new Ultima3Map(module.OriginalFile("AMBROSIA.ULT")!);
        var shrines = Cells(ambrosia, Shrine).ToArray();
        Assert.Equal([0, 1, 2, 3], shrines.Select(place => place.X & 3).Order());
        foreach (var (x, y) in shrines)
        {
            var driver = new Ultima3Driver(module).Prepare(44, 20).Begin();
            Set(driver, "map", ambrosia.ToFile());
            driver.Session.Party.Place = Ultima3Place.Ambrosia;
            var member = driver.Member(0);
            member.MarksAndCards = 0;
            var shrine = x & 3;
            member.Record[Ultima3Character.AttributesOffset + shrine] = 0x10;
            driver.Visit(x, y);
            driver.Type("e105\r");
            Assert.Equal(0x15, member.Record[Ultima3Character.AttributesOffset + shrine]);
            Assert.Equal(Ultima3Place.Ambrosia, driver.Session.Place);
            driver.Type("o1search\r");
            Assert.Equal(1 << shrine, member.MarksAndCards);
            output.WriteLine($"Shrine {shrine} at {x},{y}: attribute and card");
        }
    }

    [Fact]
    public void EveryMarkAndTheTimeLordAreFound()
    {
        if (module is null)
            return;
        var marks = 0;
        var timeLords = 0;
        for (var place = FirstDungeon; place < Places; place++)
        {
            var file = Strings[$"place-file-{place}"];
            var cells = module.OriginalFile(file)!;
            for (var cell = 0; cell < 8 * 256; cell++)
            {
                if (cells[cell] is not (1 or 5))
                    continue;
                var (level, x, y) = (cell >> 8, cell & 15, cell >> 4 & 15);
                var driver = Enter(place);
                driver.Member(1).MarksAndCards = 0;
                driver.Jump(x, y, level).Forget();
                driver.Type(" ");
                if (cells[cell] == 1)
                {
                    timeLords++;
                    Assert.Contains(Strings["dungeon-time-lord"], driver.Text);
                    driver.Type(" ");
                }
                else
                {
                    driver.Type("2");
                    Assert.Equal(1 << (x & 3) + 4, driver.Member(1).MarksAndCards);
                    marks |= driver.Member(1).MarksAndCards;
                }
                Assert.Equal((Ultima3Place.Dungeon, Ultima3Wait.Command), (driver.Session.Place, driver.Session.Waiting));
                output.WriteLine($"{file} level {level + 1} at {x},{y}: {(cells[cell] == 1 ? "Time Lord" : $"mark {x & 3}")}");
            }
        }
        Assert.Equal((0xF0, 1), (marks, timeLords));
    }

    [Fact]
    public void TheMoonGateGoesWhereFeluccaPoints()
    {
        if (module is null)
            return;
        for (byte felucca = 0; felucca < 8; felucca++)
        {
            var driver = new Ultima3Driver(module).Prepare(44, 20).Begin();
            var map = driver.Session.Map;
            var gate = Rules.MoonGate(map.Trammel);
            (map.Felucca, map.FeluccaCount) = (felucca, 3);
            map[gate.X, gate.Y] = 0x88;
            driver.Visit(gate.X, gate.Y);
            Assert.Equal(Rules.MoonGate(felucca), (driver.Session.X, driver.Session.Y));
        }
    }

    [Fact]
    public void TheQuestEndsInExodusCastle()
    {
        if (module is null)
            return;
        var driver = new Ultima3Driver(module).Prepare(10, 0x38).Begin();
        driver.StopCreatures();
        // The first side of the snake is the sea's.
        driver.Type("y1evocare\r");
        Assert.Equal((10, 0x3B), driver.At);
        driver.Type("y1evocare\r");
        Assert.Equal((10, 0x38), driver.At);

        driver = Enter(ExodusCastle);
        var panels = Cells(driver.Session.Map, Panel).OrderBy(place => place.X).ToArray();
        Assert.Equal(4, panels.Length);
        foreach (var (panel, card) in panels.Zip("lsmd"))
        {
            Heal(driver);
            var standing = directions.First(way => IsWalkable(driver.Session.Map[panel.X - way.X, panel.Y - way.Y]));
            driver.Jump(panel.X - standing.X, panel.Y - standing.Y);
            driver.StopCreatures();
            ClearCreatures(driver);
            driver.Type($"o1insert\r{standing.Key}{card}\r");
        }
        Assert.Contains(Strings["ending-won"], driver.Text);
        Assert.Equal(10, driver.Events.OfType<Ultima3PlacedTextEvent>().Count());
        Assert.Equal(Ultima3Wait.AnyKey, driver.Session.Waiting);
        driver.Type(" ");
        Assert.True(driver.Session.Ended);
        Assert.Equal(Ultima3Wait.None, driver.Session.Waiting);

        // Afterwards the party stands in Sosaria at the castle, and can go on or be dispersed.
        Assert.Equal((0, 10, 53), (driver.Written[Party][2], driver.Written[Party][8], driver.Written[Party][9]));
        var startup = new Ultima3Startup(driver, module.StartupText());
        Type(startup, "  j\r");
        Assert.Equal(Ultima3StartupStage.Journey, startup.Stage);
        driver.Begin();
        Assert.Equal((Ultima3Place.Sosaria, (10, 53)), (driver.Session.Place, driver.At));
    }

    [Fact]
    public void AGameGoesOnFromEachPlaceItIsSaved()
    {
        if (module is null)
            return;
        foreach (var transport in new[] { Ultima3Transport.Foot, Ultima3Transport.Horse, Ultima3Transport.Ship })
        {
            var driver = OnGrass();
            driver.Session.Party.Transport = transport;
            var at = driver.At;
            driver.Type("q");
            var (party, map) = (driver.Written[Party], driver.Written[Sosaria]);
            driver.Begin();
            Assert.Equal((at, transport), (driver.At, driver.Session.Party.Transport));
            Assert.Equal(party, driver.Session.Party.ToFile());
            var resumed = driver.Session.Map.ToFile();
            // Beginning moves the moons on by one turn, and changes nothing else but the gate and Dawn.
            var changed = Enumerable.Range(0, map.Length).Where(i => map[i] != resumed[i]).ToArray();
            Assert.All(changed, i => Assert.True(i >= 0x1224 || map[i] is 0x88 or 0x04 or 0x18 or 0x0C));
        }
    }

    [Fact]
    public void EveryPlaceCanBeReached()
    {
        if (module is null)
            return;
        var sosaria = new Ultima3Map(module.OriginalFile(Sosaria)!);
        for (byte phase = 0; phase < 8; phase++)
        {
            var gate = Rules.MoonGate(phase);
            sosaria[gate.X, gate.Y] = 0x88;
        }
        var gates = Enumerable.Range(0, 8).Select(phase => Rules.MoonGate((byte)phase)).Select(gate => ((int)gate.X, (int)gate.Y)).ToArray();
        var walked = Flood(sosaria, (44, 20), wraps: true, (map, x, y) => IsWalkable(map[x, y]));
        var sailed = Flood(sosaria, (44, 20), wraps: true, IsOpenToShips);
        // A gate leads to each of the others in turn, and Evocare from one side of the snake to the other.
        var transported = Flood(sosaria, (44, 20), wraps: true, IsOpenToShips, [.. gates, (10, 0x38), (10, 0x3B)]);
        for (var place = 0; place < Places; place++)
        {
            var at = PlaceAt(place);
            output.WriteLine($"{Strings[$"place-file-{place}"]}: {(walked.Contains(at) ? "on foot" : sailed.Contains(at) ? "by ship" : "by moon gate or past the snake")}");
            Assert.Contains(at, transported);
        }
        for (var place = 0; place < FirstDungeon; place++)
        {
            var name = Strings[$"place-file-{place}"];
            var map = new Ultima3Map(module.OriginalFile(name)!);
            var open = Flood(map, place < Castles ? (0x20, 0x3E) : (1, 0x20), wraps: false, (cells, x, y) => IsPassable(cells[x, y]) || cells[x, y] == Door);
            for (var slot = 0; slot < Ultima3Map.CreatureCount; slot++)
            {
                if (map.CreatureTiles[slot] is not (Shopkeeper or LordBritish))
                    continue;
                int x = map.CreatureX[slot], y = map.CreatureY[slot];
                var reach = map.CreatureTiles[slot] == LordBritish ? 1 : 2;
                if (!directions.Any(way => open.Contains((x + way.X * reach, y + way.Y * reach))))
                    output.WriteLine($"{name}: {map.CreatureTiles[slot]:X2} at {x},{y} cannot be reached");
            }
            foreach (var panel in Cells(map, Panel))
                Assert.Contains(directions, way => open.Contains((panel.X + way.X, panel.Y + way.Y)));
        }
        var ambrosia = new Ultima3Map(module.OriginalFile("AMBROSIA.ULT")!);
        var island = Flood(ambrosia, (0x20, 0x36), wraps: true, (map, x, y) => IsWalkable(map[x, y]));
        var sea = Flood(ambrosia, (0x20, 0x36), wraps: true, (map, x, y) => IsOpenToShips(map, x, y) || map[x, y] == Door);
        foreach (var shrine in Cells(ambrosia, Shrine))
        {
            output.WriteLine($"Shrine {shrine}: {(island.Contains(shrine) ? "on foot" : "by ship or with keys")}");
            Assert.Contains(shrine, sea);
        }
        Assert.Contains(Cells(ambrosia, Whirlpool), sea.Contains);
    }

    private Ultima3Driver Enter(int place)
    {
        var (x, y) = PlaceAt(place);
        var driver = new Ultima3Driver(module!).Prepare(x, y).Begin();
        if (driver.Session.Map[x, y] == 0x0C)
            driver.Session.Map[x, y] = 0x18;
        driver.StopCreatures();
        return driver.Type(" e");
    }

    private (int X, int Y) PlaceAt(int place) =>
        Enumerable.Range(0, 64 * 64).Select(cell => (X: cell % 64, Y: cell / 64)).First(at => Rules.FindPlace((byte)at.X, (byte)at.Y) == place);

    private Ultima3Driver OnGrass()
    {
        var driver = new Ultima3Driver(module!).Prepare(44, 20).Begin();
        var (x, y) = Find(driver.Session.Map, (map, column, row) => column is > 5 and < 58 && row is > 5 and < 58 &&
            Enumerable.Range(-1, 3).All(dx => Enumerable.Range(-1, 3).All(dy => map[column + dx, row + dy] == Grass)));
        return driver.Visit(x, y);
    }

    private static void PlaceCreature(Ultima3Driver driver, int dx, int dy, byte tile, byte ground)
    {
        var map = driver.Session.Map;
        var (x, y) = (driver.Session.X + dx, driver.Session.Y + dy);
        (map.CreatureTiles[0], map.CreatureGrounds[0], map.CreatureX[0], map.CreatureY[0]) = (tile, ground, (byte)x, (byte)y);
        map[x, y] = tile;
    }

    private static void ClearCreatures(Ultima3Driver driver)
    {
        var map = driver.Session.Map;
        for (var slot = 0; slot < Ultima3Map.CreatureCount; slot++)
            if (map.CreatureTiles[slot] != 0)
            {
                map[map.CreatureX[slot], map.CreatureY[slot]] = map.CreatureGrounds[slot];
                map.CreatureTiles[slot] = 0;
            }
    }

    /// <summary>Everyone walks to the nearest foe's row or column and strikes. The party is kept alive.</summary>
    internal static void WinFight(Ultima3Driver driver)
    {
        for (var turn = 0; turn < 4000 && driver.Session.Battlefield is { } field; turn++)
        {
            Heal(driver);
            if (driver.Session.ActingMember < 0)
                break;
            var me = field.Members[driver.Session.ActingMember];
            var foe = field.Creatures.Where(creature => creature.HitPoints > 0)
                .MinBy(creature => Math.Abs(creature.X - me.X) + Math.Abs(creature.Y - me.Y))!;
            var (dx, dy) = (foe.X - me.X, foe.Y - me.Y);
            var way = Math.Abs(dx) > Math.Abs(dy) ? dx > 0 ? '>' : '<' : dy > 0 ? '_' : '^';
            // The strongest spell of either school, once the fight has gone on for a while, reaches foes behind a wall.
            var caster = driver.Member(driver.Session.ActingMember);
            caster.MagicPoints = 0x75;
            driver.Type(Math.Abs(dx) + Math.Abs(dy) == 1 ? $"a{way}" : turn > 40 && caster.Profession is (byte)'W' or (byte)'C' ? "cp" : $"{way}");
        }
        Assert.Null(driver.Session.Battlefield);
    }

    private static void Heal(Ultima3Driver driver)
    {
        foreach (var member in driver.Session.Party.Members)
            (member.HitPoints, member.Status, member.Food) = (member.MaximumHitPoints, Ultima3Character.Good, 0x9000);
    }

    private static int Experience(Ultima3Driver driver) => driver.Session.Party.Members.Sum(member => Ultima3Bcd.ToInt(member.Experience));

    private static void WaitForWind(Ultima3Driver driver)
    {
        for (var i = 0; i < 20000 && driver.Session.Wind != Ultima3Wind.West; i++)
        {
            driver.Session.Map.WhirlpoolDriftX = driver.Session.Map.WhirlpoolDriftY = 0;
            driver.Tick();
        }
    }

    private static void Set(Ultima3Driver driver, string field, byte[] map) => typeof(Ultima3Session)
        .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
        .SetValue(driver.Session, new Ultima3Map(map));

    private static void Write(Ultima3Driver driver, string name, byte[] content) => driver.Written[name] = content;

    private static byte[] Entry(Ultima3Driver driver, int index) =>
        driver.Written[Roster].AsSpan(index * Ultima3Character.Length, Ultima3Character.Length).ToArray();

    private static void Type(Ultima3Startup startup, string keys)
    {
        foreach (var key in keys)
            startup.Press(Key(key));
    }

    private static bool IsWalkable(byte cell) => cell >> 2 is > 0 and < 12 and not 4 or 33 or 34 or 62;
    private static bool IsOpenToShips(Ultima3Map map, int x, int y) => IsWalkable(map[x, y]) || map[x, y] is Water or Whirlpool;
    private static bool IsPassable(byte cell) => IsWalkable(cell) || cell >> 2 == 32;

    private static IEnumerable<(int X, int Y)> Cells(Ultima3Map map, byte cell) =>
        Enumerable.Range(0, Ultima3Map.CellCount).Select(i => (X: i % 64, Y: i / 64)).Where(at => map[at.X, at.Y] == cell);

    private static (int X, int Y) Find(Ultima3Map map, Func<Ultima3Map, int, int, bool> fits) =>
        Enumerable.Range(0, Ultima3Map.CellCount).Select(i => (X: i % 64, Y: i / 64)).First(at => fits(map, at.X, at.Y));

    private static HashSet<(int X, int Y)> Flood(Ultima3Map map, (int, int) from, bool wraps, Func<Ultima3Map, int, int, bool> open,
        params (int, int)[] linked)
    {
        HashSet<(int X, int Y)> found = [from, .. linked];
        var next = new Queue<(int X, int Y)>(found);
        while (next.TryDequeue(out var at))
            foreach (var (_, dx, dy) in directions)
            {
                var (x, y) = (at.X + dx, at.Y + dy);
                if (wraps)
                    (x, y) = (x & 63, y & 63);
                else if (x is < 0 or > 63 || y is < 0 or > 63)
                    continue;
                if (open(map, x, y) && found.Add((x, y)))
                    next.Enqueue((x, y));
            }
        return found;
    }
}
