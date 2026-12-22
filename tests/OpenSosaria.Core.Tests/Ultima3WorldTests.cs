using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

/// <summary>World, command, shop and shrine rules on a small made-up world. The recorded comparison is in Ultima3WorldReplayTests.</summary>
public class Ultima3WorldTests
{
    private const ushort Up = 0x4800, Right = 0x4D00, Left = 0x4B00, Enter = 0x1C0D;
    private const ushort Board = 0x3042, Exit = 0x2D58, EnterPlace = 0x1245, Hand = 0x2348, Join = 0x244A, Quit = 0x1051,
        Transact = 0x1454, Unlock = 0x1655, Steal = 0x1F53, Yell = 0x1559, Other = 0x184F, GetChest = 0x2247;
    private const byte Water = 0x00, Grass = 0x04, Forest = 0x0C, Mountain = 0x10, Towne = 0x18, Floor = 0x20, Chest = 0x24,
        Horse = 0x28, Ship = 0x2C, Letter = 0x94, Shopkeeper = 0x40, Guard = 0x48, LordBritish = 0x4C, Door = 0xB8, Shrine = 0xF8;
    private const byte StartX = 20, StartY = 20, TowneX = 30, TowneY = 31;

    [Fact]
    public void AStepCostsATurnAndCountsEachCharacter()
    {
        var world = new World();
        world.Press(Right);
        Assert.Equal((StartX + 1, StartY), (world.Session.X, world.Session.Y));
        Assert.Equal(2, world.Session.Party.Moves);
    }

    [Theory]
    [InlineData(Water)]
    [InlineData(Mountain)]
    public void SomeGroundCannotBeWalkedOnButTheTurnPasses(byte cell)
    {
        var world = new World();
        world.Map[StartX + 1, StartY] = cell;
        // Steps go by the last view, so it has to show the change first.
        world.Press(Ultima3Session.IdleKey, Right);
        Assert.Equal(StartX, world.Session.X);
        Assert.Contains("<invalid-move>", world.Text);
        Assert.Equal(4, world.Session.Party.Moves);
    }

    [Fact]
    public void SosariaJoinsAtItsEdges()
    {
        var world = new World(x: 63);
        world.Press(Right);
        Assert.Equal(0, world.Session.X);
    }

    [Fact]
    public void AForestHidesWhatIsBehindIt()
    {
        const byte hidden = 36;
        const int middle = 5 * 11 + 5;
        var world = new World();
        world.Map[StartX + 1, StartY] = Forest;
        world.Press(Ultima3Session.IdleKey);
        Assert.Equal(Forest >> 2, world.Session.View[middle + 1]);
        Assert.Equal(hidden, world.Session.View[middle + 2]);
        Assert.Equal(Grass >> 2, world.Session.View[middle - 2]);
    }

    [Fact]
    public void AHorseIsBoardedAndLeftWhereItStands()
    {
        var world = new World();
        world.Map[StartX, StartY] = Horse;
        world.Press(Board);
        Assert.Equal(Ultima3Transport.Horse, world.Session.Party.Transport);
        world.Press(Exit);
        Assert.Equal(Ultima3Transport.Foot, world.Session.Party.Transport);
        Assert.Equal(Horse, world.Map[StartX, StartY]);
    }

    [Fact]
    public void AShipNeedsWindAndWater()
    {
        var world = new World();
        world.Session.Party.Transport = Ultima3Transport.Ship;
        world.Map[StartX, StartY] = world.Map[StartX + 1, StartY] = Water;
        world.Press(Ultima3Session.IdleKey, Right);
        Assert.Equal(StartX, world.Session.X);
        Assert.Equal(Ultima3Wind.Calm, world.Session.Wind);
        for (var tick = 0; world.Session.Wind is Ultima3Wind.Calm or Ultima3Wind.East && tick < 10_000; tick++)
        {
            world.Session.Drift();
            world.Session.TurnWind();
        }
        world.Press(Right);
        Assert.Equal(StartX + 1, world.Session.X);
    }

    [Fact]
    public void ATowneIsEnteredSavedAndLeftAtItsEdge()
    {
        var world = new World(TowneX, TowneY);
        world.Map[TowneX, TowneY] = Towne;
        world.Press(Ultima3Session.IdleKey, EnterPlace);
        Assert.Equal(Ultima3Place.Towne, world.Session.Place);
        Assert.Equal((1, 0x20), (world.Session.X, world.Session.Y));
        Assert.Equal(["SOSARIA.ULT", "PARTY.ULT"], world.Files.Written);
        world.Press(Left);
        Assert.Equal(Ultima3Place.Sosaria, world.Session.Place);
        Assert.Equal((TowneX, TowneY), (world.Session.X, world.Session.Y));
    }

