using System.Buffers.Binary;
using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>The faster pace: what the player waits for goes by faster, and everything else is as it is without it.</summary>
public sealed class PaceTests
{
    private const double Frame = 1.0 / 60;

    [Fact]
    public void TheUsualPaceLetsAFramePassOnce()
    {
        Assert.Equal(1, new ClientSettings().Pace);
        var frames = 0;
        Assert.Equal(1, ScaledGame.Pass(1, () => throw new InvalidOperationException("Not asked."), () => frames++));
        Assert.Equal(1, frames);
    }

    [Theory]
    [InlineData(2, 100, 2)]
    [InlineData(4, 100, 4)]
    [InlineData(4, 3, 3)]
    [InlineData(4, 0, 1)]
    public void AFrameIsRepeatedUntilAKeyIsWaitedFor(int pace, int waitsAfter, int expected)
    {
        var frames = 0;
        Assert.Equal(expected, ScaledGame.Pass(pace, () => frames >= waitsAfter, () => frames++));
        Assert.Equal(expected, frames);
    }

    [Fact]
    public void ASoundAtTheUsualPaceIsTheSame()
    {
        var sound = Wave(1000, 0.2);
        Assert.Same(sound, new SoundShortener().Shorten(sound, 1, follows: true));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void AShorterSoundKeepsItsPitch(int pace)
    {
        var sound = Wave(1000, 1);
        var shorter = new SoundShortener().Shorten(sound, pace, follows: false);
        Assert.Equal(sound.Length / pace, shorter.Length);
        // A wave of 1000 to the second crosses the middle 2000 times.
        Assert.InRange(Crossings(shorter) * pace, 1900, 2100);
        Assert.Equal(0, BinaryPrimitives.ReadInt16LittleEndian(shorter.AsSpan(shorter.Length - 2)));
    }

    [Fact]
    public void AClickInALongSilenceIsHeard()
    {
        var sound = new byte[48_000 * 2];
        BinaryPrimitives.WriteInt16LittleEndian(sound.AsSpan(35_000 * 2), 4096);
        var shorter = new SoundShortener().Shorten(sound, 4, follows: false);
        Assert.Contains(4096, Enumerable.Range(0, shorter.Length / 2).Select(i => (int)BinaryPrimitives.ReadInt16LittleEndian(shorter.AsSpan(i * 2))));
    }

    /// <summary>Many short sounds one after another do not fall behind the game.</summary>
    [Theory]
    [InlineData(0.002)]
    [InlineData(0.017)]
    [InlineData(0.05)]
    public void SoundsDoNotPileUp(double seconds)
    {
        var shortener = new SoundShortener();
        var (played, passed) = (0.0, 0.0);
        for (var i = 0; i < 400; i++)
        {
            played += shortener.Shorten(Wave(500, seconds), 4, follows: true).Length / 2;
            passed += Math.Round(seconds * 48_000) / 4;
            Assert.InRange(played - passed, -SoundShortener.Piece, 3 * SoundShortener.Piece);
        }
    }

    private static byte[] Wave(int frequency, double seconds)
    {
        var samples = new byte[(int)Math.Round(seconds * 48_000) * 2];
        for (var i = 0; i < samples.Length / 2; i++)
            BinaryPrimitives.WriteInt16LittleEndian(samples.AsSpan(i * 2), (short)(i * 2L * frequency / 48_000 % 2 * 4096));
        samples.AsSpan(samples.Length - 2).Clear();
        return samples;
    }

    private static int Crossings(byte[] sound)
    {
        var levels = Enumerable.Range(0, sound.Length / 2).Select(i => BinaryPrimitives.ReadInt16LittleEndian(sound.AsSpan(i * 2)) > 2048).ToArray();
        return levels.Zip(levels.Skip(1)).Count(pair => pair.First != pair.Second);
    }

    /// <summary>Ultima III's journey with the clock that the game's window has.</summary>
    [Fact]
    public void Ultima3ComesToTheSameGameInLessTime()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U3_MODULE") is not { } directory)
            return;
        var module = Ultima3DosModule.Load(directory);
        var keys = "sZa s".Select(letter => Ultima3Keys.ForCharacter(letter)!.Value).Concat([Ultima3Keys.Right, Ultima3Keys.Left, Ultima3Keys.Down]).ToArray();
        Check(pace =>
        {
            var files = new Ultima3QuitTests.Files(module);
            var typed = new Ultima3QuitTests.Keys();
            long now = 0, busyUntil = 0;
            var journey = new Ultima3Journey(module.CreateSession(files, new byte[16]), new Ultima3Screen(module.Font(), new(module.Tiles())), module.GameText(), typed,
                name => module.OriginalFile(name)!, clocks => busyUntil = Math.Max(busyUntil, now - Ultima1DosAudio.ClockRate / 30) + clocks,
                sound => busyUntil = Math.Max(busyUntil, now) + Ultima3Speaker.Periods(sound.Cue, sound.Argument, () => 1).Sum(period => (long)period));
            return new(() => ScaledGame.Pass(pace, () => journey.KeepsTime, () =>
            {
                now += (long)(Frame * Ultima1DosAudio.ClockRate);
                while (now >= busyUntil && journey.Advance(now)) { }
            }), () => journey.KeepsTime && typed.Left.Count == 0, key => typed.Left.Enqueue(key), () => (journey.Session.Party.ToFile(), journey.Session.Random.Snapshot(), 0));
        }, keys);
    }

