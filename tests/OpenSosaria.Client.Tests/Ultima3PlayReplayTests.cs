using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// Plays the same files and keys as the player's own EXODUS.COM did in tools/scripts/ultima3_play_replay.py, and
/// compares the screen each time the program looks for a key and each time it starts a sound, with the sounds and the
/// files written, in order.
/// </summary>
public sealed class Ultima3PlayReplayTests
{
    [Fact]
    public void ThePlayedGameMatchesTheOriginalProgram()
    {
        var path = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_PLAY_REPLAY");
        var directory = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_MODULE");
        if (path is null || directory is null)
            return;
        var module = Ultima3DosModule.Load(directory);
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var failures = document.RootElement.EnumerateArray().AsParallel().AsOrdered()
            .Select(item => new Play(module, item).Compare()).OfType<string>().ToArray();
        Assert.True(document.RootElement.GetArrayLength() > 0);
        Assert.True(failures.Length == 0, $"{failures.Length} differ.\n{string.Join("\n", failures.Take(40))}");
    }

    private sealed class Play : IUltima3Keyboard, IUltima3Files
    {
        private readonly Ultima3DosModule module;
        private readonly string name;
        private readonly string[] expected;
        private readonly int dumped;
        /// <summary>The program went round for ever, where ours ends: only what came before can be compared.</summary>
        private readonly bool stuck;
        private readonly Queue<JsonElement> script;
        private readonly Dictionary<string, byte[]> files = [];
        private readonly List<string> trace = [], written = [];
        private readonly Ultima3Screen screen;
        private readonly DateTime started;
        private Ultima3Journey? journey;
        private int looks;
        private long clock;
        private bool finished;

        internal Play(Ultima3DosModule module, JsonElement item)
        {
            this.module = module;
            name = item.GetProperty("name").GetString()!;
            expected = [.. item.GetProperty("trace").EnumerateArray().Select(value => value.GetString()!)];
            dumped = item.TryGetProperty("dump", out var dump) ? dump.GetInt32() : -1;
            stuck = item.GetProperty("stuck").GetBoolean();
            foreach (var file in item.GetProperty("files").EnumerateObject())
                files[file.Name] = file.Value.GetBytesFromBase64();
            script = new(item.GetProperty("script").EnumerateArray());
            started = new(1987, 3, 12, 10, 20, 30, item.GetProperty("hundredths").GetInt32() * 10);
            screen = new(module.Font(), new(module.Tiles()));
        }

        internal string? Compare()
        {
            try
            {
                Run();
            }
            catch (Exception exception)
            {
                return $"{name}: after {trace.Count}: {exception}";
            }
            // The rules write files at once and leave the rest of the turn to be shown, so files have an order of their own.
            return Difference("step", [.. expected.Where(entry => entry[0] != 'W')], trace) ??
                Difference("file", [.. expected.Where(entry => entry[0] == 'W')], written);
        }

        private string? Difference(string kind, string[] original, List<string> ours)
        {
            for (var index = 0; index < (stuck ? original.Length : Math.Max(original.Length, ours.Count)); index++)
            {
                var (wanted, got) = (original.ElementAtOrDefault(index), ours.ElementAtOrDefault(index));
                if (wanted != got)
                    return $"{name}: {kind} {index} of {original.Length}: original {wanted ?? "ended"}, ours {got ?? "ended"}";
            }
            return null;
        }

        private void Run()
        {
            Prepare();
            var session = new Ultima3Session(this, module.GameText(), new(Ultima3Game.Seed(started)), module.Rules())
            {
                PlaysAsProgram = true
            };
            journey = new(session, screen, module.GameText(), this, picture => module.OriginalFile(picture)!, _ => { },
                sound => Record($"S{sound.Cue:X2}{Argument(sound):X4}"));
            while (!finished && journey.Advance(clock)) { }
            if (!finished)
                Record("E");
        }

        /// <summary>The program leaves other words behind for the cues that take none.</summary>
        private static int Argument(Ultima3SoundEvent sound) => sound.Cue switch
        {
            0xFD => sound.Argument,
            0xFC => sound.Argument & 0xFF,
            0xF5 => sound.Argument & 15,
            _ => 0
        };

        private void Record(string what)
        {
            if (trace.Count == dumped)
                File.WriteAllBytes(Environment.GetEnvironmentVariable("OPENSOSARIA_U3_PLAY_DUMP")!, screen.Pixels);
            trace.Add($"{what} {screen.CgaDigest()}");
        }

        /// <summary>How many times the program finds no key before the next entry of the script.</summary>
        private void Prepare() => looks = script.TryPeek(out var next) ? next.GetProperty("looks").GetInt32() : 0;

        public bool HasKey()
        {
            if (finished)
                return false;
            Record("L");
            if (script.Count == 0)
            {
                finished = true;
                return false;
            }
            if (looks > 0)
            {
                looks--;
                if (looks == 0 && !script.Peek().TryGetProperty("key", out _))
                {
                    clock += 5L * Ultima1DosAudio.ClockRate;
                    script.Dequeue();
                    Prepare();
                }
                return false;
            }
            return true;
        }

        public ushort Read()
        {
            var entry = script.Dequeue();
            if (entry.TryGetProperty("state", out var state))
                Change(state);
            Prepare();
            return entry.GetProperty("key").GetUInt16();
        }

        /// <summary>Puts the party somewhere else, as the script did in the program's memory.</summary>
        private void Change(JsonElement state)
        {
            var session = journey!.Session;
            if (state.TryGetProperty("map", out var map))
                Set("map", new Ultima3Map(map.GetBytesFromBase64()));
            if (state.TryGetProperty("party", out var party))
                Set("<Party>k__BackingField", new Ultima3Party(party.GetBytesFromBase64()));
            if (state.TryGetProperty("random", out var random))
                Set("<Random>k__BackingField", new Ultima3Random(random.GetBytesFromBase64()));
            foreach (var field in state.GetProperty("fields").EnumerateObject())
            {
                var value = field.Value.GetByte();
                var (target, given) = field.Name switch
                {
                    "x" => ("<X>k__BackingField", value), "y" => ("<Y>k__BackingField", value),
                    "level" => ("<Level>k__BackingField", value), "facing" => ("<Facing>k__BackingField", value),
                    "light" => ("torchTurns", value), "negated" => ("negatedTurns", value), "windCount" => ("windCount", value),
                    "cards" => ("cardsInserted", value), "upkeep" => ("upkeepCount", value), "healing" => ("healingCount", value),
                    "drift" => ("whirlpoolCount", value),
                    "wind" => ("<Wind>k__BackingField", (object)(Ultima3Wind)value),
                    "sound" => ("<SoundOn>k__BackingField", value != 0),
                    "waiting" => ("creaturesWait", value == 0xFF), "edgeless" => ("edgeless", value == 0xFF),
                    _ => throw new InvalidDataException(field.Name)
                };
                Set(target, given);
            }

            void Set(string field, object value) =>
                (typeof(Ultima3Session).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic) ??
                    throw new MissingFieldException(field)).SetValue(session, value);
        }

        public void Forget() { }

        byte[] IUltima3Files.Read(string file) => files.TryGetValue(file, out var data) ? data : module.OriginalFile(file)!;

        public void Write(string file, ReadOnlySpan<byte> content)
        {
            files[file] = content.ToArray();
            written.Add($"W{file} {Convert.ToHexStringLower(SHA256.HashData(content))[..16]}");
        }
    }
}
