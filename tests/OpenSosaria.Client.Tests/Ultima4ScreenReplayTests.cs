using System.Security.Cryptography;
using System.Text.Json;
using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// Compares whole screens with those that the driver of the EGA, the CGA or the Tandy drew. Needs OPENSOSARIA_U4_MODULE, a folder made by import-ultima4,
/// and OPENSOSARIA_U4_SCREEN_REPLAY, made by tools/scripts/ultima4_screen_replay.py.
/// Both variables for recordings take several files with a : between them.
/// </summary>
public sealed class Ultima4ScreenReplayTests
{
    internal static string Digest(ReadOnlySpan<byte> pixels) => Convert.ToHexStringLower(SHA256.HashData(pixels))[..16];

    [Fact]
    public void Operations_DrawWhatTheDriverDraws()
    {
        var path = Environment.GetEnvironmentVariable("OPENSOSARIA_U4_SCREEN_REPLAY");
        var directory = Environment.GetEnvironmentVariable("OPENSOSARIA_U4_MODULE");
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(directory))
            return;
        var module = Ultima4DosModule.Load(directory);
        foreach (var recording in path.Split(':'))
            DrawOperations(module, recording);
    }

    private static Ultima4Screen Screen(JsonDocument document, Ultima4DosModule module) => Ultima4Graphics.Screen(
        document.RootElement.GetProperty("driver").GetString() switch
        {
            "cga" => Ultima4PresentationChoice.Cga,
            "tandy" => Ultima4PresentationChoice.Tandy,
            _ => Ultima4PresentationChoice.Dos
        }, module);

    private static void DrawOperations(Ultima4DosModule module, string recording)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(recording));
        var screen = Screen(document, module);
        var number = 0;
        Ultima4Painter painter;
        foreach (var step in document.RootElement.GetProperty("operations").EnumerateArray())
        {
            var random = new Queue<byte>(step.GetProperty("random").EnumerateArray().Select(value => value.GetByte()));
            painter = new(screen, module, random.Dequeue);
            var (operation, arguments) = (step.GetProperty("operation").GetInt32(), step.GetProperty("arguments"));
            if (operation == 0x3DC8)
                foreach (var part in arguments.EnumerateArray().Select(part => part.EnumerateArray().Select(word => word.GetInt32()).ToArray()))
                {
                    if (part[0] == 0x28)
                        screen.Burn(random.Dequeue);
                    else
                        painter.Show(part[0] switch
                        {
                            0x2E => new Ultima4FlowTileEvent((byte)part[1]),
                            0x32 => new Ultima4TextEvent(part[1], part[2], ((char)part[3]).ToString()),
                            _ => new Ultima4DungeonViewEvent([new(part[0], part[1..])])
                        });
                }
            else if (operation == 0xB9EF)
            {
                (int, int)? marker = arguments[1].ValueKind == JsonValueKind.Null ? null : (arguments[1][0].GetInt32(), arguments[1][1].GetInt32());
                painter.Show(new Ultima4ClearViewEvent());
                painter.Show(new Ultima4PeerEvent(Convert.FromHexString(arguments[0].GetString()!), marker));
                for (var looks = arguments[2].GetInt32(); looks > 0; looks--)
                    painter.Blink();
            }
            else
                Apply(screen, module, operation, arguments, random);
            Assert.True(Digest(screen.Pixels) == step.GetProperty("screen").GetString(), $"{recording}, step {number}: operation {operation:x2} {arguments}");
            number++;
        }
    }

    private static void Apply(Ultima4Screen screen, Ultima4DosModule module, int operation, JsonElement arguments, Queue<byte> random)
    {
        int At(int index) => arguments[index].GetInt32();
        switch (operation)
        {
            case 0x00: screen.Mark(At(0), At(1)); break;
            case 0x02: screen.TileRow((byte)At(0), At(1), At(2), At(3), At(4) != 1); break;
            case 0x04: screen.TileBlock(At(0), At(1), (byte)At(2), At(3), At(4) * 4); break;
            case 0x06: screen.Shake(isDown: true); break;
            case 0x08: screen.Shake(isDown: false); break;
            case 0x0A: screen.View(Convert.FromHexString(arguments[0].GetString()!)); break;
            case 0x0C: screen.Point(At(0), At(1), At(2)); break;
            case 0x10: screen.Scroll(); break;
            case 0x12: screen.InvertView(); break;
            case 0x14: screen.ClearView(); break;
            case 0x16: screen.InvertMember(At(0)); break;
            case 0x1A: screen.ClearParty(); break;
            case 0x1C: screen.AddPoint(At(0), At(1), At(2)); break;
            case 0x1E: screen.TogglePoint(At(0), At(1), At(2)); break;
            case 0x20: screen.AddPicture(screen.Picture(module, arguments[0].GetString()!)); break;
            case 0x22:
                for (var i = 1; i <= screen.RevealSteps; i++)
                    screen.Reveal(screen.Picture(module, arguments[0].GetString()!), i);
                break;
            case 0x24: screen.Wall(At(0), At(1), At(2), At(3), At(4), At(5), At(6), At(7)); break;
            case 0x26: screen.Ankh((byte)At(0)); break;
            case 0x28: screen.Burn(random.Dequeue); break;
            case 0x2E: screen.Flow((byte)At(0)); break;
            case 0x30: screen.Flicker(random.Dequeue); break;
            case 0x32: screen.Character(At(0), At(1), (byte)At(2)); break;
            default: throw new InvalidOperationException($"Unknown operation {operation:x2}.");
        }
    }

    /// <summary>
    /// The drawing of TITLE.EXE. Needs OPENSOSARIA_U4_TITLE_SCREENS, made by ultima4_title_replay.py with --screens.
    /// </summary>
    [Fact]
    public void Title_DrawsWhatTheOriginalDraws()
    {
        var path = Environment.GetEnvironmentVariable("OPENSOSARIA_U4_TITLE_SCREENS");
        var directory = Environment.GetEnvironmentVariable("OPENSOSARIA_U4_MODULE");
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(directory))
            return;
        var module = Ultima4DosModule.Load(directory);
        foreach (var recording in path.Split(':'))
            DrawTitles(module, recording);
    }

    private static void DrawTitles(Ultima4DosModule module, string recording)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(recording));
        var (number, compared) = (0, 0);
        foreach (var item in document.RootElement.GetProperty("cases").EnumerateArray())
        {
            var random = new Queue<byte>();
            var screen = Screen(document, module);
            var view = new Ultima4TitleView(screen, module, () => random.Dequeue());
            var last = "";
            foreach (var step in item.GetProperty("events").EnumerateArray())
            {
                if (step[0].GetString() == "screen")
                {
                    Assert.True(Digest(screen.Pixels) == step[1].GetString(), $"{recording}, case {number}, screen {compared}, after {last}");
                    compared++;
                }
                else if (Event(step, random) is { } value)
                {
                    view.Show(value);
                    if (value is Ultima4TitleDissolveEvent)
                        Assert.True(view.Hiss.Count(isSwitched => isSwitched) == step[9].GetInt32(), $"{recording}, case {number}, speaker, {step}");
                }
                last = step.ToString();
            }
            number++;
        }
        Assert.NotEqual(0, compared);
    }

    private static Ultima4Event? Event(JsonElement step, Queue<byte> random)
    {
        int At(int index) => step[index].GetInt32();
        string Name(int index) => step[index].GetString()!;
        switch (step[0].GetString())
        {
            case "text": return new Ultima4TextEvent(At(1), At(2), ((char)At(3)).ToString());
            case "copy": return new Ultima4TitleCopyEvent(Name(1), At(2), At(3), At(4), At(5), At(7), At(6));
            case "dissolve": return new Ultima4TitleDissolveEvent(Name(1), At(2), At(3), At(4), At(5), At(7), At(6), At(8));
            case "point": return new Ultima4TitlePointEvent(At(1), At(2), At(3));
            case "picture": return new Ultima4TitlePictureEvent(Name(1));
            case "view": return new Ultima4TitleViewEvent(Convert.FromHexString(Name(1)));
            case "view-into": return new Ultima4TitleViewEvent(Convert.FromHexString(Name(1)), Name(2));
            case "clear": return new Ultima4TitleClearEvent(0, 200);
            case "clear-text": return new Ultima4TitleClearEvent(152, 200);
            case "clear-menu": return new Ultima4TitleClearEvent(104, 184, InsideFrame: true);
            case "flow": return new Ultima4FlowTileEvent((byte)At(1));
            case "flicker":
                foreach (var number in step[1].EnumerateArray())
                    random.Enqueue(number.GetByte());
                return new Ultima4FlickerTilesEvent();
            default: return null;
        }
    }
}
