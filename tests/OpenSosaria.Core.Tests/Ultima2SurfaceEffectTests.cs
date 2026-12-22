using System.Text;
using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

/// <summary>The order of text, sounds and redraws in a turn. The expected orders are those of instruction replays of
/// the Sierra DOS program (docs/re/ultima2/dos-presentation.md, "Surface effects").</summary>
public sealed class Ultima2SurfaceEffectTests
{
    private const byte Grass = 8;

    [Theory]
    [InlineData(Ultima2Vehicle.OnFoot, Grass, "Footsteps Turn Redraw")]
    [InlineData(Ultima2Vehicle.Horse, Grass, "Hoofbeats Turn Redraw")]
    [InlineData(Ultima2Vehicle.Plane, Grass, "Footsteps Turn Redraw")]
    [InlineData(Ultima2Vehicle.Frigate, Grass, "Refused Turn Redraw")]
    [InlineData(Ultima2Vehicle.Rocket, Grass, "Refused Turn Redraw")]
    // Steps sound even when the way is blocked.
    [InlineData(Ultima2Vehicle.OnFoot, 0x10, "Footsteps Refused Turn Redraw")]
    public void AStepClicksOnceForEachFootfall(Ultima2Vehicle vehicle, byte terrain, string expected)
    {
        var log = new Log();
        var live = log.Start(vehicle);
        live.Map.SetCell(21, 20, terrain);
        live.Step(Ultima2SurfaceCommand.East);
        Assert.Equal(expected, log.ToString());
    }

    [Theory]
    [InlineData(false, false, "[FieldDamage] Damage/HitMark(0,0) Footsteps Turn Redraw")]
    [InlineData(true, false, "[FieldAverted] Damage Footsteps Turn Redraw")]
    [InlineData(false, true, "[FieldDamage] Damage/HitMark(0,0) [LegsParalysed] Refused Turn Redraw")]
    public void AForceFieldSoundsBeforeTheStep(bool ring, bool paralysed, string expected)
    {
        var log = new Log();
        if (paralysed)
            log.Rolls = [0, 200, 200, 3];
        var live = log.Start(ring: ring, actor: paralysed ? (22, 20, 0x34, 64) : null);
        if (paralysed)
        {
            live.Step(Ultima2SurfaceCommand.Pass);
            for (var slot = 0; slot < live.Map.Actors.Length; slot++)
                live.Map.Actors[slot] = NoActors()[0];
        }
        live.Map.SetCell(21, 20, 0x5C);
        log.Clear();
        live.Step(Ultima2SurfaceCommand.East);
        Assert.Equal(expected, log.ToString());
    }

    [Fact]
    public void AttacksOfATurnSoundTogetherAfterTheRedrawWithTheHitsFirst()
    {
        // The first monster misses and the second one hits.
        var log = new Log { Rolls = [255, 0, 0, 255, 255, 254] };
        var live = log.Start(actor: (21, 20, 0x30, 32));
        live.Map.Actors[30] = new(19, 20, 32, 0x30, Grass, 0, 0, 0);
        live.Map.SetCell(19, 20, 0x30);
        live.Step(Ultima2SurfaceCommand.Pass);
        Assert.Equal("Turn Redraw MonsterApproach Damage/HitMark(0,0) MonsterApproach", log.ToString());
    }

    [Theory]
    [InlineData(0x34, 1, "Turn [LegMagic] Cast/Inverted Redraw")]
    [InlineData(0x34, 200, "Turn [LegMagic] Cast/Inverted [LegMagicAverted] Redraw")]
    [InlineData(0x38, 1, "Turn [ArmMagic] Cast/Inverted Redraw")]
    [InlineData(0x38, 200, "Turn [ArmMagic] Cast/Inverted [ArmMagicAverted] Redraw")]
    [InlineData(0x3C, 1, "Turn [SleepMagic] Cast/Inverted Redraw")]
    [InlineData(0x3C, 200, "Turn [SleepMagic] Cast/Inverted [SleepMagicAverted] Redraw")]
    // The missile counts as two attacks that both hit.
    [InlineData(0xF8, 1, "Turn [MagicMissile] Cast/Inverted Redraw MonsterApproach Damage/HitMark(0,0) " +
        "MonsterApproach Damage/HitMark(0,0)")]
    public void HostileMagicPrintsThenInvertsTheOldPicture(byte caster, byte ward, string expected)
    {
        var log = new Log { Rolls = [0, ward] };
        var live = log.Start(actor: (22, 20, caster, 64), wards: true);
        live.Step(Ultima2SurfaceCommand.Pass);
        Assert.Equal(expected, log.ToString());
    }

