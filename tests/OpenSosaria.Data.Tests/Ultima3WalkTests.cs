using System.Collections.Concurrent;
using System.Diagnostics;
using OpenSosaria.Core;
using OpenSosaria.Data;
using Xunit.Abstractions;
using static OpenSosaria.Data.Tests.Ultima3Driver;

namespace OpenSosaria.Data.Tests;

/// <summary>
/// Presses random keys all over the player's Ultima III, looking for a rule that fails, never ends or leaves the party in
/// a state the original has no meaning for. It needs OPENSOSARIA_U3_MODULE. OPENSOSARIA_U3_WALK_SECONDS sets how long it
/// goes on; the default is short.
/// </summary>
public class Ultima3WalkTests(ITestOutputHelper output)
{
    private const int KeysPerWalk = 1500, Places = 19;
    private static readonly string[] words = ["SEARCH\r", "DIG\r", "PRAY\r", "EVOCARE\r", "BRIBE\r", "INSERT\r"];

    [Fact]
    public void RandomKeysNeverBreakTheGame()
    {
        if (LoadModule() is not { } module)
            return;
        var seconds = double.TryParse(Environment.GetEnvironmentVariable("OPENSOSARIA_U3_WALK_SECONDS"), out var given) ? given : 3;
        var clock = Stopwatch.StartNew();
        var failures = new ConcurrentDictionary<string, string>();
        var counts = new ConcurrentDictionary<string, int>();
        var next = 0;
        var running = new ConcurrentDictionary<int, (int Walk, long Since)>();
        var walkers = Enumerable.Range(0, Math.Max(1, Environment.ProcessorCount / 2)).Select(worker => new Thread(() =>
        {
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                var walk = Interlocked.Increment(ref next);
                running[worker] = (walk, clock.ElapsedMilliseconds);
                new Walk(module, walk, failures, counts).Run();
            }
            running.TryRemove(worker, out _);
        }) { IsBackground = true, Priority = ThreadPriority.Lowest }).ToArray();
        foreach (var walker in walkers)
            walker.Start();
        // A walk takes well under a second; one that is still going long after the end hangs.
        foreach (var walker in walkers)
            walker.Join(TimeSpan.FromSeconds(Math.Max(0, seconds - clock.Elapsed.TotalSeconds) + 30));
        foreach (var (walk, since) in running.Values)
            failures["hang"] = $"walk {walk} runs since {since} ms";
        output.WriteLine($"{next} walks of up to {KeysPerWalk} keys");
        foreach (var (name, count) in counts.OrderBy(entry => entry.Key))
            output.WriteLine($"{name}: {count}");
        Assert.True(failures.IsEmpty, string.Join('\n', failures.Select(entry => $"{entry.Key}: {entry.Value}")));
    }

    private sealed class Walk(Ultima3DosModule module, int number, ConcurrentDictionary<string, string> failures,
        ConcurrentDictionary<string, int> counts)
    {
        private readonly Random random = new(number);
        private readonly List<ushort> keys = [];
        private readonly Ultima3Driver driver = new(module);

        public void Run()
        {
            try
            {
                Start();
                var refreshed = random.Next(3) > 0;
                for (var i = 0; i < KeysPerWalk && !driver.Session.Ended; i++)
                {
                    if (refreshed && i % 20 == 0)
                        Refresh();
                    for (var ticks = random.Next(4); ticks > 0; ticks--)
                        driver.Tick();
                    foreach (var key in NextKeys())
                    {
                        if (driver.Session.Ended)
                            break;
                        keys.Add(key);
                        driver.Press(key);
                        Check();
                    }
                    // Quit and the ending save the party, and Journey Onward goes on with it.
                    if (driver.Session.Ended && driver.Session.Party.Members.Any(member => member.IsActive))
                    {
                        driver.Begin(number + i);
                        Count("came back");
                    }
                    driver.Forget();
                    if (i % 300 == 299 && driver.Written.ContainsKey(Sosaria) && !driver.Session.Ended)
                    {
                        driver.Begin(number + i);
                        Count("resumed");
                    }
                }
                Count(driver.Session.Ended ? "ended" : "went on");
            }
            catch (Exception error)
            {
                var at = error.StackTrace?.Split('\n').FirstOrDefault(line => line.Contains("OpenSosaria"))?.Trim();
                failures.TryAdd($"{error.GetType().Name} {at}", $"walk {number}, key {keys.Count}, last keys " +
                    $"{string.Join(' ', keys.TakeLast(12).Select(key => key.ToString("X4")))}: {error.Message}");
            }
        }

        private void Start()
        {
            var rules = module.Rules();
            var place = random.Next(Places + 3);
            var professions = new string([.. Enumerable.Range(0, 1 + random.Next(4)).Select(_ => "FCWTPLBDIAR"[random.Next(11)])]);
            var (x, y) = (44, 20);
            for (var cell = 0; cell < 64 * 64 && place < Places; cell++)
                if (rules.FindPlace((byte)(cell % 64), (byte)(cell / 64)) == place)
                    (x, y) = (cell % 64, cell / 64);
            driver.Prepare(x, y, professions).Begin(number);
            if (place < Places)
            {
                if (driver.Session.Map[x, y] == 0x0C)
                    driver.Session.Map[x, y] = 0x18;
                driver.Type(" e");
                if (random.Next(2) == 0 && driver.Session.Place != Ultima3Place.Sosaria)
                    JumpAnywhere();
            }
            else if (place == Places)
            {
                driver.Session.Map[x, y] = 0x30;
                driver.Type(" ");
            }
            else if (place == Places + 1)
                driver.Session.Party.Transport = Ultima3Transport.Horse;
            else
                JumpToWater();
            Count(driver.Session.Place.ToString());
        }

        /// <summary>To a random place that the party could stand on.</summary>
        private void JumpAnywhere()
        {
            while (true)
            {
                var (x, y, level) = (random.Next(1, 63), random.Next(1, 63), random.Next(8));
                if (driver.Session.Place == Ultima3Place.Dungeon)
                {
                    driver.Jump(x & 15, y & 15, level);
                    return;
                }
                if (driver.Session.Map[x, y] is not (0x04 or 0x20))
                    continue;
                driver.Jump(x, y).Type(" ");
                return;
            }
        }

        private void JumpToWater()
        {
            driver.Session.Party.Transport = Ultima3Transport.Ship;
            while (true)
            {
                var (x, y) = (random.Next(64), random.Next(64));
                if (driver.Session.Map[x, y] != 0)
                    continue;
                driver.Jump(x, y);
                return;
            }
        }

        private void Refresh()
        {
            foreach (var member in driver.Session.Party.Members.Take(driver.Session.Party.Size))
            {
                (member.HitPoints, member.MagicPoints, member.Food, member.Gold) = (0x2500, 0x75, 0x5000, 0x5000);
                (member.Gems, member.Keys, member.Powders, member.Torches) = (0x20, 0x20, 0x20, 0x20);
                if (!member.IsActive)
                    member.Status = Ultima3Character.Good;
            }
        }

        private IEnumerable<ushort> NextKeys()
        {
            if (driver.Session.Waiting == Ultima3Wait.Key && random.Next(20) == 0)
                return words[random.Next(words.Length)].Select(Key);
            // Half of the answers are ones the prompt can use.
            var offered = driver.Session.Expects switch
            {
                Ultima3Input.Direction => "^_<>",
                Ultima3Input.Choice => driver.Session.ChoiceKeys,
                Ultima3Input.Confirm or Ultima3Input.More => "\r",
                Ultima3Input.Number => "0123456789\r\r\r",
                _ => ""
            };
            if (offered.Length > 0 && random.Next(2) == 0)
                return [Key(offered[random.Next(offered.Length)])];
            return [Key(random.Next(100) switch
            {
                < 40 => "^_<>"[random.Next(4)],
                < 50 => (char)('0' + random.Next(10)),
                < 58 => '\r',
                < 60 => '\x1b',
                < 64 => ' ',
                < 66 when driver.Session.Waiting == Ultima3Wait.Command => 'o',
                < 72 when driver.Session.Waiting == Ultima3Wait.Command => 'a',
                _ => (char)(random.Next(2) * 32 + 'A' + random.Next(26))
            })];
        }

        private void Check()
        {
            var session = driver.Session;
            Require(session.Ended == (session.Waiting == Ultima3Wait.None), "only the end waits for nothing");
            Require(session.Expects != Ultima3Input.Choice || session.ChoiceKeys.Length > 0, "a choice of nothing");
            Require(Enum.IsDefined(session.Place), "place");
            Require(session.Place is not (Ultima3Place.Combat or Ultima3Place.Shrine) || session.Waiting != Ultima3Wait.Command ||
                session.Battlefield is not null, "a fight without a field");
            Require(session.Place != Ultima3Place.Dungeon || session is { X: < 16, Y: < 16, Level: < 8, Facing: < 4 }, "dungeon place");
            Require(session is { X: < 64, Y: < 64 }, "map place");
            Require(session.Party.Transport is Ultima3Transport.Foot or Ultima3Transport.Horse or Ultima3Transport.Ship, "transport");
            Require(session.Trammel < 8 && session.Felucca < 8 && (int)session.Wind < 5, "sky");
            foreach (var member in session.Party.Members.Take(session.Party.Size))
            {
                Require(member.Status is (byte)'G' or (byte)'P' or (byte)'D' or (byte)'A', "status");
                Require(IsPacked(member.HitPoints) && IsPacked(member.Food) && IsPacked(member.Gold) && IsPacked(member.Experience) &&
                    IsPacked(member.MaximumHitPoints), "a total that is no decimal number");
                Require(IsPacked(member.MagicPoints) && IsPacked(member.Gems) && IsPacked(member.Keys) && IsPacked(member.Powders) &&
                    IsPacked(member.Torches) && IsPacked(member.FoodFraction), "a count that is no decimal number");
                Require(member.Weapons[0] < 16 && member.Armour[0] < 8, "equipment in use");
                foreach (var count in member.Weapons[1..])
                    Require(IsPacked(count), "a weapon count that is no decimal number");
                foreach (var count in member.Armour[1..])
                    Require(IsPacked(count), "an armour count that is no decimal number");
            }
        }

        private static void Require(bool holds, string what)
        {
            if (!holds)
                throw new InvalidOperationException($"Impossible state: {what}");
        }

        private static bool IsPacked(int value) => (value & 15) < 10 && (value >> 4 & 15) < 10 && (value >> 8 & 15) < 10 && value >> 12 < 10;
        private void Count(string name) => counts.AddOrUpdate(name, 1, (_, count) => count + 1);
    }
}
