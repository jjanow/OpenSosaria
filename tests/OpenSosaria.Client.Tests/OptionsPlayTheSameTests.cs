using System.Text.Json;
using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// Akalabeth, Ultima I and Ultima II come to the same game with the automap and without, and the first two at a faster pace. Each test plays a module that
/// was imported from the player's files (see <see cref="AutosaveTests"/>); without one there is nothing to test.
/// </summary>
public sealed class OptionsPlayTheSameTests : IDisposable
{
    private static readonly TimeSpan Frame = TimeSpan.FromSeconds(1.0 / 60);
    private readonly string root = Directory.CreateTempSubdirectory("opensosaria-options-").FullName;
    public void Dispose() => Directory.Delete(root, recursive: true);

    private static string? Module(string name) => Environment.GetEnvironmentVariable($"OPENSOSARIA_{name}_MODULE");

    private sealed class Noon : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(1986, 6, 1, 12, 0, 0, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public void Akalabeth()
    {
        if (Module("AK") is not { } directory)
            return;
        var dungeons = 0;
        for (var lucky = 1; lucky < 10; lucky++)
        {
            var usual = Play(1, map: null, lucky, out var frames);
            Assert.Equal(usual, Play(4, map: null, lucky, out var fast));
            Assert.True(fast < frames, $"{fast} frames against {frames}");
            var map = new Automap("test");
            map.FromFile(null, []);
            Assert.Equal(usual, Play(1, map, lucky, out _));
            Assert.False(map.IsEmpty);
        }
        Assert.True(dungeons > 0);

        string Play(int pace, Automap? map, int lucky, out int frames)
        {
            var startup = AkalabethStartup.Load(directory);
            var preview = new StartupPreview(startup, Apple2TitlePack.Load(directory));
            var steps = new Random(lucky);
            var shown = 0;
            while (preview.Title.Stage != TitleStage.Startup)
            {
                preview.Type(' ');
                Wait();
            }
            foreach (var number in new[] { lucky, 3 })
            {
                preview.Type((char)('0' + number % 10));
                preview.Accept();
            }
            preview.Choose(0);
            preview.Choose(0);
            for (var i = 0; i < 8; i++)
                preview.Choose(preview.Shop!.Offers.ToList().FindIndex(offer => offer.ItemKey == startup.FoodItemKey));
            // The shop's farewell is what is waited for.
            preview.Choose(preview.ChoiceCount - 1);
            for (var i = 0; i < 60; i++)
            {
                Wait();
                var surface = preview.Surface!;
                if (map is not null)
                    surface.Observe(map);
                switch (surface.Step)
                {
                    case AkalabethSurfaceStep.Command when surface.World[surface.Position.X, surface.Position.Y] == AkalabethOverworldTile.Dungeon && i % 3 != 0:
                        preview.TakeSurfaceCommand(AkalabethSurfaceAction.Enter);
                        dungeons++;
                        break;
                    case AkalabethSurfaceStep.Command:
                        preview.TakeSurfaceCommand((AkalabethSurfaceAction)steps.Next((int)AkalabethSurfaceAction.North, (int)AkalabethSurfaceAction.South + 1));
                        break;
                    case AkalabethSurfaceStep.DungeonCommand:
                        preview.TakeDungeonCommand((AkalabethDungeonAction)steps.Next((int)AkalabethDungeonAction.Forward, (int)AkalabethDungeonAction.Attack));
                        break;
                    default:
                        i = 60;
                        break;
                }
            }
            frames = shown;
            var end = preview.Surface!;
            return end.CanSave ? JsonSerializer.Serialize(end.ToSave()) : $"{end.Step} {end.Attributes}";

            void Wait()
            {
                for (var waited = 0; waited == 0 || !preview.KeepsTime && waited < 6000; waited++, shown++)
                    ScaledGame.Pass(pace, () => preview.KeepsTime, () => preview.Advance(Frame));
            }
        }
    }

    [Fact]
    public void Ultima1()
    {
        if (Module("U1") is not { } directory)
            return;
        _ = AutosaveTests.Ultima1WithAnn(directory, root, new Noon());
        var fresh = File.ReadAllBytes(Path.Combine(root, "PLAYER1.U1"));
        var usual = Play(1, map: null, out var frames);
        Assert.Equal(usual, Play(4, map: null, out var fast));
        Assert.True(fast < frames, $"{fast} frames against {frames}");
        var map = new Automap("test");
        map.FromFile(null, []);
        Assert.Equal(usual, Play(1, map, out _));
        Assert.False(map.IsEmpty);

        string Play(int pace, Automap? map, out int shown)
        {
            var folder = Path.Combine(root, $"{pace}{map is null}");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "PLAYER1.U1");
            File.WriteAllBytes(path, fresh);
            var startup = Ultima1Startup.Load(directory, folder, new Noon());
            startup.AdvanceTitle(1000);
            for (var i = 0; startup.Stage != Ultima1StartupStage.Menu && i < 50; i++)
            {
                startup.Press(new('\r', ConsoleKey.Enter, false, false, false));
                startup.AdvanceTitle(400);
            }
            startup.Press(new('b', 0, false, false, false));
            startup.Press(new('1', 0, false, false, false));
            var client = new Ultima1SurfaceClient(startup.StartSession(), _ => { });
            var steps = new Random(3);
            var log = new System.Text.StringBuilder();
            var (remainder, deaths) = (TimeSpan.Zero, 0);
            shown = 0;
            for (var i = 0; i < 3000 && deaths < 2; i++)
            {
                // Every now and then nobody presses a key, and turns pass by themselves.
                for (var idle = i % 100 == 99 ? 400 : 1; idle > 0; shown++)
                {
                    if (client.KeepsTime)
                        idle--;
                    ScaledGame.Pass(pace, () => client.KeepsTime, () =>
                    {
                        remainder += Frame;
                        var ticks = (int)(remainder.Ticks / Ultima1SurfaceClient.DosTick.Ticks);
                        remainder -= ticks * Ultima1SurfaceClient.DosTick;
                        client.Advance(ticks, Frame);
                    });
                    if (map is not null)
                        client.Session.Observe(map);
                }
                var direction = (OverworldAction)steps.Next(4);
                if (steps.Next(6) == 0)
                    client.Input("e ai"[steps.Next(4)]);
                else
                    client.Input('\0', direction);
                if (!client.Session.IsAlive)
                    deaths++;
                log.Append(client.Session.Position).Append(client.Session.Character.HitPoints).Append(client.Session.Turns).Append('\n');
            }
            Assert.True(deaths > 0, "Nobody died, so nothing was waited for.");
            return log.ToString();
        }
    }

