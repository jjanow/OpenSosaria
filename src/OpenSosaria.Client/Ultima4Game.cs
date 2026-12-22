using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Plays the 1987 DOS edition of Ultima IV from an imported module, in a window.</summary>
internal sealed partial class Ultima4Game : Game
{
    private static readonly System.Resources.ResourceManager CommandText =
        new("OpenSosaria.Client.CommandHudText", typeof(Ultima4Game).Assembly);
    private readonly StartupControls controls = new();
    private readonly Ultima4Speaker speaker = new();
    private readonly Ultima4Screen screen;
    private readonly Ultima4Host host;
    private SpriteBatch? sprites;
    private Ultima3Canvas? canvas;

    internal Ultima4Game(Ultima4DosModule module, string playerDirectory)
    {
        const int speed = 8;
        screen = new(module.Font(), module.Tiles());
        host = new(module, new Ultima4PlayerFiles(module, playerDirectory), screen, periods => speaker.Play(periods, speed),
            () => Ultima3Game.Seed(DateTime.Now), () => (byte)System.Random.Shared.Next(256));
        _ = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = Ultima3Canvas.Width,
            PreferredBackBufferHeight = Ultima3Canvas.Height
        };
        Window.Title = "OpenSosaria | Ultima IV";
        IsMouseVisible = true;
    }

    /// <summary>What a prompt is called: Ultima IV's own words, or those it shares with Ultima III.</summary>
    private static string Own(string name) =>
        CommandText.GetString("ultima4-" + name) ?? CommandText.GetString("ultima3-" + name) ?? CommandText.GetString(name)!;

    protected override void LoadContent()
    {
        sprites = new(GraphicsDevice);
        canvas = new(GraphicsDevice);
    }

    protected override void Update(GameTime gameTime)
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
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        canvas!.Show(screen.Pixels, Ultima4Screen.Palette);
        DrawStrip(canvas);
        sprites!.Begin(samplerState: SamplerState.PointClamp);
        canvas.Draw(sprites);
        sprites.End();
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        speaker.Dispose();
        canvas?.Dispose();
        sprites?.Dispose();
        base.UnloadContent();
    }
}