    [Fact]
    public void EachPromptTellsWhatItCanUse()
    {
        const ushort player = 0x0231, other = 0x0332, statsKey = 0x2C5A, escape = 0x011B;
        var world = new World();
        Assert.Equal((Ultima3Input.Command, 26), (world.Session.Expects, world.Session.ChoiceKeys.Length));
        world.Press(Hand);
        // Two are in the party.
        Assert.Equal((Ultima3Input.Choice, "12\u001b"), (world.Session.Expects, world.Session.ChoiceKeys));
        world.Press(player, other);
        Assert.Equal((Ultima3Input.Choice, "FGEWAQ\u001b"), (world.Session.Expects, world.Session.ChoiceKeys));
        world.Press((ushort)'G');
        Assert.Equal(Ultima3Input.Confirm, world.Session.Expects);
        world.Press(Enter);
        Assert.Equal(Ultima3Input.Number, world.Session.Expects);
        world.Press((ushort)'0', Enter, Unlock);
        Assert.Equal(Ultima3Input.Direction, world.Session.Expects);
        world.Press(escape, statsKey, player);
        Assert.Equal(Ultima3Input.More, world.Session.Expects);
        world.Press(escape, Yell, player);
        Assert.Equal(Ultima3Input.Text, world.Session.Expects);
        world.Press(Enter);
        Assert.Equal(Ultima3Input.Command, world.Session.Expects);
    }

    [Fact]
    public void QuitSavesAndStopsPlay()
    {
        var world = new World();
        world.Press(Quit);
        Assert.Equal(["SOSARIA.ULT", "PARTY.ULT"], world.Files.Written);
        Assert.Equal((true, true, Ultima3Wait.None), (world.Session.HasQuit, world.Session.Ended, world.Session.Waiting));
    }

    [Fact]
    public void QuitIsRefusedInATowne()
    {
        var world = new World();
        world.EnterTowne();
        world.Press(Quit);
        Assert.Equal((false, Ultima3Wait.Command), (world.Session.HasQuit, world.Session.Waiting));
    }

    [Fact]
    public void PoisonAndGasAreCommonAndABombLeavesNoLoot()
    {
        var kinds = new Dictionary<string, int> { ["acid"] = 0, ["poison"] = 0, ["gas"] = 0, ["bomb"] = 0 };
        const int chests = 2000;
        var random = new Random(3);
        for (var i = 0; i < chests; i++)
        {
            var seed = new byte[Ultima3Random.StateLength];
            random.NextBytes(seed);
            var world = new World(seeds: seed);
            world.Session.Party.Members[0].Dexterity = 0;
            world.Map[StartX, StartY] = Chest + 1;
            world.Press(GetChest, '1');
            var text = world.Text;
            foreach (var kind in kinds.Keys.Where(kind => text.Contains($"<trap-{kind}>")).ToArray())
                kinds[kind]++;
            Assert.NotEqual(text.Contains("<trap-bomb>"), text.Contains("<loot-gold>"));
        }
        // Half the chests are trapped: 9 in 16 of those with acid, 3 each with poison and gas, 1 with a bomb.
        Assert.InRange(kinds["acid"], 480, 640);
        Assert.InRange(kinds["poison"], 145, 230);
        Assert.InRange(kinds["gas"], 145, 230);
        Assert.InRange(kinds["bomb"], 35, 95);
    }

    [Fact]
    public void HungerHurtsAndTheLastDeathEndsTheGame()
    {
        var world = new World();
        foreach (var member in world.Session.Party.Members.Take(2))
            (member.Food, member.FoodFraction, member.HitPoints) = (0, 0, 0x0004);
        world.Press(Ultima3Session.IdleKey);
        Assert.Contains("<starving>", world.Text);
        Assert.True(world.Session.Ended);
        Assert.Equal(Ultima3Wait.None, world.Session.Waiting);
        Assert.Contains("PARTY.ULT", world.Files.Written);
    }

    [Theory]
    [InlineData('W', 1)]
    [InlineData('D', 2)]
    [InlineData('F', 0)]
    public void MagicReturnsByProfession(char profession, int gained)
    {
        var world = new World();
        var member = world.Session.Party.Members[0];
        (member.Profession, member.MagicPoints, member.Intelligence, member.Wisdom) = ((byte)profession, 0, 0x50, 0x50);
        world.Press(Ultima3Session.IdleKey);
        Assert.Equal(gained, member.MagicPoints);
    }

