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
    private readonly Ultima5TownsSound? townsSound;
    private readonly IUltima5Display display;
    private readonly Ultima5Host host;
    private readonly List<Ultima5Sound> passage = [];
    private SpriteBatch? sprites;
    private Ultima3Canvas? canvas;

    /// <param name="ultima4Directory">The folder with the player's saved game of Ultima IV, for the transfer.</param>
    /// <param name="townsSound">The sound of the FM Towns edition, which the game closes, or null for the speaker.</param>
    internal Ultima5Game(Ultima5DosModule module, string playerDirectory, IUltima5Display display, string? ultima4Directory = null,
        Ultima5TownsSound? townsSound = null) : base("ultima5-")
    {
        this.townsSound = townsSound;
        this.display = display;
        var files = new Ultima5PlayerFiles(module, playerDirectory, ultima4Directory);
        host = townsSound is null ? new(module, files, display, passage.AddRange) : new(module, files, display, _ => { }, townsSound.Hear);
        Autosaver = new(playerDirectory, () => host is { KeepsTime: true, Session.CanSaveCopy: true }, () =>
        {
            var copy = new CapturedFiles();
            host.Session.SaveCopy(copy);
            return WithMap(copy.Written, host.Session.CopyAutomap());
        });
        Window.Title = "OpenSosaria | Ultima V";
        OfferAutomap(GameCatalog.Ultima5, playerDirectory);
        UseAutomap();
    }

    /// <summary>Makes another display of the same graphics, from which the map takes its tiles.</summary>
    internal Func<IUltima5Display>? MapDisplay { get; init; }
    private protected override void UseAutomap() => host.Automap = Automap;

    private protected override AutomapArt CreateMapArt()
    {
        const int tiles = 256;
        var drawn = MapDisplay!();
        var scale = drawn.Width / Ultima5Screen.Width;
        return new AutomapViewArt(Ultima5Screen.TileSize * scale, tiles, numbers =>
        {
            drawn.Show(new Ultima5ViewEvent([.. numbers.Select(number => (ushort)number)]));
            var pixels = new uint[drawn.Width * drawn.Height];
            drawn.Paint(pixels);
            return (pixels, drawn.Width, Ultima5Screen.ViewLeft * scale, Ultima5Screen.ViewTop * scale + drawn.RowsAbove);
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
            var passed = Pass(() => host.Advance(Math.Min(seconds, longestStep)));
            // What the speaker does in a frame is played together, as much shorter as the game was faster.
            if (passage.Count > 0)
                speaker.Play(passage, passed == 1 && host.KeepsTime ? 1 : Pace);
            passage.Clear();
            Autosaver?.Pass(seconds);
        }
        townsSound?.Update();
    }

    private protected override bool KeepsTime => host.KeepsTime;

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        canvas!.Show(display);
        DrawStrip(canvas);
        sprites!.Begin(samplerState: canvas.Sampler);
        canvas.Draw(sprites);
        sprites.End();
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        speaker.Dispose();
        townsSound?.Dispose();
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
    private protected override bool TakesCommand => host.Session is { Waiting: Ultima5Wait.Key or Ultima5Wait.StillKey, Expects: Ultima5Input.Command };
    private protected override string SteeringHelp => host.Session.Expects is Ultima5Input.Command or Ultima5Input.Direction ? base.SteeringHelp : "help-pad-list";
    private protected override bool TakesText => Ultima5Choices.TakesText(host.Session);
    private protected override IEnumerable<Ultima3Choice> Choices(bool capitals) => Ultima5Choices.For(host.Session, capitals);
    private protected override ushort? FirstKey => Ultima5Choices.FirstKey(host.Session.Expects, host.Session.ChoiceKeys);
    private protected override IEnumerable<(string Name, Action Start)> Starts() => [("load", host.LoadGame), ("restart", () => host.Restart())];
    private protected override IEnumerable<(string Label, Action Activate)> SoundOptions()
    {
        if (townsSound is null)
        {
            yield return (SwitchLabel("sound", !speaker.Muted), () => speaker.Muted = !speaker.Muted);
            yield break;
        }
        yield return (SwitchLabel("sound", !townsSound.Muted), () => townsSound.Muted = !townsSound.Muted);
        yield return (SwitchLabel("music", !townsSound.MusicOff), () => townsSound.MusicOff = !townsSound.MusicOff);
    }
    private protected override void StopSound()
    {
        speaker.Stop();
        townsSound?.Stop();
    }

    private protected override void ClickScreen(Point place)
    {
        place = Ultima3Canvas.ToScreen(place, display);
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
