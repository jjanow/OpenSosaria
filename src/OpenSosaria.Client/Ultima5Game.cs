using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Plays Ultima V by the rules of the 1988 DOS edition from an imported module, in a window.</summary>
internal sealed class Ultima5Game : PromptedGame
{
    private readonly Ultima5Speaker speaker = new();
    private readonly Ultima5Display display;
    private readonly Ultima5Host host;
    private SpriteBatch? sprites;
    private Ultima3Canvas? canvas;

    /// <param name="ultima4Directory">The folder with the player's saved game of Ultima IV, for the transfer.</param>
    internal Ultima5Game(Ultima5DosModule module, string playerDirectory, Ultima5PresentationChoice presentation, string? ultima4Directory = null) :
        base("ultima5-")
    {
        display = new(module, presentation);
        host = new(module, new Ultima5PlayerFiles(module, playerDirectory, ultima4Directory), display, speaker.Play);
        Window.Title = "OpenSosaria | Ultima V";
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
            host.Advance(Math.Min(seconds, longestStep));
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        canvas!.Show(display.Screen.Pixels, display.Screen.Colours);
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

    private protected override void Type(ushort key) => host.Type(key);
    private protected override ushort? KeyFor(Keys key, bool shift, bool control, bool alt, KeyboardState state) =>
        Ultima5ClientKeys.ForKey(key, shift, control, alt, state.CapsLock, state.NumLock);
    private protected override ushort? KeyFor(StartupAction action) => Ultima5ClientKeys.For(action);
    private protected override ushort SpaceKey => Ultima5Keys.Space;
    private protected override bool HasKeys => host.HasKeys;
    private protected override string? Failure => host.Failure;
    private protected override bool HasEnded => host.HasEnded || host.Session.IsHeldForEver;
    private protected override bool IsInTitle => false;
    private protected override bool TakesDirections => Ultima5Choices.TakesArrows(host.Session);
    private protected override string SteeringHelp => host.Session.Expects is Ultima5Input.Command or Ultima5Input.Direction ? base.SteeringHelp : "help-pad-list";
    private protected override bool TakesText => Ultima5Choices.TakesText(host.Session);
    private protected override IEnumerable<Ultima3Choice> Choices(bool capitals) => Ultima5Choices.For(host.Session, capitals);
    private protected override ushort? FirstKey => Ultima5Choices.FirstKey(host.Session.Expects, host.Session.ChoiceKeys);
    private protected override IEnumerable<(string Name, Action Start)> Starts() => [("load", host.LoadGame), ("restart", () => host.Restart())];
    private protected override IEnumerable<(string Label, Action Activate)> SoundOptions() =>
        [(SwitchLabel("sound", !speaker.Muted), () => speaker.Muted = !speaker.Muted)];
    private protected override void StopSound() => speaker.Stop();

    private protected override void ClickScreen(Point place)
    {
        if (host.Session is { Waiting: Ultima5Wait.Look } or { Waiting: not Ultima5Wait.None, Expects: Ultima5Input.AnyKey })
            host.Type(Ultima5Keys.Space);
        else if (Ultima5Choices.TakesDirections(host.Session) && DirectionAt(place, host.StandingCell) is { } direction)
            host.Type(direction);
    }

    /// <summary>The arrow key from a cell of the view towards a point of the screen. None outside the view or on the cell.</summary>
    internal static ushort? DirectionAt(Point place, (int Row, int Column) from)
    {
        const int size = Ultima5Screen.TileSize, half = size / 2, view = Ultima5ViewEvent.Size * size;
        if (!new Rectangle(Ultima5Screen.ViewLeft, Ultima5Screen.ViewTop, view, view).Contains(place))
            return null;
        var (x, y) = (place.X - Ultima5Screen.ViewLeft - from.Column * size - half, place.Y - Ultima5Screen.ViewTop - from.Row * size - half);
        if (Math.Abs(x) <= half && Math.Abs(y) <= half)
            return null;
        return Math.Abs(x) > Math.Abs(y) ? x > 0 ? Ultima5Keys.Right : Ultima5Keys.Left : y > 0 ? Ultima5Keys.Down : Ultima5Keys.Up;
    }
}
