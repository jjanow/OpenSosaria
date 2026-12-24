using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// What the game reports for editions with music, over a module imported from the player's files. Name its directory in OPENSOSARIA_U5_MODULE; without
/// one there is nothing to test.
/// </summary>
public sealed class Ultima5MusicTests
{
    [Fact]
    public void The_title_the_story_and_a_saved_game_have_their_songs()
    {
        if (Start(out var heard, party => party) is not { } host)
            return;
        for (var second = 0; second < 60 && host.Session.Expects != Ultima5Input.List; second++)
        {
            Ultima5HostTests.Pass(host, 1);
            if (host.Session.Waiting == Ultima5Wait.Look)
                host.Type(' ');
        }
        Assert.Equal(Ultima5Music.Title, Last(heard));
        Ultima5HostTests.Pass(host, 1);                 // What is typed too early is thrown away.
        host.Type('u');
        Ultima5HostTests.Settle(host);
        Ultima5HostTests.Pass(host, 2);
        Assert.Equal(Ultima5Music.Introduction, Last(heard));
        for (var page = 0; page < 40 && Last(heard) != Ultima5Music.Title; page++)
        {
            Ultima5HostTests.Pass(host, 1);
            host.Type(' ');
            Ultima5HostTests.Pass(host, 1);
        }
        Assert.Equal([Ultima5Music.Introduction, Ultima5Music.Silence, Ultima5Music.Title], Songs(heard)[^3..]);
    }

    [Theory]
    [InlineData(0, 0, 0x1C, Ultima5Music.Britannia)]
    [InlineData(0, 0xFF, 0x1C, Ultima5Music.Underworld)]
    [InlineData(0, 0, 0x24, Ultima5Music.Water)]
    [InlineData(2, 0, 0x1C, Ultima5Music.Towne)]
    [InlineData(13, 0, 0x1C, Ultima5Music.Dwelling)]
    [InlineData(9, 0, 0x1C, Ultima5Music.Lighthouse)]
    [InlineData(29, 0, 0x1C, Ultima5Music.Britannia)]   // A keep has no song of its own.
    [InlineData(17, 0, 0x1C, Ultima5Music.BritishsCastle)]
    [InlineData(18, 0, 0x1C, Ultima5Music.BlackthornsCastle)]
    [InlineData(0x21, 0, 0x1C, Ultima5Music.Dungeon)]
    public void A_saved_game_goes_on_with_the_song_of_its_place(byte location, byte floor, byte vehicle, Ultima5Music expected)
    {
        if (Start(out var heard, state =>
            {
                (state.Location, state.Floor, state.Vehicle) = (location, floor, vehicle);
                return state;
            }) is not { } host)
            return;
        host.LoadGame();
        Ultima5HostTests.Pass(host, 1);
        Assert.Null(host.Failure);
        Assert.Contains(expected, Songs(heard));
    }

    [Fact]
    public void A_blocked_way_has_its_cue_and_the_song_goes_on()
    {
        if (Start(out var heard, party => party) is not { } host)
            return;
        host.LoadGame();
        Ultima5HostTests.Settle(host);
        Ultima5HostTests.Pass(host, 1);
        heard.Clear();
        for (var step = 0; step < 8; step++)
        {
            host.Type(Ultima5Keys.Right);       // Up to the wall of Iolo's hut.
            Ultima5HostTests.Settle(host);
        }
        Assert.Contains(new Ultima5CueEvent(Ultima5Cue.Blocked), heard);
        Assert.DoesNotContain(heard, value => value is Ultima5MusicEvent);
    }

