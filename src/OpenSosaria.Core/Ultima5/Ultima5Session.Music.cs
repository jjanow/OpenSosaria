using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>
/// Which song goes with what happens, in editions that have music, and occasions of sound. The choice is the FM Towns edition's: docs/re/ultima5/fmtowns-audio.md.
/// Nothing here changes the game.
/// </summary>
public sealed partial class Ultima5Session
{
    /// <summary>The song of the moment, also while a harpsichord silences it.</summary>
    private Ultima5Music music;
    private bool isAtHarpsichord, hearsHarpsichord, hearsWater;

    /// <returns>What played before, to go back to.</returns>
    private Ultima5Music PlayMusic(Ultima5Music next)
    {
        var last = music;
        (music, isAtHarpsichord, hearsHarpsichord) = (next, false, false);
        Report(new Ultima5MusicEvent(next));
        return last;
    }

    /// <summary>Tells of an occasion while the sound is on. What ends sounds is always told, so that none goes on for ever.</summary>
    private void Cue(Ultima5Cue cue, int number = 0)
    {
        if (SoundOn || cue is Ultima5Cue.Quiet or Ultima5Cue.FightEnds)
            Report(new Ultima5CueEvent(cue, number));
    }

    private void SwitchSound()
    {
        SoundOn = !SoundOn;
        if (!SoundOn)
            Cue(Ultima5Cue.Quiet);
    }

    private void PlayWorldMusic() => PlayMusic(State.Floor == 0 ? Ultima5Music.Britannia : Ultima5Music.Underworld);

    /// <summary>The song of the entrance on which the party stands outdoors.</summary>
    private static Ultima5Music MusicOf(byte entrance) => entrance switch
    {
        Hut or Village => Ultima5Music.Dwelling,
        Keep => Ultima5Music.Britannia,
        Ultima5Ground.Castle => Ultima5Music.Castle,
        Ultima5Ground.Lighthouse => Ultima5Music.Lighthouse,
        BlackthornsCastle => Ultima5Music.BlackthornsCastle,
        BritishsCastle => Ultima5Music.BritishsCastle,
        _ => Ultima5Music.Towne
    };

    /// <summary>The song that belongs to where a saved game goes on.</summary>
    internal void PlayMusicOfPlace()
    {
        if (State.IsInDungeon)
            PlayMusic(Ultima5Music.Dungeon);
        else if (!State.IsOutdoors)
            PlayMusic(MusicOf(EntranceOf(State.Location - 1)));
        else if (Kind(State.Vehicle) is ShipUnderSail or Ship or Skiff)
            PlayMusic(Ultima5Music.Water);
        else
            PlayWorldMusic();
    }

    /// <summary>The tile of a place on Britannia's map.</summary>
    private byte EntranceOf(int place)
    {
        const int sunless = SunlessPlace - 1;
        // The Underworld has no towns. Its places are entered from above.
        if (place == sunless || place >= rules.PlaceColumns.Length)
            return Towne;
        int x = rules.PlaceColumns[place], y = rules.PlaceRows[place];
        var stored = rules.BritanniaParts[y / PartSide * PartsAcross + x / PartSide];
        var at = stored * PartLength + y % PartSide * PartSide + x % PartSide;
        var map = files.Read("BRIT.DAT");
        return at < map.Length ? map[at] : Towne;
    }

    /// <summary>Before a harpsichord the song ends, so that its keys can be heard, and it comes back when the party walks away.</summary>
    private void ListenAtHarpsichord() => SilenceFor(ref isAtHarpsichord, State.IsInPlace && ViewCell(1, 0) == Harpsichord);

    /// <summary>The song also ends for someone else's tune on a harpsichord near by.</summary>
    private void HearHarpsichord(bool isNear) => SilenceFor(ref hearsHarpsichord, isNear);

    private void SilenceFor(ref bool harpsichord, bool isNear)
    {
        var wasSilent = isAtHarpsichord || hearsHarpsichord;
        harpsichord = isNear;
        var isSilent = isAtHarpsichord || hearsHarpsichord;
        if (isSilent && !wasSilent)
            Report(new Ultima5MusicEvent(Ultima5Music.Silence));
        else if (wasSilent && !isSilent)
            PlayMusic(music);
    }
}