    [Fact]
    public void Ultima2WithTheMap()
    {
        if (Module("U2") is not { } directory)
            return;
        var startup = new Ultima2DosStartup(Ultima2DosModule.Load(directory));
        var creator = startup.BeginCreation();
        foreach (var key in "15151515151511MTEST\rY")
            creator.Press(key);
        startup.SaveCharacter();
        var (plain, mapped) = (startup.Play().BeginSurface(7), startup.Play().BeginSurface(7));
        var map = new Automap("test");
        map.FromFile(null, []);
        var steps = new Random(4);
        Ultima2SurfaceCommand[] commands = [.. Enum.GetValues<Ultima2SurfaceCommand>().Where(command => command <= Ultima2SurfaceCommand.Pass), Ultima2SurfaceCommand.Enter];
        for (var i = 0; i < 1500 && !plain.IsDead; i++)
        {
            mapped.Observe(map, Ultima2Sight.Dos);
            var command = commands[steps.Next(commands.Length)];
            Assert.Equal(plain.Step(command), mapped.Step(command));
            Assert.Equal((plain.Position, plain.Area), (mapped.Position, mapped.Area));
            if (i % 50 == 0)
                Assert.Equal(plain.Snapshot().Actors, mapped.Snapshot().Actors);
        }
        Assert.Equal(plain.Snapshot().Actors, mapped.Snapshot().Actors);
        Assert.False(map.IsEmpty);
    }
}