    [Fact]
    public void AThiefPrintsWhatItDidBeforeItsAttackSounds()
    {
        var log = new Log { Rolls = [255, 0, 3, 0, 0] };
        var live = log.Start(actor: (21, 20, 0xFC, 64), wards: true);
        live.Step(Ultima2SurfaceCommand.Pass);
        Assert.StartsWith("Turn [Theft] Redraw MonsterApproach", log.ToString());
        // Other editions attack at once, and tell of the theft first.
        Assert.Equal("\r[Theft]".Length, Assert.Single(log.AttackTextLengths));
        Assert.Equal(0, live.Items[3]);
    }

    [Theory]
    [InlineData(0, "Attack [Hit] Impact/HitMark(1,0)")]
    [InlineData(255, "Attack [Miss]")]
    public void ThePlayersAttackMarksItsTarget(byte roll, string expected)
    {
        var log = new Log { Rolls = [roll] };
        var live = log.Start(actor: (21, 20, 0x30, 200));
        live.Step(Ultima2SurfaceCommand.Attack);
        log.Clear();
        live.Step(Ultima2SurfaceCommand.East);
        Assert.StartsWith(expected + " Turn", log.ToString());
    }

    [Fact]
    public void ACannonSoundsAsAMonsterDoesAndItsHitPrintsNothing()
    {
        var log = new Log { Rolls = [0] };
        var live = log.Start(Ultima2Vehicle.Frigate, actor: (21, 20, 0x30, 200));
        live.Step(Ultima2SurfaceCommand.Fire);
        log.Clear();
        live.Step(Ultima2SurfaceCommand.East);
        Assert.StartsWith("MonsterApproach Impact/HitMark(1,0) Turn", log.ToString());
    }

