using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;

namespace OpenSosaria.Core.Tests;

/// <summary>
/// Fights, spells and dungeons on made-up fields and levels. The comparison with the player's program is in
/// Ultima3BattleReplayTests.
/// </summary>
public class Ultima3BattleTests
{
    private const ushort Up = 0x4800, Down = 0x5000, Left = 0x4B00, Right = 0x4D00, Enter = 0x1C0D, Escape = 0x011B;
    private const ushort A = 0x1E41, B = 0x3042, C = 0x2E43, D = 0x2044, I = 0x1749, J = 0x244A, K = 0x254B, N = 0x314E;
    private const byte Orc = 24, Skeleton = 25, Pirate = 15, Grass = 1;

    [Fact]
    public void AKillGivesExperienceAndEndsTheFight()
    {
        var game = new Game(strength: 0x99);
        game.Fight(Orc);
        Assert.NotNull(game.Session.Battlefield);
        Assert.Equal(Ultima3Place.Combat, game.Session.Place);
        game.PlaceNextToFirst(hitPoints: 1);
        game.UntilDone(A, Up);
        Assert.Null(game.Session.Battlefield);
        Assert.Equal(Ultima3Place.Sosaria, game.Session.Place);
        Assert.Equal(0x10, game.Session.Party.Members[0].Experience);
        Assert.Contains("<combat-victory>", game.Text);
    }

    [Fact]
    public void AThrownDaggerIsUsedUpAndTheLastOneLeavesBareHands()
    {
        var game = new Game();
        game.Member.Weapons[0] = 1;
        game.Member.Weapons[1] = 1;
        game.Fight(Orc);
        game.PlaceNextToFirst(hitPoints: 0);
        game.Session.Battlefield!.Creatures[7].HitPoints = 200;
        game.Press(A, Down);
        Assert.Equal(0, game.Member.Weapons[1]);
        Assert.Equal(0, game.Member.Weapons[0]);
    }

    [Fact]
    public void AStepIsRefusedOnWaterAndTheTurnIsGone()
    {
        var game = new Game(ground: 0);
        game.Fight(Orc);
        var (x, y) = (game.Session.Battlefield!.Members[0].X, game.Session.Battlefield.Members[0].Y);
        game.Press(Right);
        Assert.Equal((x, y), (game.Session.Battlefield!.Members[0].X, game.Session.Battlefield.Members[0].Y));
        Assert.Contains("<invalid-move>", game.Text);
    }

    [Theory]
    [InlineData(Orc, Ultima3Transport.Foot, "CNFLCT-G.ULT", Orc)]
    [InlineData(Orc, Ultima3Transport.Ship, "CNFLCT-R.ULT", Orc)]
    [InlineData(13, Ultima3Transport.Ship, "CNFLCT-Q.ULT", 13)]
    [InlineData(13, Ultima3Transport.Foot, "CNFLCT-M.ULT", 13)]
    [InlineData(Pirate, Ultima3Transport.Ship, "CNFLCT-S.ULT", 23)]
    [InlineData(Pirate, Ultima3Transport.Foot, "CNFLCT-A.ULT", 23)]
    public void TheFieldFollowsTheFoeAndTheTransport(byte foe, Ultima3Transport transport, string file, byte fought)
    {
        var game = new Game();
        game.Session.Party.Transport = transport;
        game.Fight(foe);
        Assert.Equal(file, game.Files.LastRead);
        Assert.Equal(fought, game.Session.Foe);
    }

    [Fact]
    public void HungerThatTakesTheLastMemberEndsTheGameInsteadOfTurningForEver()
    {
        var game = new Game();
        game.Fight(Orc);
        foreach (var creature in game.Session.Battlefield!.Creatures)
            creature.HitPoints = 0;
        // One creature shut in far away, so nobody strikes.
        var field = game.Session.Battlefield;
        (field.Creatures[0].HitPoints, field.Creatures[0].X, field.Creatures[0].Y) = (200, 0, 0);
        foreach (var (x, y) in new[] { (1, 0), (0, 1), (1, 1) })
            field[x, y] = 35;
        (game.Member.Food, game.Member.FoodFraction, game.Member.HitPoints) = (0, 0, 1);
        for (var turn = 0; turn < 8 && !game.Session.Ended; turn++)
            game.Press(Ultima3Session.IdleKey);
        Assert.True(game.Session.Ended);
        Assert.Contains("<all-out>", game.Text);
    }

