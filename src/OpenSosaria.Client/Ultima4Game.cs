using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Plays Ultima IV by the rules of the 1987 DOS edition from an imported module, in a window.</summary>
internal sealed partial class Ultima4Game : PromptedGame
{
    private readonly Ultima4Speaker speaker = new();
    private readonly IUltima4Display display;
    private readonly Ultima4Host host;
    private readonly Ultima4AmigaSound? amigaSound;
    private SpriteBatch? sprites;
    private Ultima3Canvas? canvas;

    /// <param name="display">The edition or adapter whose graphics are shown, from <see cref="Ultima4Graphics"/>.</param>
    /// <param name="amigaAudio">The sound of the Amiga edition, or null for the speaker.</param>
    internal Ultima4Game(Ultima4DosModule module, string playerDirectory, IUltima4Display display,
        Ultima4AmigaAudio? amigaAudio = null) : base("ultima4-")
    {
        const int speed = 8;
        this.display = display;
        amigaSound = amigaAudio is null ? null :
            new(amigaAudio) { MusicOff = ClientSettings.Current.IsOn(GameCatalog.Ultima4, GameCatalog.MusicOff) };
        host = new(module, new Ultima4PlayerFiles(module, playerDirectory), display, periods => speaker.Play(periods, speed, Pace),
            () => Ultima3Game.Seed(DateTime.Now), () => (byte)System.Random.Shared.Next(256), amigaSound);
        Autosaver = new(playerDirectory, () => host is { KeepsTime: true, Session.CanSaveCopy: true }, () =>
        {
            var copy = new CapturedFiles();
            host.Session!.SaveCopy(copy);
            return WithMap(copy.Written, host.Session.CopyAutomap());
        });
        Window.Title = "OpenSosaria | Ultima IV";
        OfferAutomap(GameCatalog.Ultima4, playerDirectory);
        UseAutomap();
    }

    /// <summary>Makes another display of the same graphics, from which the map takes its tiles.</summary>
    internal Func<IUltima4Display>? MapDisplay { get; init; }
    private protected override void UseAutomap() => host.Automap = Automap;

    private protected override AutomapArt CreateMapArt()
    {
        const int tiles = 128;
        var drawn = MapDisplay!();
        return new AutomapViewArt(Ultima4Screen.TileSize, tiles, numbers =>
        {
            drawn.Show(new Ultima4ViewEvent([.. numbers.Select(number => (byte)number)]));
            var pixels = new uint[Ultima4Screen.Width * Ultima4Screen.Height];
            Ultima3Canvas.Paint(drawn.Pixels, drawn.Palette, pixels);
            return (pixels, Ultima4Screen.Width, Ultima4Screen.ViewLeft, drawn.ViewTop);
        });
    }

    protected override void LoadContent()
    {
        sprites = new(GraphicsDevice);
        canvas = new(GraphicsDevice);
    }

    private protected override void Advance(GameTime gameTime)
    {
        // A long stall is not made up for.
        const double longestStep = 0.25;
        var seconds = gameTime.ElapsedGameTime.TotalSeconds;
        if (PollControls(seconds))
        {
            Pass(() => host.Advance(Math.Min(seconds, longestStep)));
            Autosaver?.Pass(seconds);
        }
        amigaSound?.Update();
    }

    private protected override bool KeepsTime => host.KeepsTime;

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        canvas!.Show(display.Pixels, display.Palette);
        DrawStrip(canvas);
        sprites!.Begin(samplerState: SamplerState.PointClamp);
        canvas.Draw(sprites);
        sprites.End();
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        speaker.Dispose();
        amigaSound?.Dispose();
        canvas?.Dispose();
        sprites?.Dispose();
        base.UnloadContent();
    }
}
