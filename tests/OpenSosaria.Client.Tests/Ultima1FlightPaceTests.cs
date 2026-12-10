using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// SPACE's command lines and the flight's XT pace (docs/re/ultima1/space-flight.md, "Command and event lines" and
/// "Pace").
/// </summary>
public sealed class Ultima1FlightPaceTests
{
    private static readonly TimeSpan Tick = TimeSpan.FromTicks(549_254);
    private static readonly TimeSpan Retrace = TimeSpan.FromTicks(166_884);

    // Each line reads as its name, so the tests show which piece SPACE prints.
    private static readonly Ultima1DosSpaceText Text = new("Lift-off line", "..", "Drained line")
    {
        Lines = Enum.GetValues<Ultima1DosFlightLine>().ToDictionary(line => line, line => line.ToString())
    };

    [Fact]
    public void TheTopViewPollsEveryTwoTimerTicks() =>
        Assert.Equal(Tick * 2, Ultima1SurfaceClient.FlightPollPeriod(Ultima1SpaceView.Top, 5));

    [Theory]
    [InlineData(1, false, 10)]
    [InlineData(4, false, 7)]
    [InlineData(8, false, 3)]
    [InlineData(1, true, 11)]
    [InlineData(8, true, 4)]
    public void TheFrontViewPollsByRetracePeriods(int speed, bool target, int periods) =>
        Assert.Equal(Retrace * periods, Ultima1SurfaceClient.FlightPollPeriod(Ultima1SpaceView.Front, speed, target));

    [Fact]
    public void AKeyWaitsForTheNextPollAndPrintsItsLine()
    {
        var client = Flying();
        var lines = client.Messages.Count;

        client.Input('n');
        Assert.Equal(lines, client.Messages.Count);
        client.Advance(0, Tick * 2);

        // The test character starts with the sound off.
        Assert.Equal("NoiseNoiseOn", client.Messages[^1]);
    }

    [Fact]
    public void KeysAreReadOnePerPoll()
    {
        var client = Flying();
        client.Input(' ');
        client.Input(' ');
        client.Advance(0, Tick * 2);

        Assert.Equal("Pass", client.Messages[^1]);
        Assert.NotEqual("Pass", client.Messages[^2]);
        client.Advance(0, Tick * 2);
        Assert.Equal(["Pass", "Pass"], client.Messages.TakeLast(2));
    }

    [Fact]
    public void TopViewRefusalsPrintSpacesLines()
    {
        var client = Flying();
        foreach (var key in "fha5")
        {
            client.Input(key);
            client.Advance(0, Tick * 10);
        }

        Assert.Equal(["FireRefused", "HyperJumpQuestionMark", "HyperJumpFrontOnly", "HyperJumpFrontOnlySecond",
            "Attack", "Unrecognized"], client.Messages.TakeLast(6));
    }

    [Fact]
    public void TheJumpHoldsTheFlightAndEndsItsLine()
    {
        var client = Flying();
        foreach (var key in "v8")
        {
            client.Input(key);
            client.Advance(0, TimeSpan.FromSeconds(1));
        }
        client.Input('h');
        client.Advance(0, Retrace * 4);
        Assert.Equal("HyperJumpHyperJumpUnderway", client.Messages[^1]);

        // From speed 8: 16 frames of three retrace periods, the warp's set-up and 401 star frames.
        client.Advance(0, TimeSpan.FromSeconds(1));
        Assert.Equal("HyperJumpHyperJumpUnderwayLightspeed", client.Messages[^1]);
        client.Advance(0, TimeSpan.FromSeconds(14));
        Assert.Equal("HyperJumpHyperJumpCompleted", client.Messages[^1]);
    }

    [Fact]
    public void TheDosJumpDrawsItsFramesAndDropsKeysTypedMeanwhile()
    {
        var client = Flying();
        foreach (var key in "v8")
        {
            client.Input(key);
            client.Advance(0, TimeSpan.FromSeconds(1));
        }
        var flight = client.Session.Space!;
        client.Input('h');
        client.Advance(0, Retrace * 4);
        var film = client.JumpFilm!;
        Assert.Equal(flight.Ship.Fuel + 100, film.Fuel);

        // Three seconds into the streaks the view holds the streaks and the reticle's cross is gone.
        client.Advance(0, TimeSpan.FromSeconds(4));
        Assert.Equal(Ultima1JumpStage.Streaks, client.JumpFrame!.Stage);
        Assert.True(client.JumpPixels.Count > 400);
        Assert.DoesNotContain(flight.Reticle, client.JumpPixels);

        // A key typed during the jump is lost when SPACE empties the keyboard buffer at its end (6b27).
        client.Input('v');
        client.Advance(0, TimeSpan.FromSeconds(11));
        Assert.Null(client.JumpFilm);
        Assert.Empty(client.JumpPixels);
        Assert.Equal("HyperJumpHyperJumpCompleted", client.Messages[^1]);
        client.Advance(0, TimeSpan.FromSeconds(1));
        Assert.Equal(Ultima1SpaceView.Front, flight.View);
    }