    [Fact]
    public void ATimeDoorSweepsOnBothSidesOfTheJourney()
    {
        var log = new Log();
        var live = log.Start();
        live.Map.SetCell(21, 20, 0xC0);
        Assert.Equal(Ultima2SurfaceResult.Travelled, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal("Footsteps Transition Redraw Transition Turn Redraw", log.ToString());
    }

    [Theory]
    [InlineData(Ultima2SurfaceCommand.Board, true)]
    [InlineData(Ultima2SurfaceCommand.Xit, true)]
    [InlineData(Ultima2SurfaceCommand.Fire, true)]
    [InlineData(Ultima2SurfaceCommand.Descend, true)]
    [InlineData(Ultima2SurfaceCommand.Climb, false)]
    [InlineData(Ultima2SurfaceCommand.Enter, false)]
    [InlineData(Ultima2SurfaceCommand.Get, false)]
    [InlineData(Ultima2SurfaceCommand.Jump, false)]
    [InlineData(Ultima2SurfaceCommand.Negate, false)]
    [InlineData(Ultima2SurfaceCommand.Hyperspace, false)]
    [InlineData(Ultima2SurfaceCommand.View, false)]
    [InlineData(Ultima2SurfaceCommand.LaunchLand, false)]
    public void OnlySomeRefusalsBeep(Ultima2SurfaceCommand command, bool beeps)
    {
        var log = new Log();
        log.Start().Step(command);
        Assert.Equal((beeps ? "Refused " : "") + "Turn Redraw", log.ToString());
    }

    [Fact]
    public void AnExpiredDirectionBeeps()
    {
        var log = new Log();
        var live = log.Start();
        live.Step(Ultima2SurfaceCommand.Attack);
        log.Clear();
        live.ExpireDirection();
        Assert.Equal("[DirectionExpired] Refused Turn Redraw", log.ToString());
    }

    private static Ultima2SurfaceActor[] NoActors() =>
        Enumerable.Range(0, 32).Select(_ => new Ultima2SurfaceActor(0, 0, 0, 0, 0, 0, 0, 0)).ToArray();

    /// <summary>Writes down the DOS events and the messages before each of them. Prompts of the command are left out.</summary>
    private sealed class Log
    {
        private readonly StringBuilder text = new();
        private Ultima2Surface? live;
        private int rollIndex;
        private int printed;

        internal byte[] Rolls { get; set; } = [];

        /// <summary>How much text was printed before each monster's attack.</summary>
        internal List<int> AttackTextLengths { get; } = [];

        internal Ultima2Surface Start(Ultima2Vehicle vehicle = Ultima2Vehicle.OnFoot, bool ring = false, bool wards = false,
            (byte X, byte Y, byte Tile, byte HitPoints)? actor = null)
        {
            var items = new int[16];
            if (wards)
                Array.Fill(items, 1);
            if (ring)
                items[0] = 1;
            // The keys to the ship, the plane and the rocket.
            if (vehicle is not (Ultima2Vehicle.OnFoot or Ultima2Vehicle.Horse))
                Array.Fill(items, 1);
            var cells = Enumerable.Repeat(Grass, 4096).ToArray();
            live = new(2, 20, 20, 9000, 40_000, 0, items, 0, 0, 0, 0,
                (_, _) => new((byte[])cells.Clone(), NoActors()),
                Enumerable.Repeat(new[] { (10, 10), (21, 20), (30, 30), (40, 40) }, 5).ToArray(),
                () => rollIndex < Rolls.Length ? Rolls[rollIndex++] : (byte)255, combat: new(0, 0x30, 0, 0, 0, 0),
                combatText: (message, _) => $"[{message}]", eventText: message => $"[{message}]",
                sound: Cue, dosSound: Cue, report: Report);
            live.Map.SetCell(20, 20, vehicle switch
            {
                Ultima2Vehicle.Horse => 0x44,
                Ultima2Vehicle.Frigate => 0x48,
                Ultima2Vehicle.Plane => 0x4C,
                Ultima2Vehicle.Rocket => 0x50,
                _ => Grass
            });
            if (vehicle != Ultima2Vehicle.OnFoot)
            {
                Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
                live.Map.SetCell(20, 20, Grass);
            }
            if (actor is { } placed)
            {
                live.Map.Actors[31] = new(placed.X, placed.Y, placed.HitPoints, placed.Tile, Grass, 0, 0, 0);
                live.Map.SetCell(placed.X, placed.Y, placed.Tile);
            }
            rollIndex = 0;
            Clear();
            return live;
        }

        internal void Clear()
        {
            text.Clear();
            printed = 0;
        }

        public override string ToString() => text.ToString().Trim();

        private void Cue(Ultima2SoundCue cue)
        {
            Print();
            text.Append(cue);
            if (live!.EffectPicture != Ultima2EffectPicture.Plain)
                text.Append('/').Append(live.EffectPicture);
            if (live.EffectPicture == Ultima2EffectPicture.HitMark)
                text.Append($"({live.EffectOffset.X},{live.EffectOffset.Y})");
            text.Append(' ');
        }

        private void Report(Ultima2TurnEvent item)
        {
            if (item == Ultima2TurnEvent.ActorAttacks)
                AttackTextLengths.Add(live?.LastDialogue?.Length ?? 0);
            if (item is not (Ultima2TurnEvent.WorldTurn or Ultima2TurnEvent.Redraw))
                return;
            Print();
            text.Append(item == Ultima2TurnEvent.WorldTurn ? "Turn " : "Redraw ");
        }

        private void Print()
        {
            var reply = live?.LastDialogue ?? "";
            if (reply.Length > printed)
                text.Append(reply[printed..].Replace("\r", "", StringComparison.Ordinal)
                    .Replace("][", "] [", StringComparison.Ordinal)).Append(' ');
            printed = reply.Length;
        }
    }
}
