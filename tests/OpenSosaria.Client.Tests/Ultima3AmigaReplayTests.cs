using System.IO.Compression;
using System.Text.Json;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// Compares the Amiga presentation with the player's own program. The cases come from
/// tools/scripts/ultima3_amiga_replay.py.
/// </summary>
public sealed class Ultima3AmigaReplayTests
{
    [Fact]
    public void DrawingMatchesTheOriginalProgram()
    {
        if (Read() is not var (module, art, _, cases))
            return;
        var screen = new Ultima3AmigaScreen(art, () => 0);
        var title = new Ultima3AmigaTitle(screen, art, () => false);
        var hud = new Ultima3AmigaHud(screen, art, module.GameText());
        var dungeonArt = new Ultima3DungeonArt(module.OriginalFile("DUNGEON.DAT"));
        var steps = title.Play().GetEnumerator();
        var (stepped, number) = (0, 0);
        var failures = new List<string>();
        foreach (var item in cases.GetProperty("cases").EnumerateArray())
        {
            var (name, data) = (item.GetProperty("name").GetString()!, item.GetProperty("data").GetBytesFromBase64());
            switch (name)
            {
                case "title":
                    for (var target = data[0] | data[1] << 8; stepped < target; stepped++)
                        Assert.True(steps.MoveNext());
                    break;
                case "finish": title.Finish(); break;
                case "frame": hud.DrawFrame(); break;
                case "status": hud.DrawStatus(new Ultima3Party(data)); break;
                case "box": hud.InvertBox(data[0]); break;
                case "pass":
                    var tiles = (Ultima3AmigaTiles)screen.Tiles;
                    tiles.Windy = data[0] != 0;
                    hud.DrawMoons(4, 4);
                    hud.DrawWind(data[0]);
                    tiles.Step();
                    hud.DrawView(data[1..]);
                    break;
                case "negative": hud.InvertView(); break;
                case "plan":
                    hud.DrawPlan(new Ultima3Map(data[3..]));
                    hud.BlinkOnPlan(data[0], data[1], 0);
                    break;
                case "dungeon": hud.DrawDungeon(dungeonArt.View(new([.. data[4..], .. new byte[144]]), data[2], data[0], data[1], data[3])); break;
                case "page": hud.ShowPage(new(data)); break;
                case "shop" or "view" or "treatment" or "shrine" or "ending":
                    foreach (var step in item.GetProperty("steps").EnumerateArray())
                        Show(hud, step[0].GetString()!, step[1]);
                    break;
                default: continue;
            }
            using var packed = new ZLibStream(new MemoryStream(item.GetProperty("screen").GetBytesFromBase64()), CompressionMode.Decompress);
            var expected = new byte[Ultima3Screen.Width * Ultima3Screen.Height];
            packed.ReadExactly(expected);
            var wrong = Enumerable.Range(0, expected.Length)
                .Where(at => expected[at] != screen.Pixels[at] && !IsElsewhere(name, at % Ultima3Screen.Width, at / Ultima3Screen.Width)).ToArray();
            if (wrong.Length > 0)
                failures.Add($"{number} {name}: {wrong.Length} pixels from {wrong[0] % 320},{wrong[0] / 320} to " +
                    $"{wrong.Max(at => at % 320)},{wrong[^1] / 320}, first {expected[wrong[0]]} not {screen.Pixels[wrong[0]]}");
            number++;
        }
        Assert.True(failures.Count == 0, string.Join('\n', failures));
        Assert.True(number > 0);
    }

    /// <summary>One thing that a shop, a shrine or the ending asks the original's routines for.</summary>
    private static void Show(Ultima3AmigaHud hud, string kind, JsonElement value)
    {
        switch (kind)
        {
            // Unlike the DOS edition's, a character in the last column does not start a new line.
            case "text" or "character": hud.Print(value.GetString()!); break;
            case "placed": hud.Write(value[0].GetInt32(), value[1].GetInt32(), value[2].GetString()!); break;
            case "invert": hud.InvertView(); break;
            case "box": hud.InvertBox(value.GetInt32()); break;
            case "clear": hud.ClearView(); break;
            case "view": hud.DrawView([.. value.EnumerateArray().Select(cell => cell.GetByte())]); break;
            default: Assert.Equal("effect", kind); break;
        }
    }

    [Fact]
    public void EffectsAndPicturesComeInTheOrderOfTheOriginal()
    {
        if (Read() is not var (_, _, audio, cases))
            return;
        var names = new HashSet<string>();
        foreach (var item in cases.GetProperty("orders").EnumerateArray())
        {
            var (name, order) = (item[0].GetString()!, item[1].EnumerateArray().Select(step => $"{step[0]} {step[1]}").ToArray());
            var member = order.FirstOrDefault(step => step.StartsWith("box", StringComparison.Ordinal)) is { } box ? box[^1] - '0' : 0;
            if (Ultima3AmigaEventsTests.Reported(name, member) is not { } reported)
                continue;
            names.Add(name);
            Assert.Equal(order, Ultima3AmigaEvents.Translate(reported).Select(Describe).OfType<string>());
        }
        Assert.Equal(3, names.Count);
        foreach (var effect in cases.GetProperty("effects").EnumerateArray())
            Assert.Equal(effect.GetProperty("period").GetInt32(), audio.Effects[effect.GetProperty("number").GetInt32()]!.Period);

        static string? Describe(Ultima3Event value) => value switch
        {
            Ultima3InvertViewEvent => "invert 0",
            Ultima3FlashMemberEvent flash => $"box {flash.Member}",
            Ultima3SoundEvent sound => $"effect {Ultima3AmigaSound.EffectFor(sound)}",
            Ultima3AmigaEffectEvent effect => $"effect {effect.Number}",
            Ultima3ClearViewEvent => "clear 0",
            _ => null
        };
    }

    /// <summary>The wind's names are the DOS edition's.</summary>
    private static bool IsElsewhere(string name, int x, int y) =>
        name is not ("title" or "finish" or "page") && y >= Ultima3Screen.Height - 8 && x < 184 ||
        name is "status" && x < 184;

    [Fact]
    public void SongsWriteWhatTheOriginalPlayerWrites()
    {
        if (Read() is not var (_, _, audio, cases))
            return;
        var writes = new List<Ultima3AmigaWrite>();
        var music = new Ultima3AmigaMusic(audio, writes.Add);
        foreach (var song in cases.GetProperty("songs").EnumerateArray())
        {
            music.Request(song.GetProperty("song").GetInt32(), song.GetProperty("after").GetInt32());
            var frame = 0;
            foreach (var expected in song.GetProperty("frames").EnumerateArray())
            {
                writes.Clear();
                music.Tick();
                Assert.True(expected.EnumerateArray().Select(write => new Ultima3AmigaWrite(
                        Enum.Parse<Ultima3AmigaRegister>(write[0].GetString()!), write[1].GetInt32(), write[2].GetInt32()))
                    .SequenceEqual(writes), $"Song {song.GetProperty("song")}, frame {frame}: {expected} is not {string.Join(' ', writes)}");
                frame++;
            }
        }
    }

    private static (Ultima3DosModule Module, Ultima3AmigaArt Art, Ultima3AmigaAudio Audio, JsonElement Cases)? Read()
    {
        var cases = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_AMIGA_REPLAY");
        var directory = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_AMIGA_MODULE");
        if (cases is null || directory is null)
            return null;
        var (art, audio) = Ultima3AmigaPresentation.Load(directory)!.Value;
        return (Ultima3DosModule.Load(directory), art, audio, JsonDocument.Parse(File.ReadAllBytes(cases)).RootElement);
    }
}
