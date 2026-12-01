using Microsoft.Xna.Framework;

namespace OpenSosaria.Client;

internal sealed class SosariaGame : Game
{
    public SosariaGame()
    {
        _ = new GraphicsDeviceManager(this);
        Window.Title = "OpenSosaria";
        IsMouseVisible = true;
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        base.Draw(gameTime);
    }
}