    [Fact]
    public void ACreatureThatReachesThePartyStartsCombatAndLeavesAChest()
    {
        var world = new World();
        world.Add(0, 0x60, StartX + 1, StartY);
        world.Press(Ultima3Session.IdleKey);
        Assert.Equal(Ultima3Place.Combat, world.Session.Place);
        Assert.Equal(Chest | Grass >> 2, world.Map[StartX + 1, StartY]);
        Assert.Equal(0, world.Map.CreatureTiles[0]);
    }

    [Fact]
    public void JoinGoldGivesEverythingToOne()
    {
        var world = new World();
        world.Press(Join, '2');
        Assert.Equal((0, 0x0400), (world.Session.Party.Members[0].Gold, world.Session.Party.Members[1].Gold));
    }

    [Fact]
    public void HandMovesFoodAndRefusesMoreThanThereIs()
    {
        var world = new World();
        world.Press(Hand, '1', '2', 'F', Enter, '5', '0', Enter);
        Assert.Equal((0x0050, 0x0150), (world.Session.Party.Members[0].Food, world.Session.Party.Members[1].Food));
        world.Press(Hand, '1', '2', 'F', Enter, '9', '9', Enter);
        Assert.Contains("<hand-not-enough>", world.Text);
        Assert.Equal(0x0050, world.Session.Party.Members[0].Food);
    }

    [Fact]
    public void ADoorOpensToTheSideForOneKey()
    {
        var world = new World();
        world.Session.Party.Members[0].Keys = 2;
        world.Map[StartX + 1, StartY] = Door;
        world.Press(Unlock, Right, '1');
        Assert.Equal((Grass, 1), (world.Map[StartX + 1, StartY], world.Session.Party.Members[0].Keys));
    }

    [Fact]
    public void AChestIsEmptiedAndItsGroundComesBack()
    {
        var world = new World();
        world.Map[StartX, StartY] = Chest + 1;
        world.Press(GetChest, '1');
        Assert.Equal(Grass, world.Map[StartX, StartY]);
        Assert.True(world.Session.Party.Members[0].Gold > 0x0200);
    }

    [Fact]
    public void AThiefTakesTheChestBehindTheCounterOrIsTurnedAway()
    {
        var (taken, warned) = (0, 0);
        for (byte seed = 0; seed < 40; seed++)
        {
            var world = new World(seed: seed);
            (world.Session.Party.Members[0].Profession, world.Session.Party.Members[0].Dexterity) = ((byte)'T', 0x50);
            world.Map[StartX, StartY - 1] = Letter;
            world.Map[StartX, StartY - 3] = Chest;
            world.Press(Steal, '1', Up);
            taken += world.Map[StartX, StartY - 3] == Floor ? 1 : 0;
            warned += world.Text.Contains("<watch-out>") ? 1 : 0;
        }
        Assert.InRange(taken, 20, 39);
        Assert.InRange(warned, 1, 10);
    }

    [Theory]
    [InlineData('A', false, true)]
    [InlineData('R', false, true)]
    [InlineData('A', true, false)]
    [InlineData('R', true, true)]
    [InlineData('F', false, false)]
    public void AnAlchemistStealsAsWellAsARanger(char profession, bool asProgram, bool skilled)
    {
        var taken = 0;
        const int tries = 1000;
        var random = new Random(9);
        for (var i = 0; i < tries; i++)
        {
            var seeds = new byte[Ultima3Random.StateLength];
            random.NextBytes(seeds);
            var world = new World(seeds: seeds, asProgram: asProgram);
            // Without dexterity only the profession's skill is left: 64 chances in 255.
            (world.Session.Party.Members[0].Profession, world.Session.Party.Members[0].Dexterity) = ((byte)profession, 0);
            world.Map[StartX, StartY - 1] = Letter;
            world.Map[StartX, StartY - 3] = Chest;
            world.Press(Steal, '1', Up);
            taken += world.Map[StartX, StartY - 3] == Floor ? 1 : 0;
        }
        if (skilled)
            Assert.InRange(taken, 200, 300);
        else
            Assert.Equal(0, taken);
    }

