using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace OpenSosaria.Client;

/// <summary>
/// A window whose picture has a fixed size, shown at a whole multiple of it, or on the full screen as large as fits. F11 changes
/// between window and full screen. At the plain size the game draws straight into the window.
/// </summary>
internal abstract class ScaledGame : Game
{
    internal const Keys FullScreenKey = Keys.F11, LeaveKey = Keys.F10;
    private readonly GraphicsDeviceManager graphics;
    private RenderTarget2D? picture;
    private SpriteBatch? pictureSprites;
    private Point size;
    private bool fullScreenKeyDown, redirected;
    private readonly LeaveBox leave = new();

    private protected readonly StartupControls controls;
    internal StartupControls Controls => controls;

    private protected ScaledGame(int width, int height)
    {
        size = new(width, height);
        controls = new(ClientSettings.Current) { ToPicture = ToPicture };
        var settings = ClientSettings.Current;
        graphics = new(this)
        {
            HardwareModeSwitch = false,
            IsFullScreen = settings.FullScreen,
            PreferredBackBufferWidth = width * Math.Min(settings.WindowScale, LargestScale),
            PreferredBackBufferHeight = height * Math.Min(settings.WindowScale, LargestScale)
        };
        IsMouseVisible = true;
    }

    /// <summary>The largest multiple whose window fits on the screen, at least 1.</summary>
    private protected int LargestScale => LargestScaleFor(size, new(GraphicsAdapter.DefaultAdapter.CurrentDisplayMode.Width,
        GraphicsAdapter.DefaultAdapter.CurrentDisplayMode.Height));

    internal static int LargestScaleFor(Point picture, Point screen) =>
        Math.Clamp(Math.Min(screen.X / picture.X, screen.Y / picture.Y), 1, ClientSettings.LargestScale);

    /// <summary>Changes the size of the picture, and with it that of the window.</summary>
    private protected void Resize(int width, int height)
    {
        if (size == new Point(width, height))
            return;
        size = new(width, height);
        ApplyWindow();
    }

    /// <summary>Gives the window the size and the state that the settings ask for.</summary>
    private protected void ApplyWindow()
    {
        var settings = ClientSettings.Current;
        graphics.PreferredBackBufferWidth = size.X * Math.Min(settings.WindowScale, LargestScale);
        graphics.PreferredBackBufferHeight = size.Y * Math.Min(settings.WindowScale, LargestScale);
        graphics.IsFullScreen = settings.FullScreen;
        graphics.ApplyChanges();
    }

    /// <summary>Called when F11 has changed the settings.</summary>
    private protected virtual void WindowChanged() { }

    protected override void Initialize()
    {
        try
        {
            SoundEffect.MasterVolume = ClientSettings.Current.Volume / (float)ClientSettings.FullVolume;
        }
        catch (NoAudioHardwareException)
        {
            // Each game finds out for itself that there is no sound.
        }
        base.Initialize();
    }

    /// <summary>One step of the game. It stands still while the player is asked whether to quit.</summary>
    private protected abstract void Advance(GameTime gameTime);

    /// <summary>Whether a character that the window reports is meant for the game.</summary>
    private protected bool TakesTyping => IsActive && !leave.IsOpen && controls.Types();

    /// <summary>Whether the player can ask to quit from every screen. The launcher has its own way out.</summary>
    private protected virtual bool AsksToLeave => true;

    protected sealed override void Update(GameTime gameTime)
    {
        var down = IsActive && Keyboard.GetState().IsKeyDown(FullScreenKey);
        if (down && !fullScreenKeyDown)
        {
            ClientSettings.Current.FullScreen = !ClientSettings.Current.FullScreen;
            ClientSettings.Current.Keep();
            ApplyWindow();
            WindowChanged();
        }
        fullScreenKeyDown = down;
        if (AsksToLeave && leave.Update(this, gameTime.ElapsedGameTime.TotalSeconds))
            // Notes what is down, so that the answer does nothing in the game.
            controls.Poll(false, _ => false, (_, _) => { }, _ => { });
        else
            Advance(gameTime);
        base.Update(gameTime);
    }

    protected override bool BeginDraw()
    {
        if (!base.BeginDraw())
            return false;
        redirected = BackBuffer != size;
        if (redirected)
        {
            if (picture is null || picture.Width != size.X || picture.Height != size.Y)
            {
                picture?.Dispose();
                picture = new(GraphicsDevice, size.X, size.Y);
            }
            GraphicsDevice.SetRenderTarget(picture);
            GraphicsDevice.Clear(Color.Black);
        }
        return true;
    }

    protected override void EndDraw()
    {
        if (redirected)
        {
            GraphicsDevice.SetRenderTarget(null);
            GraphicsDevice.Clear(Color.Black);
            pictureSprites ??= new(GraphicsDevice);
            var place = Place(size, BackBuffer, ClientSettings.Current.WholeMultiples);
            pictureSprites.Begin(samplerState: place.Width % size.X == 0 ? SamplerState.PointClamp : SamplerState.LinearClamp,
                blendState: BlendState.Opaque);
            pictureSprites.Draw(picture, place, Color.White);
            pictureSprites.End();
        }
        if (AsksToLeave)
            leave.Draw(this);
        base.EndDraw();
    }

    protected override void UnloadContent()
    {
        picture?.Dispose();
        pictureSprites?.Dispose();
        leave.Dispose();
        base.UnloadContent();
    }

    internal Point BackBuffer => new(GraphicsDevice.PresentationParameters.BackBufferWidth,
        GraphicsDevice.PresentationParameters.BackBufferHeight);

    /// <summary>Where the picture stands: in the middle, as large as fits, or at the largest whole multiple that does.</summary>
    internal static Rectangle Place(Point picture, Point window, bool wholeMultiples)
    {
        var fit = Math.Min(window.X / (double)picture.X, window.Y / (double)picture.Y);
        var scale = wholeMultiples && fit >= 1 ? Math.Floor(fit) : fit;
        var (width, height) = ((int)Math.Round(picture.X * scale), (int)Math.Round(picture.Y * scale));
        return new((window.X - width) / 2, (window.Y - height) / 2, width, height);
    }

    /// <summary>The point of the picture under a point of the window, or null beside the picture.</summary>
    internal static Point? ToPicture(Point point, Point picture, Point window, bool wholeMultiples)
    {
        var place = Place(picture, window, wholeMultiples);
        return place.Contains(point)
            ? new((point.X - place.X) * picture.X / place.Width, (point.Y - place.Y) * picture.Y / place.Height) : null;
    }

    private Point? ToPicture(Point point) => ToPicture(point, size, BackBuffer, ClientSettings.Current.WholeMultiples);
}
