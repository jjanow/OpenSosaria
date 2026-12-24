using System.Text.Json;
using OpenSosaria.Core;
using OpenSosaria.Data;
using Xunit.Abstractions;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// Compares the display with what the player's own drivers draw, as tools/scripts/ultima5_screen_replay.py recorded it into the
/// directory in OPENSOSARIA_U5_REPLAYS.
/// </summary>
public sealed class Ultima5ScreenReplayTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("ega")]
    [InlineData("cga")]
    [InlineData("tandy")]
    public void DrawsAsTheDriver(string adapter)
    {
        var path = Path.Combine(Environment.GetEnvironmentVariable("OPENSOSARIA_U5_REPLAYS") ?? "", $"screen-{adapter}.json");
        if (!File.Exists(path))
        {
            output.WriteLine("skipped: no recording");
            return;
        }
        using var recording = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = recording.RootElement;
        byte[] PlayerFile(string name) => root.GetProperty("files").GetProperty(name).GetBytesFromBase64();
        var isCga = adapter == "cga";
        var tiles = Ultima5DosPictures.ReadTiles(Ultima5DosPictures.Unpack(PlayerFile(isCga ? "TILES.4" : "TILES.16")), isCga);
        Ultima5Screen screen = adapter switch
        {
            "cga" => new Ultima5CgaScreen(tiles),
            "tandy" => new Ultima5TandyScreen(tiles) { DrawsAsDriver = true },
            _ => new(tiles)
        };
        var font = PlayerFile("IBM.CH");
        for (var page = 0; page < 2; page++)
            screen.SetPage(page, root.GetProperty("pages")[page].GetBytesFromBase64());
        Dictionary<string, Ultima5Picture?[]> pictures = [];
        var turns = Ultima5DosModule.ReadLogoTurns(PlayerFile("EGA.DRV"));
        IEnumerator<int>? burning = null;
        var number = 0;
        string? difference = null;
        foreach (var step in root.GetProperty("steps").EnumerateArray())
        {
            var kind = step[0].GetString()!;
            var words = step[1].EnumerateArray().Select(value => value.ValueKind == JsonValueKind.String ? value.GetString()! : "").ToArray();
            var n = step[1].EnumerateArray().Select(value => value.ValueKind == JsonValueKind.Number ? value.GetInt32() : 0).ToArray();
            switch (kind)
            {
                case "character":
                    screen.Draw(new Ultima5CharacterEvent(n[0], n[1], (byte)n[2], (byte)n[3], (byte)n[4], 0, (Ultima5Style)n[5]), font);
                    break;
                case "gate":
                    var view = Enumerable.Repeat(Ultima5ViewEvent.Hidden, Ultima5ViewEvent.Size * Ultima5ViewEvent.Size).ToArray();
                    view[n[0] * Ultima5ViewEvent.Size + n[1]] = (ushort)((n[3] != 0 ? Ultima5ViewEvent.RisingIndoors : Ultima5ViewEvent.Rising) | n[2]);
                    screen.Draw(new Ultima5ViewEvent(view));
                    break;
                case "picture":
                    if (!pictures.TryGetValue(words[0], out var parts))
                        pictures[words[0]] = parts = Ultima5DosPictures.Read(Ultima5DosPictures.Unpack(PlayerFile(words[0])), isCga);
                    screen.DrawPicture(parts[n[1]]!, n[4], n[5], isMirrored: n[3] != 0, isUpsideDown: n[2] != 0);
                    break;
                case "bits":
                    screen.DrawBits(Ultima5DosPictures.ReadBits(words[0] == "WD.BIT" ? PlayerFile(words[0]) : Ultima5DosPictures.Unpack(PlayerFile(words[0])))[n[1]], n[2], n[3]);
                    break;
                case "dissolve":
                    int width = n[2] - n[0] + 1, height = n[3] - n[1] + 1;
                    foreach (var pixel in Ultima5Screen.DissolveOrder(width * height))
                        screen.Reveal(n[0], n[1], width, pixel);
                    break;
                case "Spin": screen.SpinLine(turns, n[0], n[1]); break;
                case "Burn":
                    burning ??= screen.BurnIn(Ultima5DosPictures.ReadBits(PlayerFile("WD.BIT"))[0]).GetEnumerator();
                    Assert.True(burning.MoveNext());
                    break;
                case "Burnt":
                    Assert.False(burning!.MoveNext());
                    burning = null;
                    break;
                case "tileStep": screen.RevealTile(n[0], n[1], n[2], n[3]); break;
                default: screen.Draw(new Ultima5DrawEvent(Enum.Parse<Ultima5Drawing>(kind), n)); break;
            }
            var theirs = step[2].GetBytesFromBase64();
            var wrong = Enumerable.Range(0, 400).Where(row => Sum(row < 200 ? screen.Pixels : screen.Hidden, row % 200) != BitConverter.ToUInt16(theirs, row * 2)).ToArray();
            if (wrong.Length > 0)
            {
                output.WriteLine(difference = $"step {number} {kind} {step[1]}: rows {wrong[0]} to {wrong[^1]} ({wrong.Length})");
                if (root.GetProperty("dump") is var dump && dump.GetArrayLength() == 2)
                    for (var page = 0; page < 2; page++)
                    {
                        var pixels = dump[page].GetBytesFromBase64();
                        var own = (page == 0 ? screen.Pixels : screen.Hidden).ToArray();
                        foreach (var at in Enumerable.Range(0, pixels.Length).Where(at => pixels[at] != own[at]).Take(24))
                            output.WriteLine($"page {page} x {at % 320} y {at / 320}: the driver has {pixels[at]:x}, ours {own[at]:x}");
                    }
                break;
            }
            number++;
        }
        output.WriteLine($"{adapter}: {number} of {root.GetProperty("steps").GetArrayLength()} match");
        Assert.Null(difference);
    }

    /// <summary>The low half of the CRC-32 of a row.</summary>
    private static ushort Sum(ReadOnlySpan<byte> pixels, int row)
    {
        var sum = uint.MaxValue;
        foreach (var pixel in pixels.Slice(row * Ultima5Screen.Width, Ultima5Screen.Width))
            sum = sum >> 8 ^ Table[(byte)(sum ^ pixel)];
        return (ushort)~sum;
    }

    private static readonly uint[] Table = [.. Enumerable.Range(0, 256).Select(value =>
        Enumerable.Range(0, 8).Aggregate((uint)value, (sum, _) => sum >> 1 ^ ((sum & 1) != 0 ? 0xEDB88320 : 0)))];
}
