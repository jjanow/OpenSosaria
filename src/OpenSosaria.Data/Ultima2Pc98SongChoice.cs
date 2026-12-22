using OpenSosaria.Core;

namespace OpenSosaria.Data;

public enum Ultima2Pc98MusicScene { Title, StartMenu, Creation, Play, Space, Dead, MinaxDefeated, Ending }

/// <summary>Everything that selects a song. Planet, World and Area count only while in Play.</summary>
public readonly record struct Ultima2Pc98MusicPlace(Ultima2Pc98MusicScene Scene, int Planet = 0, int World = 0,
    Ultima2EarthArea Area = Ultima2EarthArea.Surface)
{
    public static Ultima2Pc98MusicPlace Of(Ultima2DosSurfaceSession session) =>
        session.IsVictorious ? new(Ultima2Pc98MusicScene.MinaxDefeated)
        : session.IsDead ? new(Ultima2Pc98MusicScene.Dead)
        : session.Space is not null ? new(Ultima2Pc98MusicScene.Space)
        : new(Ultima2Pc98MusicScene.Play, session.Planet, session.World, session.Area);
}

/// <summary>The PC-9801 programs' song selection. See docs/re/ultima2/pc98-effects.md, "Music selection".</summary>
public static class Ultima2Pc98SongChoice
{
    public const int Silence = 0;
    public const int Title = 1;
    public const int Earth = 2;
    public const int Castle = 3;
    public const int Settlement = 4;
    public const int Dungeon = 5;
    public const int Tower = 6;
    public const int Ending = 7;
    public const int InnerPlanets = 8;
    public const int OuterPlanets = 9;
    public const int LegendsCastle = 10;

    /// <summary>Timer counts the program waits, silent, each time it stops a song or changes to another one.</summary>
    public const int ChangeWaitCounts = 6;
    /// <summary>Timer counts the title song still plays under the start menu before it stops.</summary>
    public const int StartMenuMusicCounts = 60;

    private const int EarthPlanet = 0;
    private const int LastInnerPlanet = 2;
    private const int LegendsWorld = 0;

    /// <summary>The song number for a place, or <see cref="Silence"/>.</summary>
    public static int For(Ultima2Pc98MusicPlace place) => place.Scene switch
    {
        Ultima2Pc98MusicScene.Title => Title,
        Ultima2Pc98MusicScene.Ending => Ending,
        Ultima2Pc98MusicScene.Play => place.Area switch
        {
            Ultima2EarthArea.Surface when place.Planet == EarthPlanet => Earth,
            Ultima2EarthArea.Surface => place.Planet <= LastInnerPlanet ? InnerPlanets : OuterPlanets,
            Ultima2EarthArea.Village or Ultima2EarthArea.Town => Settlement,
            Ultima2EarthArea.Castle => place is { Planet: EarthPlanet, World: LegendsWorld } ? LegendsCastle : Castle,
            Ultima2EarthArea.Dungeon => Dungeon,
            Ultima2EarthArea.Tower => Tower,
            _ => throw new ArgumentOutOfRangeException(nameof(place))
        },
        _ => Silence
    };

    /// <summary>
    /// Whether moving between two places starts the song from its beginning. The original silences the music at
    /// every change of place, so the song restarts even when its number is the same (a time door on Earth).
    /// </summary>
    public static bool Restarts(Ultima2Pc98MusicPlace from, Ultima2Pc98MusicPlace to) => from != to && For(to) != Silence;
}