    [Fact]
    public void Camps_beds_fights_ships_and_death_have_their_songs_and_give_the_last_one_back()
    {
        const byte outdoors = 0, hut = 13, ship = 0x24;
        const Ultima5Music land = Ultima5Music.Britannia, home = Ultima5Music.Dwelling, rest = Ultima5Music.Rest;
        // A night in which nobody comes, or one that ends in a fight.
        var camp = SongsOf(outdoors, session => session.RunFights("run", [3, -1, Ultima5Session.CampFight]));
        if (camp is null)
            return;
        Assert.Equal([land, rest, land], camp.Take(3));
        Assert.Equal(land, camp[^1]);
        Assert.Equal([land, Ultima5Music.Fight, land], SongsOf(outdoors, session => session.RunFights("fight", []))!);
        Assert.Equal([home, rest, home], SongsOf(hut, session => session.RunWorld("bed", [])!)!);
        Assert.Equal([land, Ultima5Music.Water], SongsOf(outdoors, session =>
        {
            var thing = session.State.Object(1);
            (thing.Tile, thing.Shown, thing.X, thing.Y, thing.Floor, thing.Quality) = (ship, ship, session.State.X, session.State.Y, session.State.Floor, 99);
            return session.RunWorld("board", []);
        })!);
        Assert.Equal([land, Ultima5Music.Silence, Ultima5Music.BritishsCastle], SongsOf(outdoors, session => session.RunPeople("death", []))!);
        // A song that a harpsichord silences is the one that a night in bed gives back.
        Assert.Equal([home, Ultima5Music.Silence, rest, home], SongsOf(hut, async session =>
        {
            const int cellBelow = 6 * 32 + 5;
            session.State.View[cellBelow] = 0x8D;
            await session.RunWorld("play", ['3']);
            return await session.RunWorld("bed", []);
        })!);
    }

    /// <summary>
    /// As monitor points in the original showed it: a song begins behind the name of the place, and behind the ship's warning.
    /// A keep changes nothing.
    /// </summary>
    [Fact]
    public void Songs_begin_behind_the_words_and_a_keep_has_none()
    {
        const byte britainX = 81, britainY = 106, stonegateX = 148, stonegateY = 74, ship = 0x24;
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE") is null)
            return;
        Assert.Equal(["BRITAIN", "Towne"], Order(britainX, britainY, "enter", _ => { }, "BRITAIN"));
        Assert.Equal(["STONEGATE"], Order(stonegateX, stonegateY, "enter", _ => { }, "STONEGATE"));
        Assert.Equal(["SKIFFS", "Water"], Order(britainX, britainY, "board", state =>
        {
            var thing = state.Object(1);
            (thing.Tile, thing.Shown, thing.X, thing.Y, thing.Floor, thing.Quality) = (ship, ship, state.X, state.Y, state.Floor, 99);
        }, "SKIFFS"));

        // Which comes first, some words or the song, after the song of the land.
        static string[] Order(byte x, byte y, string routine, Action<Ultima5State> change, string words)
        {
            var heard = EventsOf(0, session =>
            {
                (session.State.X, session.State.Y) = (x, y);
                session.TakeEvents();
                session.LoadBritannia();
                change(session.State);
                return session.RunWorld(routine, []);
            })!;
            List<string> order = [];
            var text = "";
            foreach (var value in heard.SkipWhile(value => value is not Ultima5CharacterEvent))
                if (value is Ultima5MusicEvent song)
                    order.Add(song.Music.ToString());
                else if (value is Ultima5CharacterEvent letter && (text += (char)letter.Code).EndsWith(words, StringComparison.Ordinal))
                    order.Add(words);
            return [.. order];
        }
    }