    [Fact]
    public void Ultima4ComesToTheSameGameInLessTime()
    {
        if (Ultima4HostTests.Start() is null)
            return;
        Check(pace =>
        {
            var (host, files, _) = Ultima4HostTests.Start()!.Value;
            var module = files.Module;
            var party = new Ultima4Party(module.OriginalFile("PARTY.NEW")!) { Size = 1, X = 86, Y = 107 };
            files.Written["PARTY.SAV"] = party.ToFile();
            files.Written["MONSTERS.SAV"] = new byte[Ultima4Objects.Length];
            host.LoadGame();
            return new(() => ScaledGame.Pass(pace, () => host.KeepsTime, () => host.Advance(Frame)), () => host.KeepsTime && !host.HasKeys, host.Type,
                () => (host.Session!.Party.ToFile(), host.Session.Random.Snapshot(), host.Session.Party.Moves));
        }, [.. "l l ".Select(letter => Ultima3Keys.ForCharacter(letter)!.Value), Ultima3Keys.Down, Ultima3Keys.Left, Ultima3Keys.Space], idleFrames: (int)(Ultima4Session.IdleSeconds * 60) + 60);
    }

    [Fact]
    public void Ultima5ComesToTheSameGameInLessTime()
    {
        if (Ultima5HostTests.Start(Ultima5PresentationChoice.Dos) is null)
            return;
        Check(pace =>
        {
            var (host, files, _, module) = Ultima5HostTests.Start(Ultima5PresentationChoice.Dos)!.Value;
            files.Written["SAVED.GAM"] = Ultima5PaceTests.Party(module, 2, 12);
            files.Written["SAVED.OOL"] = new byte[0x200];
            host.LoadGame();
            while (host.HasKeys || !host.KeepsTime)
                host.Advance(Frame);
            // The wind was drawn while the game was loaded, from numbers that nobody chose.
            host.Session.State.Wind = 0;
            host.Session.Random.State = 1;
            return new(() => ScaledGame.Pass(pace, () => host.KeepsTime, () => host.Advance(Frame)), () => host.KeepsTime && !host.HasKeys, host.Type,
                () => (host.Session.State.Save, BitConverter.GetBytes(host.Session.Random.State), 0));
        }, [Ultima5Keys.Down, Ultima5Keys.Left, 'L', Ultima5Keys.Up, Ultima5Keys.Space]);
    }

    private sealed record Run(Action Pass, Func<bool> Waits, Action<ushort> Type, Func<(byte[] Party, byte[] Random, long Turns)> State);

    /// <summary>Plays the same keys at each pace, one whenever a key is waited for, and compares what comes of it and how long it takes.</summary>
    private static void Check(Func<int, Run> begin, ushort[] keys, int idleFrames = 0)
    {
        var usual = Play(1);
        var shown = usual.Shown;
        foreach (var pace in new[] { 2, 4 })
        {
            var fast = Play(pace);
            Assert.Equal(usual.State.Party, fast.State.Party);
            Assert.Equal(usual.State.Random, fast.State.Random);
            Assert.True(fast.Shown < shown, $"{fast.Shown} frames against {shown}");
            shown = fast.Shown;
            Assert.Equal(usual.Turns, fast.Turns);
        }

        ((byte[] Party, byte[] Random, long Turns) State, int Shown, long Turns) Play(int pace)
        {
            var run = begin(pace);
            var shown = 0;
            foreach (var key in keys)
            {
                Settle();
                run.Type(key);
                run.Pass();
                shown++;
            }
            Settle();
            var state = run.State();
            // A turn that passes by itself comes as late as ever.
            for (var frame = 0; frame < idleFrames; frame++)
                run.Pass();
            return (state, shown, run.State().Turns - state.Turns);

            void Settle()
            {
                for (var frames = 0; !run.Waits(); frames++, shown++)
                {
                    Assert.True(frames < 60 * 60, "No key is waited for in a minute.");
                    run.Pass();
                }
            }
        }
    }
}
