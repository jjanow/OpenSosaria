using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>What Ultima IV takes from the keyboard, mouse and gamepad.</summary>
internal sealed partial class Ultima4Game
{
    private protected override void Type(ushort key) => host.Type(key);
    private protected override ushort? KeyFor(Keys key, bool shift, bool control, bool alt, KeyboardState state) =>
        Ultima3Keys.ForKey(key, shift, alt, state.CapsLock);
    private protected override ushort? KeyFor(StartupAction action) => Ultima3Game.KeyFor(action);
    private protected override ushort SpaceKey => Ultima3Keys.Space;
    private protected override bool HasKeys => host.HasKeys;
    private protected override string? Failure => host.Failure;
    private protected override bool HasEnded => host.HasEnded;
    private protected override bool IsInTitle => host.Title is not null;
    private protected override bool TakesDirections => host.Session is { } session && Ultima4Choices.TakesDirections(session);
    private protected override bool TakesText => Ultima4Choices.TakesText(host);
    private protected override IEnumerable<Ultima3Choice> Choices(bool capitals) => Ultima4Choices.For(host, capitals);
    private protected override IEnumerable<(string Name, Action Start)> Starts() => [("load", host.LoadGame), ("restart", host.ShowTitle)];

    private protected override IEnumerable<(string Label, Action Activate)> SoundOptions()
    {
        yield return (SwitchLabel("sound", !speaker.Muted), () =>
        {
            speaker.Muted = !speaker.Muted;
            amigaSound?.Muted = speaker.Muted;
        });
        if (amigaSound is not null)
            yield return (SwitchLabel("music", !amigaSound.MusicOff), () => amigaSound.MusicOff = !amigaSound.MusicOff);
    }

    private protected override void StopSound()
    {
        speaker.Stop();
        amigaSound?.Stop();
    }

    private protected override void ClickScreen(Point place)
    {
        if (host.Title is not null || host.Session is { Waiting: Ultima4Wait.AnyKey } or { DelayEndsOnKey: true, Waiting: Ultima4Wait.Delay })
            host.Type(Ultima3Keys.Space);
        else if (TakesDirections && DirectionAt(place, host.StandingCell, display.ViewTop) is { } direction)
            host.Type(direction);
    }

    /// <summary>The arrow key from a cell of the view towards a point of the screen. None outside the view or on the cell.</summary>
    internal static ushort? DirectionAt(Point place, (int Row, int Column) from, int viewTop = Ultima4Screen.ViewTop)
    {
        const int size = Ultima4Screen.TileSize, half = size / 2, view = Ultima4Screen.ViewPixels;
        if (!new Rectangle(Ultima4Screen.ViewLeft, viewTop, view, view).Contains(place))
            return null;
        var (x, y) = (place.X - Ultima4Screen.ViewLeft - from.Column * size - half,
            place.Y - viewTop - from.Row * size - half);
        if (Math.Abs(x) <= half && Math.Abs(y) <= half)
            return null;
        return Math.Abs(x) > Math.Abs(y) ? x > 0 ? Ultima3Keys.Right : Ultima3Keys.Left :
            y > 0 ? Ultima3Keys.Down : Ultima3Keys.Up;
    }
}