    /// <summary>The song of victory stands for the speaker's fanfare, so it does not wait until that is over.</summary>
    [Fact]
    public void The_song_of_victory_begins_before_the_time_of_the_fanfare()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE") is not { } directory)
            return;
        const int turns = 1000;
        var module = Ultima5DosModule.Load(directory);
        var files = new Ultima5HostTests.Files(module);
        var session = module.CreateSession(files, 1);
        files.Read("INIT.GAM").AsSpan(0, Ultima5State.SaveLength).CopyTo(session.State.Save);
        List<Ultima5Event> heard = [];
        session.Start(async () =>
        {
            await session.RunFights("place-party", []);
            await session.RunFights("fight", []);
        });
        // As if the last foe had just fallen: nobody is left to fight, and the victory has not been told.
        session.IsWon = 0;
        for (var turn = 0; turn < turns && !heard.Exists(value => value is Ultima5SweepEvent); turn++)
        {
            heard.AddRange(session.TakeEvents());
            if (session.Waiting == Ultima5Wait.Look)
                session.Tick();
            else if (session.Waiting != Ultima5Wait.None)
                session.Press(' ');
        }
        var song = heard.FindIndex(value => value is Ultima5MusicEvent { Music: Ultima5Music.Victory });
        Assert.True(song >= 0);
        Assert.DoesNotContain(heard.Take(song), value => value is Ultima5SweepEvent);
        Assert.Contains(heard.Skip(song), value => value is Ultima5SweepEvent);
    }

    [Fact]
    public void Switching_the_sound_off_ends_what_sounds()
    {
        const ushort soundKey = 0x13;
        if (Start(out var heard, party => party) is not { } host)
            return;
        host.LoadGame();
        Ultima5HostTests.Settle(host);
        Ultima5HostTests.Pass(host, 1);
        host.Type(soundKey);
        Ultima5HostTests.Pass(host, 1);
        Assert.Contains(new Ultima5CueEvent(Ultima5Cue.Quiet), heard);
    }

    /// <summary>The songs of one routine, after that of the place where it begins. Keys that it asks for are 2 and then space.</summary>
    private static Ultima5Music[]? SongsOf(byte location, Func<Ultima5Session, Task<int?>> routine) => EventsOf(location, routine) is { } heard ? Songs(heard) : null;

    private static List<Ultima5Event>? EventsOf(byte location, Func<Ultima5Session, Task<int?>> routine)
    {
        const int longest = 100_000;
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE") is not { } directory)
            return null;
        var module = Ultima5DosModule.Load(directory);
        var files = new Ultima5HostTests.Files(module);
        foreach (var world in new[] { "BRIT.OOL", "UNDER.OOL" })
            files.Write(world, new byte[Ultima5Object.Length * Ultima5Object.Count]);
        var session = module.CreateSession(files, 1, Ultima5Adapter.Ega);
        files.Read("INIT.GAM").AsSpan(0, Ultima5State.SaveLength).CopyTo(session.State.Save);
        session.State.Location = location;
        var isDone = false;
        List<Ultima5Event> heard = [];
        session.Start(async () =>
        {
            session.PlayMusicOfPlace();
            await routine(session);
            isDone = true;
        });
        for (var turn = 0; turn < longest && !isDone; turn++)
        {
            heard.AddRange(session.TakeEvents());
            if (session.Waiting == Ultima5Wait.Look)
                session.Tick();
            else
                session.Press(turn % 2 == 0 ? '2' : ' ');
        }
        heard.AddRange(session.TakeEvents());
        Assert.True(isDone);
        return heard;
    }

    private static Ultima5Host? Start(out List<Ultima5Event> heard, Func<Ultima5State, Ultima5State> change)
    {
        List<Ultima5Event> events = heard = [];
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE") is not { } directory)
            return null;
        var module = Ultima5DosModule.Load(directory);
        var files = new Ultima5HostTests.Files(module);
        var state = new Ultima5State();
        files.Read("INIT.GAM").AsSpan(0, Ultima5State.SaveLength).CopyTo(state.Save);
        "Ann"u8.CopyTo(state.Save.AsSpan(2));
        files.Write("SAVED.GAM", change(state).Save.AsSpan(0, Ultima5State.SaveLength));
        files.Write("SAVED.OOL", new byte[2 * Ultima5Object.Length * Ultima5Object.Count]);
        return new(module, files, new Ultima5Display(module, Ultima5PresentationChoice.Automatic), _ => { }, events.Add);
    }

    private static Ultima5Music[] Songs(List<Ultima5Event> heard) => [.. heard.OfType<Ultima5MusicEvent>().Select(value => value.Music)];
    private static Ultima5Music? Last(List<Ultima5Event> heard) => heard.OfType<Ultima5MusicEvent>().LastOrDefault()?.Music;
}