    [Theory]
    [InlineData(Ultima1SpaceView.Top, 50.0, 54.0, 0)]
    [InlineData(Ultima1SpaceView.Top, 50.0, 128.0, 2)]
    [InlineData(Ultima1SpaceView.Front, 49.0, 1.0, 0)]
    [InlineData(Ultima1SpaceView.Front, 49.0, 1.2, 1)]
    [InlineData(Ultima1SpaceView.Front, 51.0, 15.0, 0)]
    [InlineData(Ultima1SpaceView.Front, 51.0, 16.0, 1)]
    [InlineData(Ultima1SpaceView.Front, 59.45, 7.0, 0)]
    [InlineData(Ultima1SpaceView.Front, 59.45, 7.5, 1)]
    [InlineData(Ultima1SpaceView.Front, 49.0, 322.2, 20)]
    public void ThePollsWorkHoldsWholeTicksOrRetracePeriods(Ultima1SpaceView view, double pass, double ms, int units) =>
        Assert.Equal((view == Ultima1SpaceView.Top ? Tick : Retrace) * units,
            Ultima1SurfaceClient.FlightWorkHold(view, TimeSpan.FromMilliseconds(pass), TimeSpan.FromMilliseconds(ms)));

    [Theory]
    [InlineData(40, 33, true, false, 4)]
    [InlineData(40, 34, true, false, 3)]
    [InlineData(39, 32, true, false, 4)]
    [InlineData(39, 33, true, false, 3)]
    [InlineData(40, 33, false, false, 3)]
    [InlineData(40, 31, false, false, 4)]
    [InlineData(40, 40, true, true, 4)]
    public void APlainFrontViewPassTakesThePeriodsItsStarFrameSpans(int erased, int plotted, bool sound, bool target,
        int periods)
    {
        // The cycle-exact model: 56.31 + 0.2264 per star erased - 0.4573 per star plotted, 0.87 ms less with Noise
        // off; four periods past 50.06 ms. With an alien ship 59.45 ms, always four.
        var pass = Ultima1SurfaceClient.FrontPassWork(new Ultima1StarFrame(erased, plotted), target, sound);
        Assert.Equal(periods, Ultima1SurfaceClient.FrontPassRetraces(pass));
    }

    [Fact]
    public void AnIdleFrontViewPollTakesOnePeriodMoreWhenItsPassOverrunsThree()
    {
        // Idle front-view polls at speed 8: three periods of drawing then the one-retrace wait, or four when the
        // star frame's work passes three periods.
        var client = Flying();
        foreach (var key in "v8")
        {
            client.Input(key);
            client.Advance(0, TimeSpan.FromSeconds(1));
        }
        var flight = client.Session.Space!;
        Assert.Equal(Ultima1SpaceView.Front, flight.View);
        Assert.Null(flight.Target);
        var stars = flight.StarOffsets.ToArray();
        int? expected = null;
        var counts = new HashSet<int>();
        for (var gap = 0; gap < 400; )
        {
            client.Advance(0, Retrace);
            gap++;
            if (flight.StarOffsets.SequenceEqual(stars))
                continue;
            if (expected is { } periods)
            {
                Assert.Equal(periods, gap);
                counts.Add(gap);
            }
            stars = flight.StarOffsets.ToArray();
            expected = Ultima1SurfaceClient.FrontPassRetraces(
                Ultima1SurfaceClient.FrontPassWork(flight.LastStarFrame, false, flight.Character.SoundEnabled));
            gap = 0;
            if (counts.Count == 2)
                break;
        }
        // Over a few dozen frames both counts turn up.
        Assert.Equal([3, 4], counts.Order());
    }

    [Fact]
    public void ARefusalHoldsTheTopViewForItsLines()
    {
        // H in the top view prints three lines (63 characters here, sound off): 207 ms, three whole ticks after the
        // poll's two.
        var client = Flying();
        Assert.False(client.Session.Space!.Character.SoundEnabled);
        client.Advance(0, Tick * 10);
        client.Input('h');
        client.Input('h');
        var times = new List<TimeSpan>();
        var count = client.Messages.Count;
        for (var t = TimeSpan.Zero; t < Tick * 12 && times.Count < 2; t += Tick / 8)
        {
            client.Advance(0, Tick / 8);
            if (client.Messages.Count > count)
            {
                times.Add(t);
                count = client.Messages.Count;
            }
        }
        Assert.Equal(2, times.Count);
        Assert.InRange(times[1] - times[0], Tick * 5 - Tick / 8, Tick * 5 + Tick / 8);
    }

    [Fact]
    public void FireAtSpeedEightHoldsTheFrontViewForItsLasersAndCue()
    {
        var quiet = FireGap(sound: false);
        var loud = FireGap(sound: true);
        // Without sound: the line, the fuel counter and the lasers push the next frame by whole retrace periods.
        Assert.True(quiet >= Retrace * 3 + Ultima1SurfaceClient.FlightWorkHold(Ultima1SpaceView.Front,
            TimeSpan.FromMilliseconds(47.9), TimeSpan.FromMilliseconds(93.2 + 11.9)) - Tick / 8);
        // With sound cue 8 (192.53 ms) plays to the end as well, about eleven or twelve periods more.
        Assert.InRange(loud - quiet, Retrace * 10, Retrace * 13);
    }

