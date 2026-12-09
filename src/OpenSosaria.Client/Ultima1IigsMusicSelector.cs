using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Chooses the Vitesse song for the current screen as the program's play and stop calls do (iigs-audio.md, songs
/// and where they play). A song keeps playing until a screen plays another or stops it, and the space song is
/// chosen on arrival in a sector.
/// </summary>
internal sealed class Ultima1IigsMusicSelector
{
    private (int X, int Y)? sector;
    private bool sectorHasEnemies;

    /// <summary>The song playing now, or null while the music is stopped.</summary>
    internal Ultima1IigsSong? Current { get; private set; }

    /// <param name="session">The game in play, or null on the startup screens.</param>
    /// <param name="onTitle">Whether the title sequence is still showing (before the startup menu).</param>
    internal Ultima1IigsSong? Select(Ultima1Session? session, bool onTitle)
    {
        var (change, song) = Choose(session, onTitle);
        if (change)
            Current = song;
        return Current;
    }

    // (true, song) plays that song, (true, null) stops the music, (false, _) keeps what is playing.
    private (bool Change, Ultima1IigsSong? Song) Choose(Ultima1Session? session, bool onTitle)
    {
        if (session is null)
            // The title stops its song when a key leaves it for the menu; the menu and roster are silent.
            return (true, onTitle ? Ultima1IigsSong.Title : null);
        if (session.Mondain is { } mondain)
            return mondain.Stage switch
            {
                Ultima1MondainStage.EndingImage or Ultima1MondainStage.Complete => (true, Ultima1IigsSong.Ending),
                // Mondain's death stops the chamber song before the victory message; so does the player's.
                Ultima1MondainStage.Victory or Ultima1MondainStage.Defeat => (true, null),
                Ultima1MondainStage.Returned => (false, null),
                _ => (true, Ultima1IigsSong.Chamber)
            };
        // Death stops the music; the surface song starts again once the player is alive on the map.
        if (session.Resurrection is not null || session.Character.HitPoints == 0)
            return (true, null);
        if (session.Space is { } space)
            return (true, SpaceSong(space));
        sector = null;
        return (true, session.AreaEntry switch
        {
            Ultima1DungeonEntry => Ultima1IigsSong.Dungeons,
            Ultima1SettlementEntry { CastleNumber: not null } => Ultima1IigsSong.Castles,
            Ultima1SettlementEntry => Ultima1IigsSong.Towns,
            _ => Ultima1IigsSong.Outdoors
        });
    }

    private Ultima1IigsSong SpaceSong(Ultima1SpaceFlight space)
    {
        if (space.Stage == Ultima1SpaceStage.LiftOff)
        {
            sector = null;
            return Ultima1IigsSong.Space;
        }
        if (sector != space.SectorPosition)
        {
            sector = space.SectorPosition;
            sectorHasEnemies = space.InspectSector(space.SectorPosition.X, space.SectorPosition.Y).Enemies > 0;
        }
        return sectorHasEnemies ? Ultima1IigsSong.SpaceBattle : Ultima1IigsSong.Space;
    }
}