    [Fact]
    public void RepondTurnsOnlyOrcsAndIsTriedOnce()
    {
        var game = new Game(profession: 'W');
        game.Fight(Skeleton);
        game.Press(C, A);
        Assert.Contains("<spell-failed>", game.Text);
    }

    [Fact]
    public void ASpellCostsFivePointsALetterAndIsPaidForWhenItFails()
    {
        var game = new Game(profession: 'W');
        game.Member.MagicPoints = 0x50;
        // Dor Acron outside a dungeon.
        game.Run("CastCommand");
        game.Press(Digit(1), D);
        Assert.Equal(0x35, game.Member.MagicPoints);
        Assert.Contains("<spell-failed>", game.Text);
    }

    [Fact]
    public void ASpellBeyondTheMagicPointsIsRefusedForNothing()
    {
        var game = new Game(profession: 'W');
        game.Member.MagicPoints = 0x10;
        game.Run("CastCommand");
        game.Press(Digit(1), D);
        Assert.Equal(0x10, game.Member.MagicPoints);
        Assert.Contains("<spell-too-weak>", game.Text);
    }

    [Fact]
    public void FalDiviPaysForThePrayerToo()
    {
        var game = new Game(profession: 'W');
        game.Member.MagicPoints = 0x99;
        game.Member.HitPoints = 1;
        game.Run("CastCommand");
        game.Press(Digit(1), J, C, Digit(1));
        Assert.Equal(0x99 - 0x55, game.Member.MagicPoints);
        Assert.True(game.Member.HitPoints >= 0x11);
    }

    [Fact]
    public void FalDiviFailsOneTimeInFourBeforeThePrayerIsAskedFor()
    {
        var failed = 0;
        const int casts = 1000;
        var random = new Random(5);
        for (var i = 0; i < casts; i++)
        {
            var game = Caster('W', random);
            game.Press(Digit(1), J);
            if (!game.Text.Contains("<spell-failed>"))
                continue;
            failed++;
            Assert.Equal(0x99 - 0x45, game.Member.MagicPoints);
        }
        Assert.InRange(failed, 200, 300);
    }

    [Fact]
    public void ApparUnemAlwaysOpensTheChest()
    {
        var random = new Random(6);
        for (var i = 0; i < 100; i++)
        {
            var game = Caster('C', random);
            game.Session.Map[game.Session.X, game.Session.Y] = 0x24;
            game.Press(Digit(1), B);
            Assert.Contains("<loot-gold>", game.Text);
            Assert.DoesNotContain("<trap-", game.Text);
        }
    }