    [Theory]
    [InlineData(0x0150, 0x0200, 0, 0x0250)]
    [InlineData(0x0150, 0x0099, 0, 0x0150)]
    [InlineData(0x0550, 0x0900, 0, 0x0550)]
    [InlineData(0x0550, 0x0900, 0x80, 0x0650)]
    [InlineData(0x2500, 0x9900, 0x80, 0x2500)]
    public void LordBritishRewardsExperience(int maximum, int experience, byte marks, int expected)
    {
        var world = new World();
        var member = world.Session.Party.Members[0];
        (member.MaximumHitPoints, member.HitPoints) = ((ushort)maximum, 1);
        (member.Experience, member.MarksAndCards) = ((ushort)experience, marks);
        world.EnterTowne();
        world.Add(0, LordBritish, 2, 0x20);
        world.Press(Transact, '1', Right);
        Assert.Equal(expected, member.MaximumHitPoints);
    }

    [Fact]
    public void TheGrocerSellsOneRationForOneGold()
    {
        var world = Shop(1);
        var customer = world.Session.Party.Members[0];
        customer.Food = 0x0100;
        world.Press('5', '0', Enter);
        Assert.Equal((0x0150, 0x0150), (customer.Gold, customer.Food));
    }

    [Fact]
    public void TheHealerCuresPoisonForAHundred()
    {
        var world = Shop(2);
        world.Session.Party.Members[1].Status = Ultima3Character.Poisoned;
        world.Press('1', Enter, 'Y', Enter, '2');
        Assert.Equal(Ultima3Character.Good, world.Session.Party.Members[1].Status);
        Assert.Equal(0x0100, world.Session.Party.Members[0].Gold);
    }

    [Fact]
    public void AnOracleTakesALargeOfferingWithoutAVerse()
    {
        var world = Shop(6);
        world.Session.Party.Members[0].Gold = 0x1500;
        world.Press('1', '2', Enter);
        Assert.Equal(0x0300, world.Session.Party.Members[0].Gold);
        Assert.DoesNotContain("<oracle-verse", world.Text);
        Assert.Contains("<oracle-more>", world.Text);
    }

    [Theory]
    [InlineData(0x40, true)]
    [InlineData(0x00, false)]
    public void TheSnakeLetsTheMarkThrough(byte marks, bool passes)
    {
        const byte snakeX = 0x0A, north = 0x38, south = 0x3B;
        var world = new World(snakeX, north);
        world.Session.Party.Members[0].MarksAndCards = marks;
        world.Press([Yell, '1', .. World.Type("alpha"), Enter]);
        Assert.Equal(passes ? south : north, world.Session.Y);
    }

    [Fact]
    public void AShrineRaisesItsAttributeToTheRacesLimit()
    {
        var world = new World();
        world.Session.Party.Place = Ultima3Place.Ambrosia;
        world.Map[StartX, StartY] = Shrine;
        world.Session.Party.Members[0].Gold = 0x2000;
        world.Press(EnterPlace, '1', '1', '5', Enter);
        // Strength from 50 by 15, up to the made-up limit of 60.
        Assert.Equal((0x60, 0x0500), (world.Session.Party.Members[0].Strength, world.Session.Party.Members[0].Gold));
        Assert.Equal(Ultima3Place.Ambrosia, world.Session.Place);
    }

    [Fact]
    public void AShrineHidesOneCard()
    {
        var world = new World(x: StartX + 1);
        world.Map[StartX + 1, StartY] = Shrine;
        world.Press(Ultima3Session.IdleKey);
        world.Press([Other, '1', .. World.Type("delta"), Enter]);
        Assert.Equal(2, world.Session.Party.Members[0].MarksAndCards);
    }

    /// <summary>A towne shop with the first character at its counter. The counter stands to the north.</summary>
    private static World Shop(byte row)
    {
        var world = new World();
        world.EnterTowne();
        world.Press(Right);
        for (var i = 0x20; i > 0x20 - 8 + row; i--)
            world.Press(Up);
        world.Map[2, world.Session.Y - 1] = Letter;
        world.Map[2, world.Session.Y - 2] = Shopkeeper;
        world.Press(Transact, '1', Up);
        return world;
    }

    /// <summary>Two fighters on a plain of grass, one towne, and rules made up for these tests.</summary>
    private sealed class World
    {
        private readonly StringBuilder printed = new();