    // The time between two Fire commands typed together at speed 8 in the front view.
    private static TimeSpan FireGap(bool sound)
    {
        var client = Flying();
        foreach (var key in "v8")
        {
            client.Input(key);
            client.Advance(0, TimeSpan.FromSeconds(1));
        }
        if (client.Session.Space!.Character.SoundEnabled != sound)
        {
            client.Input('n');
            client.Advance(0, TimeSpan.FromSeconds(1));
        }
        Assert.Equal(sound, client.Session.Space!.Character.SoundEnabled);
        client.Input('f');
        client.Input('f');
        var times = new List<TimeSpan>();
        var count = client.Messages.Count;
        var step = Retrace / 4;
        for (var t = TimeSpan.Zero; t < TimeSpan.FromSeconds(3) && times.Count < 2; t += step)
        {
            client.Advance(0, step);
            if (client.Messages.Count > count)
            {
                times.Add(t);
                count = client.Messages.Count;
            }
        }
        Assert.Equal(2, times.Count);
        return times[1] - times[0];
    }

    [Fact]
    public void TheDosLaunchHoldsTheFirstPollForItsChartAndTheHomeSector()
    {
        var client = new Ultima1SurfaceClient(Ultima1FlightMessageTests.Session(shields: 50), _ => { })
        {
            DosPresentation = true, FlightText = Text
        };
        client.Input('b');
        client.Input(' ');
        var flight = client.Session.Space!;
        // The home sector's top view: the background, the star, the station, the planet and three ships, as the
        // model drew it at launch (356.32 ms), then the launch's other work (297.0 ms).
        var draw = Ultima1SurfaceClient.ViewDrawTime(flight, Ultima1SpaceView.Top);
        Assert.InRange(draw.TotalMilliseconds, 355.8, 356.9);
        Assert.Equal(TimeSpan.FromMilliseconds(297.0) + draw, Ultima1SurfaceClient.LaunchWork(flight));

        client.Input('n');
        var lines = client.Messages.Count;
        client.Advance(0, Ultima1SurfaceClient.LaunchWork(flight) - Tick / 8);
        Assert.Equal(lines, client.Messages.Count);
        client.Advance(0, Tick / 4);
        Assert.Equal("NoiseNoiseOn", client.Messages[^1]);
    }

    [Fact]
    public void VFromTheTopViewHoldsTheFrontViewForItsLineAndTheRedraw()
    {
        // V's line ("View", 21.82 ms by the line model), its own work (2.17 ms) and the front view's redraw
        // (128.94 ms) push the first front-view frame by whole retrace periods after the top view's two ticks.
        var client = Flying();
        Assert.Equal(TimeSpan.FromMilliseconds(128.94),
            Ultima1SurfaceClient.ViewDrawTime(client.Session.Space!, Ultima1SpaceView.Front));
        client.Input('v');
        client.Input('n');
        var times = new List<TimeSpan>();
        var count = client.Messages.Count;
        var step = Retrace / 4;
        for (var t = TimeSpan.Zero; t < TimeSpan.FromSeconds(2) && times.Count < 2; t += step)
        {
            client.Advance(0, step);
            if (client.Messages.Count > count)
            {
                times.Add(t);
                count = client.Messages.Count;
            }
        }
        Assert.Equal(Ultima1SpaceView.Front, client.Session.Space!.View);
        Assert.Equal(2, times.Count);
        // The top view drew no star frame yet: the pass is timed by the field's starting counts.
        var pass = Ultima1SurfaceClient.FrontPassWork(new Ultima1StarFrame(40, 40), false, false);
        var expected = Tick * 2 + Ultima1SurfaceClient.FlightWorkHold(Ultima1SpaceView.Front, pass,
            TimeSpan.FromMilliseconds(21.82 + 2.17 + 128.94));
        Assert.Equal(Retrace * 9, expected - Tick * 2);
        Assert.InRange(times[1] - times[0], expected - step, expected + step);
    }

    [Fact]
    public void WithoutSpacesLinesAnUnboundKeyIsIgnoredAndHoldsNoPoll()
    {
        var client = Flying(dos: false);
        client.Input('q');
        client.Input('z');
        client.Advance(0, Tick * 2);

        Assert.Equal(Ultima1SpaceStage.Status, client.Session.Space!.Stage);
    }

    // Board, skip the countdown and run one poll; the shuttle starts in top view.
    private static Ultima1SurfaceClient Flying(bool dos = true)
    {
        var client = new Ultima1SurfaceClient(Ultima1FlightMessageTests.Session(shields: 50), _ => { })
        {
            DosPresentation = dos, FlightText = dos ? Text : null
        };
        client.Input('b');
        client.Input(' ');
        Assert.Equal(Ultima1SpaceStage.Flight, client.Session.Space!.Stage);
        // The DOS launch holds the first poll for its chart and the home sector's drawing.
        client.Advance(0, (dos ? Ultima1SurfaceClient.LaunchWork(client.Session.Space) : TimeSpan.Zero) + Tick * 2);
        return client;
    }
}