    [Theory]
    [InlineData('W', true)]
    [InlineData('C', false)]
    public void OnlyTheWizardsLastSpellKillsEveryFoe(char profession, bool all)
    {
        const ushort o = 0x184F, p = 0x1950;
        var random = new Random(7);
        var cleared = 0;
        const int casts = 100;
        for (var i = 0; i < casts; i++)
        {
            var game = Caster(profession, random, start: false);
            game.Fight(Orc);
            foreach (var creature in game.Session.Battlefield!.Creatures)
                creature.HitPoints = byte.MaxValue;
            game.Press(C, all ? p : o);
            if (game.Text.Contains("<combat-victory>"))
                cleared++;
        }
        Assert.True(all ? cleared == casts : cleared < casts / 2, $"{cleared} of {casts}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoxumStrikesEveryFoeUnlessPlayedAsTheProgram(bool asProgram)
    {
        const int casts = 100;
        var random = new Random(8);
        var cleared = 0;
        for (var i = 0; i < casts; i++)
        {
            var game = Caster('W', random, start: false, asProgram);
            game.Fight(Orc);
            foreach (var creature in game.Session.Battlefield!.Creatures)
                creature.HitPoints = 75;
            game.Press(C, K);
            if (game.Text.Contains("<combat-victory>"))
                cleared++;
        }
        Assert.True(asProgram ? cleared < casts / 2 : cleared == casts, $"{cleared} of {casts}");
    }

    private static Game Caster(char profession, Random random, bool start = true, bool asProgram = false)
    {
        var seed = new byte[Ultima3Random.StateLength];
        random.NextBytes(seed);
        var game = new Game(profession, seed: seed, asProgram: asProgram);
        game.Member.MagicPoints = 0x99;
        if (start)
            game.Run("CastCommand");
        return game;
    }

    [Fact]
    public void ATorchLightsTheViewForItsTurns()
    {
        var game = new Game();
        game.EnterDungeon();
        Assert.Null(game.Session.DungeonView);
        game.Member.Torches = 1;
        game.Press(I, Digit(1));
        Assert.Equal(254, game.Session.Light);
        Assert.NotNull(game.Session.DungeonView);
    }

    [Fact]
    public void LaddersLeadDownUpAndOut()
    {
        var game = new Game();
        game.Dungeon[(0 * 16 + 1) * 16 + 1] = 0x30;
        game.Dungeon[(1 * 16 + 1) * 16 + 1] = 0x10;
        game.EnterDungeon();
        game.Press(D);
        Assert.Equal(1, game.Session.Level);
        game.Press(K);
        Assert.Equal(0, game.Session.Level);
        game.Press(K);
        Assert.Equal(Ultima3Place.Sosaria, game.Session.Place);
    }

    [Theory]
    [InlineData(0x80, 1, 1)]
    [InlineData(0xA0, 2, 1)]
    [InlineData(0xC0, 2, 1)]
    public void DoorsLetThePartyForwardButNotBack(byte cell, int ahead, int behind)
    {
        var game = new Game();
        game.Dungeon[16 + 2] = cell;
        game.Dungeon[16 + 0] = cell;
        game.EnterDungeon();
        game.Press(Down);
        Assert.Equal(behind, game.Session.X);
        game.Press(Up);
        Assert.Equal(ahead, game.Session.X);
    }

    [Fact]
    public void TheWindPutsTheLightOut()
    {
        var game = new Game();
        game.Dungeon[16 + 2] = 3;
        game.EnterDungeon();
        game.Member.Torches = 1;
        game.Press(I, Digit(1), Up);
        Assert.Equal(0, game.Session.Light);
        Assert.Contains("<dungeon-wind>", game.Text);
    }

    [Theory]
    [InlineData(5, 'P', 0x0100, 'G', 0x0200)] // column 5 heals
    [InlineData(6, 'G', 0x0100, 'G', 0x0075)] // acid
    [InlineData(7, 'P', 0x0100, 'G', 0x0100)] // cures
    [InlineData(4, 'G', 0x0100, 'P', 0x0100)] // poison
    public void AFountainsColumnDecides(int column, char before, int hitPoints, char after, int left)
    {
        var game = new Game();
        for (var x = 2; x < column; x++)
            game.Dungeon[16 + x] = 0x40;
        game.Dungeon[16 + column] = 2;
        game.EnterDungeon();
        for (var x = 1; x < column; x++)
            game.Press(Up);
        (game.Member.Status, game.Member.HitPoints, game.Member.MaximumHitPoints) = ((byte)before, (ushort)hitPoints, 0x200);
        game.Press(Digit(1));
        if (column == 5)
            Assert.Equal(before, (char)game.Member.Status);
        else
            Assert.Equal(after, (char)game.Member.Status);
        Assert.Equal(left, game.Member.HitPoints);
        game.Press(Digit(0));
        Assert.Equal(Ultima3Place.Dungeon, game.Session.Place);
    }

    [Fact]
    public void AMysticWritingIsReadOnce()
    {
        var game = new Game();
        game.Dungeon[16 + 2] = 8;
        game.Dungeon[2048] = 16;
        "RUNES"u8.CopyTo(game.Dungeon.AsSpan(2048 + 16));
        game.EnterDungeon();
        game.Press(Up);
        Assert.Contains("<dungeon-writing>RUNES", game.Text);
        Assert.Equal(0, game.Session.DungeonPlan()[16 + 2]);
    }

    [Fact]
    public void AWallAheadHidesWhatIsBehindIt()
    {
        var art = Art();
        var open = new Ultima3Dungeon(new byte[Ultima3Dungeon.Length]);
        open[0, 5, 2] = 0x80;
        var shut = new Ultima3Dungeon(new byte[Ultima3Dungeon.Length]);
        shut[0, 5, 2] = 0x80;
        shut[0, 5, 4] = 0x80;
        // Cell 4 is one step ahead and cell 12 is two in this made-up table.
        Assert.Single(art.View(open, 0, 5, 5, 0).Shapes);
        Assert.Single(art.View(shut, 0, 5, 5, 0).Shapes);
        Assert.NotEqual(art.View(open, 0, 5, 5, 0).Shapes, art.View(shut, 0, 5, 5, 0).Shapes);
        Assert.Empty(art.View(shut, 0, 5, 5, 2).Shapes);
    }

    [Fact]
    public void ALineLeavesOutItsFirstPixel()
    {
        var painted = new List<(int, int)>();
        new Ultima3DungeonView([new(Ultima3DungeonShapeKind.Line, 10, 20, 14, 22)]).Paint((x, y, _) => painted.Add((x, y)));
        Assert.Equal([(11, 21), (12, 21), (13, 22), (14, 22)], painted);
    }

    [Theory]
    [InlineData(true, 8)]
    [InlineData(false, 0)]
    public void ANoiseMovesChanceOnOnlyWhileTheSoundIsOn(bool on, int draws)
    {
        const byte step = 0xF6;
        var game = new Game();
        var expected = new Ultima3Random(game.Session.Random.Snapshot());
        for (var i = 0; i < draws; i++)
            expected.Next(1);
        const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        typeof(Ultima3Session).GetProperty(nameof(Ultima3Session.SoundOn), any)!.SetValue(game.Session, on);
        typeof(Ultima3Session).GetMethod("Sound", any)!.Invoke(game.Session, [step, (ushort)0, Ultima3Occasion.AsCue]);
        Assert.Equal(expected.Snapshot(), game.Session.Random.Snapshot());
        Assert.Equal(on ? 1 : 0, game.Session.TakeEvents().Count);
    }

    [Fact]
    public void TheEndingSavesThePartyInSosariaAndStops()
    {
        var game = new Game();
        game.Session.Party.Place = Ultima3Place.Castle;
        game.Run("RunExodusEnding");
        Assert.Equal(["PARTY.ULT"], game.Files.Written);
        Assert.Equal(0, game.Files.Content["PARTY.ULT"][2]);
        Assert.False(game.Session.Ended);
        game.Press(Enter);
        Assert.True(game.Session.Ended);
    }

    private static ushort Digit(int number) => (ushort)('0' + number);

    /// <summary>A drawing file with one-column walls, whose cells lie straight ahead: 4 at one step, 12 at two, 24 at three.</summary>
    private static Ultima3DungeonArt Art()
    {
        var data = new byte[Ultima3DungeonArt.Length];
        for (var cell = 0; cell < 32; cell++)
        {
            (data[7 + cell], data[0x27 + cell]) = (100, 0);
            data[0x47 + (cell < 21 ? cell : 0) * 8] = 0xFF;
            data[0xF3 + (cell < 21 ? cell : 0) * 4] = 0xFF;
            var wall = 0x147 + cell * 8;
            (data[wall], data[wall + 2], data[wall + 4], data[wall + 5], data[wall + 6]) = ((byte)cell, 1, 1, 1, 1);
        }
        (data[7], data[7 + 4], data[7 + 12], data[7 + 24]) = (0, 0, 0, 0);
        (data[0x27 + 4], data[0x27 + 12], data[0x27 + 24]) = (0xFF, 0xFE, 0xFD);
        return new(data);
    }

    private sealed class Game
    {
        private readonly StringBuilder printed = new();

        public Game(char profession = 'F', byte strength = 0x20, byte ground = Grass, byte[]? seed = null, bool asProgram = false)
        {
            var party = new byte[Ultima3Party.Length];
            (party[0], party[7], party[8], party[9]) = ((byte)Ultima3Transport.Foot, 1, 20, 20);
            var member = party.AsSpan(18, 64);
            (member[0], member[0x11], member[0x12], member[0x13], member[0x17]) = ((byte)'X', (byte)'G', strength, 0x99, (byte)profession);
            (member[0x14], member[0x15], member[0x1B], member[0x1D], member[0x22]) = (0x50, 0x50, 1, 2, 9);
            var field = new byte[Ultima3Battlefield.FileLength];
            field.AsSpan(0, Ultima3Battlefield.CellCount).Fill(ground);
            for (var i = 0; i < 8; i++)
                (field[0x80 + i], field[0x88 + i]) = ((byte)(i + 1), 0);
            for (var i = 0; i < 4; i++)
                (field[0xA0 + i], field[0xA4 + i]) = ((byte)(i + 4), 8);
            var map = new byte[Ultima3Map.Length];
            map.AsSpan(0, Ultima3Map.CellCount).Fill(Grass << 2);
            Files = new(new()
            {
                ["PARTY.ULT"] = party, ["SOSARIA.ULT"] = map, ["DUNGEON.DAT"] = new byte[Ultima3DungeonArt.Length]
            }, field);
            // The first turn of a dungeon would start a fight in an empty cell, so chests lie everywhere.
            Dungeon.AsSpan(0, 2048).Fill(0x40);
            var tables = new Dictionary<string, byte[]>
            {
                ["foe-strength"] = [.. Enumerable.Repeat((byte)16, 16)], ["foe-experience"] = [.. Enumerable.Repeat((byte)0x10, 16)],
                ["figure-professions"] = [(byte)'F', (byte)'W'], ["figure-tiles"] = [40, 41], ["ending-patterns"] = [0xFF, 0xFF],
                ["place-locations"] = new byte[38], ["moon-gate-x"] = new byte[8], ["moon-gate-y"] = new byte[8],
                ["spawn-tiles"] = [Orc << 2], ["spawn-grounds"] = [0xFF],
                ["weapon-limits"] = [.. Enumerable.Repeat((byte)'P', 11)], ["profession-letters"] = [(byte)'F']
            };
            Session = new(Files, new(new NameText()), new(seed ?? [.. Enumerable.Range(1, 16).Select(i => (byte)(i * 13))]), new(tables))
            {
                PlaysAsProgram = asProgram
            };
            Session.Map.Raw[..Ultima3Map.CellCount].Fill(Grass << 2);
        }

        public byte[] Dungeon { get; } = new byte[Ultima3Dungeon.Length];
        public Memory Files { get; }
        public Ultima3Session Session { get; }
        public Ultima3Character Member => Session.Party.Members[0];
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

        /// <summary>Starts one of the session's own routines.</summary>
        public void Run(string routine, params object[] arguments) => Session.Start(() => (Task)typeof(Ultima3Session)
            .GetMethod(routine, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(Session, arguments)!);
        public void Fight(byte foe) => Run("RunCombat", 0, foe, Grass);

        public void EnterDungeon()
        {
            Files.Content["D.ULT"] = Dungeon;
            Run("RunDungeon", "D.ULT");
        }

        public void Press(params ushort[] keys)
        {
            foreach (var key in keys)
                Session.Press(key);
        }

        /// <summary>Attacks until the fight is over. A blow can miss.</summary>
        public void UntilDone(params ushort[] keys)
        {
            for (var i = 0; i < 50 && Session.Battlefield is { } field; i++)
            {
                Member.HitPoints = 0x100;
                PlaceNextToFirst(field.Creatures[0].HitPoints);
                Press(keys);
            }
        }

        public void PlaceNextToFirst(byte hitPoints)
        {
            var field = Session.Battlefield!;
            foreach (var creature in field.Creatures)
                creature.HitPoints = 0;
            var first = field.Creatures[0];
            field[first.X, first.Y] = Grass;
            (first.X, first.Y, first.Ground, first.HitPoints) = (field.Members[0].X, (byte)(field.Members[0].Y - 1), Grass, hitPoints);
        }
    }

    private sealed class Memory(Dictionary<string, byte[]> content, byte[] field) : IUltima3Files
    {
        public Dictionary<string, byte[]> Content => content;
        public List<string> Written { get; } = [];
        public string? LastRead { get; private set; }
        public byte[] Read(string name)
        {
            LastRead = name;
            return name.StartsWith("CNFLCT") ? field : content[name];
        }
        public void Write(string name, ReadOnlySpan<byte> data)
        {
            content[name] = data.ToArray();
            Written.Add(name);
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
}
