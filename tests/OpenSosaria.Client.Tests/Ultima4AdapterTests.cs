using OpenSosaria.Client;
using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

/// <summary>What the CGA and the Tandy do in another way than the EGA, with invented art.</summary>
public sealed class Ultima4AdapterTests
{
    private const int Width = Ultima4Screen.Width;
    private static readonly byte[] font = new byte[256 * 64], tiles = new byte[256 * 256];

    private static byte At(Ultima4Screen screen, int x, int y) => screen.Pixels[y * Width + x];

    [Fact]
    public void Cga_TurnsOverAllFourColours()
    {
        var screen = new Ultima4CgaScreen(font, tiles);
        screen.Point(10, 10, 1);
        screen.InvertView();
        Assert.Equal([2, 3], [At(screen, 10, 10), At(screen, 11, 10)]);
        Assert.Equal(4, screen.Colours.Count);
    }

    [Fact]
    public void Cga_FillsTheEvenRowsOfTheAnkhFirst()
    {
        byte[] white = [.. Enumerable.Repeat((byte)3, 64), .. new byte[64 * 127]];
        var screen = new Ultima4CgaScreen(white, tiles);
        screen.Ankh(0b0001_0011);
        screen.Character(0, 0, 7);
        Assert.Equal([3, 3, 3, 0, 0, 0, 0, 0], Enumerable.Range(0, 8).Select(y => At(screen, 0, y)));
    }

    [Fact]
    public void Cga_CutsAWallOutByTheBitsOfAColour()
    {
        var screen = new Ultima4CgaScreen(font, tiles);
        screen.Wall(20, 22, 20, 30, 20, 30, colour: 3, cut: 0);
        screen.Wall(20, 22, 22, 24, 22, 24, colour: 0, cut: 1);
        Assert.Equal([3, 2, 3, 0], [At(screen, 20, 21), At(screen, 20, 23), At(screen, 21, 30), At(screen, 22, 23)]);
    }

    [Fact]
    public void Tandy_ClearsTheOtherPixelOfTheByte()
    {
        var screen = new Ultima4TandyScreen(font, tiles);
        screen.Point(10, 10, 3);
        screen.Point(10, 11, 3);
        Assert.Equal([0, 7], [At(screen, 10, 10), At(screen, 11, 10)]);
    }

    [Fact]
    public void Tandy_DrawsOnly192RowsOfAPicture()
    {
        var screen = new Ultima4TandyScreen(font, tiles);
        screen.AddPicture(Enumerable.Repeat((byte)9, Width * Ultima4Screen.Height).ToArray());
        Assert.Equal([9, 0], [At(screen, 5, 191), At(screen, 5, 192)]);
    }

    [Theory]
    [InlineData(false, 22)]
    [InlineData(true, 44)]
    public void Reveal_EndsWithTheWholePicture(bool isTandy, int steps)
    {
        Ultima4Screen screen = isTandy ? new Ultima4TandyScreen(font, tiles) : new Ultima4CgaScreen(font, tiles);
        var picture = Enumerable.Repeat((byte)3, Width * Ultima4Screen.Height).ToArray();
        Assert.Equal(steps, screen.RevealSteps);
        for (var step = 1; step <= steps; step++)
        {
            screen.Reveal(picture, step);
            Assert.Equal(step * Ultima4Screen.ViewPixels / steps, Enumerable.Range(0, Width).Count(x => At(screen, x, 100) == 3));
        }
    }

    /// <summary>Needs OPENSOSARIA_U4_MODULE. The rules get the same numbers and the same time whatever is drawn.</summary>
    [Fact]
    public void Rules_AreTheSameWithEachAdapter()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U4_MODULE") is not { Length: > 0 } directory)
            return;
        var module = OpenSosaria.Data.Ultima4DosModule.Load(directory);
        if (!module.HasCga)
        {
            // A module from before the CGA's art was read plays with the other adapters.
            var problem = Assert.Throws<InvalidDataException>(() => Ultima4Graphics.Screen(Ultima4PresentationChoice.Cga, module));
            Assert.Contains("Import the game again", problem.Message);
            Assert.Equal(NewGame(module, Ultima4PresentationChoice.Dos), NewGame(module, Ultima4PresentationChoice.Tandy));
            return;
        }
        var saves = Enum.GetValues<Ultima4PresentationChoice>().Select(choice => NewGame(module, choice, choice ==
            Ultima4PresentationChoice.Amiga ? OpenSosaria.Data.Ultima4AmigaPresentation.Load(directory) : null)).ToArray();
        Assert.All(saves, save => Assert.Equal(saves[0], save));
    }

    private sealed class Files(OpenSosaria.Data.Ultima4DosModule module) : IUltima4Files
    {
        internal Dictionary<string, byte[]> Written { get; } = [];
        public byte[] Read(string name) => Written.TryGetValue(name, out var bytes) ? [.. bytes] : module.OriginalFile(name)!;
        public void Write(string name, ReadOnlySpan<byte> content) => Written[name] = content.ToArray();
    }

    /// <summary>A new game with a key each second, and a minute in Britannia with a turn every other second.</summary>
    private static byte[] NewGame(OpenSosaria.Data.Ultima4DosModule module, Ultima4PresentationChoice choice,
        (OpenSosaria.Data.Ultima4AmigaArt Art, OpenSosaria.Data.Ultima4AmigaAudio Audio)? amiga = null)
    {
        var (files, random) = (new Files(module), new Random(5));
        using var sound = amiga is var (_, audio) ? new Ultima4AmigaSound(audio) : null;
        var host = new Ultima4Host(module, files, Ultima4Graphics.Display(choice, module, amiga?.Art), periods => Ultima4Speaker.Length(periods, 8),
            () => [.. Enumerable.Repeat((byte)77, 16)], () => (byte)random.Next(256), sound);
        for (var second = 0; second < 900 && host.Session is null; second++)
        {
            for (var frame = 0; frame < 60; frame++)
                host.Advance(1.0 / 60);
            if (host.Title is { } title)
                host.Type(title.Expects switch
                {
                    Ultima4TitleInput.Menu => Ultima3Keys.ForCharacter('i')!.Value,
                    Ultima4TitleInput.Name => second % 2 == 0 ? Ultima3Keys.ForCharacter('a')!.Value : Ultima3Keys.Enter,
                    var input => Ultima4Choices.For(input, true)[0].Key
                });
        }
        Assert.NotNull(host.Session);
        for (var frame = 0; frame < 3600; frame++)
        {
            if (frame % 120 == 0)
                host.Type(frame % 240 == 0 ? Ultima3Keys.Left : Ultima3Keys.Space);
            host.Advance(1.0 / 60);
        }
        Assert.Null(host.Failure);
        return [.. host.Session.Party.Moves.ToString().Select(letter => (byte)letter), .. files.Written["PARTY.SAV"]];
    }
}