        public World(byte x = StartX, byte y = StartY, byte seed = 7, byte[]? seeds = null, bool asProgram = false)
        {
            Files = new(x, y);
            byte[] places = new byte[38];
            (places[0], places[1]) = (TowneX, TowneY);
            var tables = new Dictionary<string, byte[]>
            {
                ["place-locations"] = places,
                ["moon-gate-x"] = [50, 51, 52, 53, 54, 55, 56, 57], ["moon-gate-y"] = [50, 50, 50, 50, 50, 50, 50, 50],
                ["spawn-tiles"] = [0x60], ["spawn-grounds"] = [Mountain],
                ["drift-x"] = [0, 1], ["drift-y"] = [1, 0],
                ["magic-words"] = Encoding.ASCII.GetBytes("ALPHA     BETA      GAMMA     DELTA     EPSILON   ZETA      "),
                ["race-letters"] = [(byte)'H'], ["shrine-limits"] = [0x60, 0x60, 0x60, 0x60],
                ["figure-professions"] = [(byte)'F'], ["figure-tiles"] = [20],
                ["foe-strength"] = [.. Enumerable.Repeat((byte)0x20, 16)]
            };
            Session = new(Files, new(new NameText()), new(seeds ?? [.. Enumerable.Repeat(seed, Ultima3Random.StateLength)]), new(tables))
            {
                PlaysAsProgram = asProgram
            };
            Session.StartWorld();
        }

        public Memory Files { get; }
        public Ultima3Session Session { get; }
        public Ultima3Map Map => Session.Map;
        public string Text
        {
            get
            {
                foreach (var value in Session.TakeEvents())
                    if (value is Ultima3TextEvent added)
                        printed.Append(added.Text);
                return printed.ToString();
            }
        }

        public void Press(params ushort[] keys)
        {
            foreach (var key in keys)
                Session.Press(key);
        }

        public static IEnumerable<ushort> Type(string word) => word.Select(letter => (ushort)letter);

        public void EnterTowne()
        {
            Session.Party.Place = Ultima3Place.Sosaria;
            while (Session.X != TowneX)
                Press(Right);
            while (Session.Y != TowneY)
                Press(0x5000);
            Map[TowneX, TowneY] = Towne;
            Press(Ultima3Session.IdleKey, EnterPlace);
            Assert.Equal(Ultima3Place.Towne, Session.Place);
        }

        public void Add(int slot, byte tile, int x, int y)
        {
            Map.CreatureTiles[slot] = tile;
            (Map.CreatureX[slot], Map.CreatureY[slot], Map.CreatureGrounds[slot]) = ((byte)x, (byte)y, Map[x, y]);
            Map[x, y] = tile;
        }
    }

    /// <summary>Every text is its own name, so a test can look for it.</summary>
    private sealed class NameText : IReadOnlyDictionary<string, string>
    {
        public string this[string key] => $"<{key}>";
        public bool TryGetValue(string key, [MaybeNullWhen(false)] out string value) => (value = this[key]) is not null;
        public bool ContainsKey(string key) => true;
        public IEnumerable<string> Keys => [];
        public IEnumerable<string> Values => [];
        public int Count => 0;
        public IEnumerator<KeyValuePair<string, string>> GetEnumerator() => Enumerable.Empty<KeyValuePair<string, string>>().GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class Memory : IUltima3Files
    {
        private readonly Dictionary<string, byte[]> files = [];
        public List<string> Written { get; } = [];

        public Memory(byte x, byte y)
        {
            var party = new Ultima3Party(new byte[Ultima3Party.Length]) { Transport = Ultima3Transport.Foot, Size = 2 };
            (party.SosariaX, party.SosariaY) = (x, y);
            foreach (var member in party.Members.Take(2))
            {
                member.Record[0] = (byte)'A';
                (member.Status, member.Race, member.Profession) = (Ultima3Character.Good, (byte)'H', (byte)'F');
                (member.Strength, member.Dexterity, member.Intelligence, member.Wisdom) = (0x50, 0x50, 0x50, 0x50);
                (member.HitPoints, member.MaximumHitPoints, member.Food, member.Gold) = (0x0100, 0x0150, 0x0100, 0x0200);
                member.FoodFraction = 0x99;
            }
            files["PARTY.ULT"] = party.ToFile();
        }

        public byte[] Read(string name) => files.TryGetValue(name, out var content) ? content :
            name.StartsWith("CNFLCT", StringComparison.Ordinal) ? new byte[Ultima3Battlefield.FileLength] : Plain();
        public void Write(string name, ReadOnlySpan<byte> content)
        {
            Written.Add(name);
            files[name] = content.ToArray();
        }

        private static byte[] Plain()
        {
            var map = new byte[Ultima3Map.Length];
            map.AsSpan(0, Ultima3Map.CellCount).Fill(Grass);
            return map;
        }
    }
}
