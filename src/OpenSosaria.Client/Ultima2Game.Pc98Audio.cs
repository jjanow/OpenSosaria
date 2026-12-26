using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Chooses the PC-9801 song and passes on the sounds of the screens that run by themselves.</summary>
internal sealed partial class Ultima2Game
{
    private const int EarthPlanet = 0;
    // The program is silent for this long before a song, and the player's own start includes it.
    private static readonly TimeSpan Pc98SongLead = Ultima2Pc98Effects.WaitCount * Ultima2Pc98SongChoice.ChangeWaitCounts;

    internal Ultima2Pc98Music? Pc98Music { get; init; }
    private Ultima2Pc98Audio? pc98Audio;
    private Ultima2Pc98MusicPlace? pc98MusicPlace;
    private int pc98DueSong;
    private Ultima2Pc98EndingStep? pc98EndingSounded;

    private void LoadPc98Audio()
    {
        if (pc98Art is not null)
            pc98Audio = new(Pc98Music);
    }

    /// <summary>
    /// Every change of place silences the music at once. The new place's song starts when its view is about to appear.
    /// </summary>
    private void UpdatePc98Audio()
    {
        if (pc98Audio is null)
            return;
        var (place, ready) = Pc98MusicNow();
        if (place != pc98MusicPlace)
        {
            var left = pc98MusicPlace?.Scene == Ultima2Pc98MusicScene.Play || game is null;
            pc98MusicPlace = place;
            pc98DueSong = Ultima2Pc98SongChoice.For(place);
            pc98Audio.StopSong();
            if (left && page != Page.Play)
                pc98Audio.StopEffects();
        }
        // The title and the ending are programs of their own and play whatever the switch says.
        if (pc98DueSong != Ultima2Pc98SongChoice.Silence && ready &&
            !(pc98SoundOff && place.Scene == Ultima2Pc98MusicScene.Play))
        {
            pc98Audio.StartSong(pc98DueSong);
            pc98DueSong = Ultima2Pc98SongChoice.Silence;
        }
        pc98Audio.Update();
    }

    /// <summary>The present place, and whether its song may start.</summary>
    private (Ultima2Pc98MusicPlace Place, bool Ready) Pc98MusicNow()
    {
        switch (page)
        {
            case Page.Credits:
                return (new(Ultima2Pc98MusicScene.Title), elapsed >= Pc98MusicLoad - Pc98SongLead);
            case Page.Presents or Page.Banner:
            case Page.Trademarks when elapsed < Pc98TitleTick * Ultima2Pc98SongChoice.StartMenuMusicCounts:
                return (new(Ultima2Pc98MusicScene.Title), true);
            case Page.Creation:
                return (new(Ultima2Pc98MusicScene.Creation), true);
            case Page.Play when game is not null:
                if (pc98Ending?.Step >= Ultima2Pc98EndingStep.Startup)
                    return (new(Ultima2Pc98MusicScene.Ending), true);
                var place = Ultima2Pc98MusicPlace.Of(game);
                // The attack that ends the game is still heard over the song.
                if (turnDelay > TimeSpan.Zero && pc98MusicPlace is { } present &&
                    place.Scene is Ultima2Pc98MusicScene.Dead or Ultima2Pc98MusicScene.MinaxDefeated)
                    return (present, false);
                return (place, turnDelay - elapsed <= Pc98SongLead);
            default:
                return (new(Ultima2Pc98MusicScene.StartMenu), true);
        }
    }

    partial void PlayPc98HudSound(int effect)
    {
        if (!pc98SoundOff)
            pc98Audio?.Play((Ultima2Pc98Effect)effect, KeepsTime ? 1 : Pace);
    }

    private void PlayPc98Stars(IReadOnlyList<double> departures, TimeSpan length, bool stream = true)
    {
        if (!pc98SoundOff)
            pc98Audio?.PlayStars(departures, length, stream, KeepsTime ? 1 : Pace);
    }

    /// <summary>The ending's own sounds, once at the start of the tremor and once at the start of the collapse.</summary>
    private void SoundPc98Ending()
    {
        if (pc98Ending is not { } ending || pc98EndingSounded == ending.Step)
            return;
        pc98EndingSounded = ending.Step;
        if (pc98SoundOff)
            return;
        if (ending.Step == Ultima2Pc98EndingStep.Tremor)
            pc98Audio?.Play([Ultima2Pc98Turn.Step(Ultima2Pc98SoundEvent.MinaxDefeated)], Pace);
        else if (ending.Step == Ultima2Pc98EndingStep.Collapse)
            pc98Audio?.Play([.. Enumerable.Repeat(new Ultima2Pc98TurnStep(Ultima2Pc98EndingSequence.CellTime,
                Ultima2Pc98Effects.Steps(Ultima2Pc98SoundEvent.CastleTileCollapses)), Ultima2Pc98EndingSequence.Cells)], Pace);
    }
}
