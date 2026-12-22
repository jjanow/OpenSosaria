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

    /// <summary>The wind's names are the DOS edition's, and the original draws the map as it inverts a box.</summary>
    private static bool IsElsewhere(string name, int x, int y) =>
        name is not ("title" or "finish" or "page") && y >= Ultima3Screen.Height - 8 && x < 184 ||
        name is "status" or "box" && x < 184;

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
