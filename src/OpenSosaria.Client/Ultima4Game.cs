using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Plays Ultima IV by the rules of the 1987 DOS edition from an imported module, in a window.</summary>
internal sealed partial class Ultima4Game : ScaledGame
{
    private static readonly System.Resources.ResourceManager CommandText =
        new("OpenSosaria.Client.CommandHudText", typeof(Ultima4Game).Assembly);
    private readonly Ultima4Speaker speaker = new();
    private readonly IUltima4Display display;
    private readonly Ultima4Host host;
    private readonly Ultima4AmigaSound? amigaSound;
    private SpriteBatch? sprites;
    private Ultima3Canvas? canvas;

    /// <param name="display">The edition or adapter whose graphics are shown, from <see cref="Ultima4Graphics"/>.</param>
    /// <param name="amigaAudio">The sound of the Amiga edition, or null for the speaker.</param>
    internal Ultima4Game(Ultima4DosModule module, string playerDirectory, IUltima4Display display,
        Ultima4AmigaAudio? amigaAudio = null) : base(Ultima3Canvas.Width, Ultima3Canvas.Height)
    {
        const int speed = 8;
        this.display = display;
        amigaSound = amigaAudio is null ? null :
            new(amigaAudio) { MusicOff = ClientSettings.Current.IsOn(GameCatalog.Ultima4, GameCatalog.MusicOff) };
        host = new(module, new Ultima4PlayerFiles(module, playerDirectory), display, periods => speaker.Play(periods, speed),
            () => Ultima3Game.Seed(DateTime.Now), () => (byte)System.Random.Shared.Next(256), amigaSound);
        Window.Title = "OpenSosaria | Ultima IV";
    }

    /// <summary>What a prompt is called: Ultima IV's own words, or those it shares with Ultima III.</summary>
    private static string Own(string name) =>
        CommandText.GetString("ultima4-" + name) ?? CommandText.GetString("ultima3-" + name) ?? CommandText.GetString(name)!;

    protected override void LoadContent()
    {
        sprites = new(GraphicsDevice);
        canvas = new(GraphicsDevice);
    }

    private protected override void Advance(GameTime gameTime)
    {
        controls.Poll(IsActive, HandleKey, HandleAction, Click);
        if (IsActive && !optionsOpen)
        {
            // A long stall is not made up for.
            const double longestStep = 0.25;
            RepeatHeldKey(gameTime.ElapsedGameTime.TotalSeconds);
            host.Advance(Math.Min(gameTime.ElapsedGameTime.TotalSeconds, longestStep));
        }
        else
            held = null;
        amigaSound?.Update();
    }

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
