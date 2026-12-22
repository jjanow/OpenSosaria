using System.Text.Json;
using OpenSosaria.Core;

namespace OpenSosaria.Data.Tests;

public sealed class Ultima2DosStartupTests : IDisposable
{
    [Fact]
    public void StatusUsesOriginalColumnsAndContinuesStockAtColumnOne()
    {
        var status = new Dictionary<string, string>
        {
            ["Level"] = "\rRank ", ["Male"] = "M", ["Female"] = "F",
            ["Weapon"] = "  W-", ["Armour"] = "  A-", ["Spell"] = "S-",
            ["Torches"] = "T-", ["Keys"] = "K-", ["Tools"] = "U-",
            ["Weapons"] = "W: ", ["Armours"] = "A: ", ["Spells"] = "S: ", ["Items"] = "I: ",
            ["Plural"] = "s", ["Separator"] = "-"
        };
        var weapons = new string[] { "None", new string('w', 30), "Next" };
        var text = new Ultima2DosSharedText([], status, [], weapons, ["None", "A"], ["None", "S"],
            ["Item"], ["P", "Q", "R", "S", "T", "U"], ["Race"], ["Class"]);
        var bytes = new byte[256];
        "Test"u8.CopyTo(bytes);
        bytes[0x10] = (byte)'M';
        bytes[0x15] = bytes[0x16] = bytes[0x17] = bytes[0x18] = bytes[0x19] = bytes[0x1A] = 0x12;
        bytes[0x2B] = 2;
        bytes[0x2C] = bytes[0x2D] = 1;
        bytes[0x41] = bytes[0x42] = bytes[0x61] = bytes[0x81] = bytes[0xA0] = 1;

        var rows = text.StatusLines(new Ultima2DosSave(bytes));

        Assert.Equal(" Test", rows[0]);
        Assert.Equal(" Rank 00 M Race Class", rows[1]);
        Assert.StartsWith("T-", rows[3][29..]);
        Assert.StartsWith("K-", rows[4][32..]);
        Assert.StartsWith("S-S", rows[5][4..]);
        Assert.StartsWith("U-", rows[5][31..]);
        Assert.StartsWith("R-12", rows[6][16..]);
        Assert.StartsWith("T-12", rows[6][30..]);
        Assert.StartsWith("S-12", rows[7][15..]);
        Assert.StartsWith("U-12", rows[7][29..]);
        Assert.Equal(" W: " + new string('w', 30) + "s-01", rows[9]);
        Assert.Equal(" Nexts-01", rows[10]);
        Assert.Equal(" A: A-01", rows[12]);
        Assert.Equal(" S: Ss-01", rows[14]);
        Assert.Equal(" I: Items-01", rows[18]);
    }

    [Fact]
    public void CampaignSaveCapturesTheQuitBoundaryAndRestoresChangedMap()
    {
        var module = LoadModule(0x44);
        var startup = new Ultima2DosStartup(module);
        var creator = startup.BeginCreation();
        foreach (var key in "15151515151511MTEST\rY")
            creator.Press(key);
        startup.SaveCharacter();
        var session = startup.Play().BeginSurface(255);
        Assert.Equal(Ultima2SurfaceResult.Boarded, session.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.Moved, session.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(Ultima2SurfaceResult.Dismounted, session.Step(Ultima2SurfaceCommand.Xit));
        Assert.Equal(Ultima2SurfaceResult.AwaitingSave, session.Step(Ultima2SurfaceCommand.Quit));
        var expected = session.Snapshot();
        using var serialized = new MemoryStream();
        session.CaptureSave().Write(serialized);
        session.CompleteSave();
        serialized.Position = 0;
        var restored = Ultima2DosCampaignSave.Read(serialized).Open(module);
        Assert.Equal(expected.Position, restored.Position);
        Assert.Equal(expected.Character.TimeDoorTicks, restored.Character.TimeDoorTicks);
        Assert.Equal((byte)0x51, restored.Character.LastKey);
        Assert.Equal(expected.Map.Cells, restored.Map.Cells);
        Assert.Equal(expected.Actors, restored.Actors);
        Assert.Equal((byte)8, restored.Map.Cell(20, 20));
        Assert.Equal((byte)0x44, restored.Map.Cell(21, 20));
    }

    [Fact]
    public void TimeDoorWriteRetainsTheDepartureEraAndTheChargedFood()
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        original[0x38] = 6;
        original[0x39] = 5;
        original[0x3A] = 8;
        var module = LoadModule(8);
        var start = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play();
        start.Map.Cells[20 * 64 + 21] = 0xC0;
        start.Map.Cells[25 * 64 + 25] = 0x0C;
        var session = start.BeginSurface(255);

        Assert.Equal(Ultima2SurfaceResult.Travelled, session.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(4, session.World);
        Assert.Equal((3, 0), session.Position);
        var departure = Assert.IsType<Ultima2DosCampaignSave>(session.PendingAutomaticSave);
        using var serialized = new MemoryStream();
        departure.Write(serialized);
        serialized.Position = 0;
        var restored = Ultima2DosCampaignSave.Read(serialized).Open(module);
        Assert.Equal(2, restored.MapId.World);
        Assert.Equal((21, 20), restored.Position);
        Assert.Equal(39_981, restored.Character.FoodHundredths);
        Assert.Equal(5, restored.Character.TimeDoorTicks);
        Assert.Equal(0x05, restored.Character.LastKey);
        Assert.Equal(8, restored.Map.Cell(21, 20));
        Assert.Equal(0x0C, restored.Map.Cell(25, 25));
        session.CompleteAutomaticSave();
        Assert.Null(session.PendingAutomaticSave);

        Assert.Equal(Ultima2SurfaceResult.AwaitingSave, session.Step(Ultima2SurfaceCommand.Quit));
        var destination = session.CaptureSave().Open(module);
        Assert.Equal(4, destination.MapId.World);
        Assert.Equal(4, destination.Character.TimeDoorTicks);
        Assert.Equal(restored.Map.Cells, destination.SavedMaps.Single(map => map.World == 2).Cells);
        Assert.Equal(restored.Actors, destination.SavedMaps.Single(map => map.World == 2).Actors);
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("opensosaria-ultima2-startup-");

    [Fact]
    public void CreationSavesTheApprovedChoicesAndPlaysTheStartingMap()
    {
        var module = LoadModule();
        var startup = new Ultima2DosStartup(module);
        Assert.Throws<InvalidOperationException>(() => startup.Play());

        var creation = startup.BeginCreation();
        Enter(creation, "10x1010101010");
        Assert.Equal(Ultima2CreationStep.Race, creation.Step);
        Assert.Equal(0, creation.PointsRemaining);
        creation.Press('4');
        Assert.Equal(Ultima2CreationStep.Profession, creation.Step);
        creation.Press('1');
        Assert.Equal(Ultima2CreationStep.Sex, creation.Step);
        creation.Press('m');
        Assert.Equal(Ultima2CreationStep.Name, creation.Step);
        Enter(creation, "abcdefghijklmné");
        Assert.Equal(Ultima2CreationStep.Confirm, creation.Step);
        Assert.Throws<InvalidOperationException>(() => startup.SaveCharacter());
        creation.Press('y');

        var save = startup.SaveCharacter();
        Assert.Equal("ABCDEFGHIJKLMNé", save.Name);
        Assert.Equal((3, 0, (int)'M'), ((int)save.Race, save.Profession, save.Sex));
        Assert.Equal((30, 10, 10, 10, 15, 10),
            (save.Strength, save.Agility, save.Stamina, save.Charisma, save.Wisdom, save.Intelligence));
        Assert.Equal((400, 40_000, 400, 0), (save.HitPoints, save.FoodHundredths, save.Gold, save.Experience));
        Assert.True(module.PlayerMaster().IsEmpty);
        Assert.Throws<InvalidOperationException>(() => startup.BeginCreation());

        using var output = new MemoryStream();
        save.Write(output);
        var bytes = output.ToArray();
        Assert.Equal(0x82, bytes[14]);
        Assert.Equal(0, bytes[15]);
        Assert.Equal(0x30, bytes[0x15]);
        output.Position = 0;
        var reloaded = new Ultima2DosStartup(module, Ultima2DosSave.Read(output)).Play();
        Assert.Equal(new Ultima2DosMapId(Ultima2DosDisk.PlayerMaster, 2, 0), reloaded.MapId);
        Assert.Equal((20, 20), reloaded.Position);
        Assert.Equal(0x64, reloaded.Map.Cell(20, 20));
        Assert.Equal(31, reloaded.Actors.Single(actor => actor.IsOccupied).HitPoints);
    }

    [Fact]
    public void InvalidAllocationAndConfirmationResetTheDraftAndKeepTheDiskUntouched()
    {
        var startup = new Ultima2DosStartup(LoadModule());
        var creation = startup.BeginCreation();
        Enter(creation, "1509");
        Assert.True(creation.AllocationRejected);
        Assert.Equal(90, creation.PointsRemaining);
        Assert.Equal(Ultima2Attribute.Strength, creation.SelectedAttribute);
        Enter(creation, "8011");
        Assert.True(creation.AllocationRejected);
        Assert.Equal(90, creation.PointsRemaining);

        Enter(creation, "15151515151511Ffirst\rn");
        Assert.Equal(Ultima2CreationStep.Attributes, creation.Step);
        Assert.True(startup.PlayerDisk.IsEmpty);
        Assert.All(creation.Attributes, score => Assert.Equal(0, score));
        Enter(creation, "15151515151511Fsecond\b\rY");
        Assert.Equal("S", startup.SaveCharacter().Name);
    }

    [Fact]
    public void BlankNameStaysUnplayableAndWritingPreservesReservedAndTrailerBytes()
    {
        var original = new byte[384];
        original[0xF9] = 0x33;
        original[^1] = 0x71;
        var blank = new Ultima2DosSave(original);
        var startup = new Ultima2DosStartup(LoadModule(), blank);
        Enter(startup.BeginCreation(), "15151515151521F\rY");
        using var output = new MemoryStream();
        startup.SaveCharacter().Write(output);
        var bytes = output.ToArray();
        Assert.Equal(original.Length, bytes.Length);
        Assert.Equal(0x33, bytes[0xF9]);
        Assert.Equal(0x71, bytes[^1]);
        Assert.True(blank.IsEmpty);
        Assert.Throws<InvalidOperationException>(() => startup.Play());
    }

    [Fact]
    public void ExistingRecordUsesTheSavedPositionAndThePlayerMasterSelectors()
    {
        var original = new byte[256];
        "Original"u8.CopyTo(original);
        original[0x13] = 4;
        original[0x24] = 7;
        original[0x25] = 12;
        var save = new Ultima2DosSave(original);
        var start = new Ultima2DosStartup(LoadModule(), save).Play();
        Assert.Same(save, start.Character);
        Assert.Equal(new Ultima2DosMapId(Ultima2DosDisk.PlayerMaster, 4, 0), start.MapId);
        Assert.Equal((7, 12), start.Position);
        Assert.Equal(0x60, start.Map.Cell(7, 12));
    }

    [Fact]
    public void SurfaceCommandsUpdateOnlyTheLiveSessionAndSnapshotTheOriginalSave()
    {
        var original = new byte[384];
        "Original"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        original[^1] = 123;
        var module = LoadModule();
        var start = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play();
        var live = start.BeginSurface();

        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.West));
        Assert.Equal(Ultima2SurfaceResult.Passed, live.Step(Ultima2SurfaceCommand.Pass));
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal((21, 20), live.Position);
        Assert.Equal(39_952, live.FoodHundredths);
        Assert.Equal((20, 20), start.Position);
        Assert.Equal(40_000, start.Character.FoodHundredths);

        var snapshot = live.Snapshot();
        using var stream = new MemoryStream();
        snapshot.Character.Write(stream);
        Assert.Equal(123, stream.ToArray()[^1]);
        stream.Position = 0;
        var reloaded = new Ultima2DosStartup(module, Ultima2DosSave.Read(stream)).Play();
        Assert.Equal((21, 20), reloaded.Position);
        Assert.Equal(39_952, reloaded.Character.FoodHundredths);
        Assert.Equal(0x05, reloaded.Character.LastKey);
        Assert.Equal(253, reloaded.Character.TimeDoorTicks);
    }

    [Fact]
    public void SurfaceHorseCommandsExposeSaveEligibilityAndOriginalKeyBytes()
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        var module = LoadModule(0x45);
        var start = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play();
        var live = start.BeginSurface(randomSeed: 255);

        Assert.True(live.CanSave);
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.True(live.IsMounted);
        Assert.False(live.CanSave);
        Assert.Equal(0x42, live.Snapshot().Character.LastKey);
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(Ultima2SurfaceResult.Dismounted, live.Step(Ultima2SurfaceCommand.Xit));
        Assert.False(live.IsMounted);
        Assert.True(live.CanSave);
        var snapshot = live.Snapshot();
        Assert.Equal(0x58, snapshot.Character.LastKey);
        Assert.Equal(39_962, snapshot.Character.FoodHundredths);
        Assert.Equal(0x44, snapshot.Map.Cells[20 * 64 + 21]);
        Assert.Equal(8, snapshot.Map.Cells[20 * 64 + 20]);
        Assert.Equal(0x45, start.Map.Cells[20 * 64 + 20]);
    }

    [Fact]
    public void PlaneCommandsUseImportedMessagesAndPreserveTheDosLaunchKey()
    {
        var original = new byte[256];
        "Pilot"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        original[0xA9] = original[0xAB] = 1;
        var module = LoadModule(0x4C, withVehicleText: true);
        var live = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play().BeginSurface();
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2Vehicle.Plane, live.Vehicle);
        Assert.Equal("BoardPlane", live.LastDialogue);
        Assert.False(live.CanSave);
        Assert.Equal(Ultima2SurfaceResult.Launched, live.Step(Ultima2SurfaceCommand.LaunchLand));
        Assert.Null(live.PendingAutomaticSave);
        Assert.Equal("LaunchPlane", live.LastDialogue);
        Assert.True(live.IsFlying);
        Assert.Equal(Ultima2SurfaceResult.Flying, live.AdvanceFlight());
        Assert.Equal(Ultima2SurfaceResult.Flying, live.Step(Ultima2SurfaceCommand.South));
        Assert.Equal((20, 20), live.Position);
        Assert.Equal(0x4C, live.Snapshot().Character.LastKey);
        Assert.Equal(Ultima2SurfaceResult.Landed, live.Step(Ultima2SurfaceCommand.LaunchLand));
        Assert.Equal("LandPlane", live.LastDialogue);
        Assert.False(live.IsFlying);
        Assert.Equal(Ultima2SurfaceResult.Dismounted, live.Step(Ultima2SurfaceCommand.Xit));
        Assert.True(live.CanSave);
        var saved = live.Snapshot();
        Assert.Equal(0x4C, saved.Map.Cells[20 * 64 + 20]);
        Assert.Equal(1, saved.Character.ItemAmount(9));
        Assert.Equal(1, saved.Character.ItemAmount(11));
        Assert.Equal(40_000, saved.Character.FoodHundredths);
    }

    [Fact]
    public void RocketFlightLinksTheGalacticMapsAndReturnsToEarthsAftermath()
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        original[0x2C] = 5;
        original[0xA7] = 1;
        original[0xAF] = 8;
        original[0x39] = 6;
        var module = LoadModule(0x50, withSpaceRules: true);
        var live = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play().BeginSurface(255);

        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal("BoardRocket", live.LastDialogue);
        Assert.Equal(Ultima2SurfaceResult.Launched, live.Step(Ultima2SurfaceCommand.LaunchLand));
        var departure = Assert.IsType<Ultima2DosCampaignSave>(live.PendingAutomaticSave).Open(module);
        Assert.Equal((20, 20), departure.Position);
        Assert.Equal(2, departure.MapId.World);
        Assert.Equal(8, departure.Character.ItemAmount(15));
        Assert.Equal((1, 20, 20), ((int)departure.Character.ParkedRocketFlag,
            departure.Character.ParkedRocketX, departure.Character.ParkedRocketY));
        Assert.Equal(0x4C, departure.Character.LastKey);
        Assert.Equal(Ultima2SurfaceResult.Boarded, departure.BeginSurface(255).Step(Ultima2SurfaceCommand.Board));
        live.CompleteAutomaticSave();
        Assert.False(live.CanSave);
        Assert.Equal(10, live.Space!.OrbitPlanet);
        Assert.Equal(Ultima2SurfaceResult.LandingBlocked, live.Step(Ultima2SurfaceCommand.LaunchLand));
        Warp("134");
        Assert.Equal(4, live.Space!.OrbitPlanet);
        Land();
        Assert.Equal(new Ultima2DosMapId(Ultima2DosDisk.Galactic, 4, 0), live.Snapshot().MapId);
        Assert.Equal(0xF0, live.Snapshot().Map.Cell(7, 12));
        Assert.Equal(4, live.Planet);
        Assert.Equal(1, live.Snapshot().Character.ParkedRocketFlag);
        Assert.Equal((1, 8), ((int)live.Snapshot().Character.ParkedRocketX, (int)live.Snapshot().Character.ParkedRocketY));
        Assert.Equal(Ultima2SurfaceResult.Dismounted, live.Step(Ultima2SurfaceCommand.Xit));
        Assert.False(live.CanSave);
        Assert.Equal(0x50, live.Snapshot().Map.Cell(1, 8));
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.Launched, live.Step(Ultima2SurfaceCommand.LaunchLand));
        Assert.Null(live.PendingAutomaticSave);
        Warp("666");
        Land();
        Assert.Null(live.PendingAutomaticSave);
        Assert.Equal(0, live.Planet);
        Assert.Equal(4, live.World);
        Assert.Equal(new Ultima2DosMapId(Ultima2DosDisk.PlayerMaster, 4, 0), live.Snapshot().MapId);
        Assert.Equal(0x60, live.Snapshot().Map.Cell(7, 12));
        Assert.Equal(Ultima2SurfaceResult.Dismounted, live.Step(Ultima2SurfaceCommand.Xit));
        Assert.True(live.CanSave);
        var saved = live.Snapshot();
        Assert.Equal(0, saved.Character.ParkedRocketFlag);
        Assert.Equal(0, saved.Character.Planet);
        Assert.Equal(4, saved.Character.ItemAmount(15));
        Assert.Equal(40_000, saved.Character.FoodHundredths);
        Assert.Equal(0x50, saved.Map.Cell(1, 8));
        var resumed = saved.BeginSurface();
        Assert.Equal(Ultima2SurfaceResult.Boarded, resumed.Step(Ultima2SurfaceCommand.Board));

        void Warp(string digits)
        {
            Assert.Equal(Ultima2SurfaceResult.AwaitingCoordinates, live.Step(Ultima2SurfaceCommand.Hyperspace));
            Assert.Equal(Ultima2SurfaceResult.AwaitingCoordinates, live.PressSpaceKey(digits[0]));
            Assert.Equal(Ultima2SurfaceResult.AwaitingCoordinates, live.PressSpaceKey(digits[1]));
            Assert.Equal(Ultima2SurfaceResult.Warped, live.PressSpaceKey(digits[2]));
        }

        void Land()
        {
            Assert.Equal(Ultima2SurfaceResult.LandingApproach, live.Step(Ultima2SurfaceCommand.LaunchLand));
            foreach (var y in new[] { 2, 4, 6 })
            {
                Assert.Equal(Ultima2SurfaceResult.LandingApproach, live.AdvanceSpace());
                Assert.Equal((0, y), live.Position);
            }
            Assert.Equal(Ultima2SurfaceResult.Landed, live.PressSpaceKey(' '));
            Assert.Equal((1, 8), live.Position);
            Assert.Equal(Ultima2Vehicle.Rocket, live.Vehicle);
            Assert.Null(live.Space);
        }
    }

    [Fact]
    public void PlanetXSettlementExitRestoresTheParkedRocket()
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x13] = original[0x37] = 9;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        original[0x33] = 1;
        original[0x34] = 19;
        original[0x35] = 20;
        original[0xA7] = 1;
        var live = new Ultima2DosStartup(LoadModule(withSettlementActors: true, withSpaceRules: true),
            new Ultima2DosSave(original)).Play().BeginSurface(255);

        Assert.Equal(0x50, live.Snapshot().Map.Cell(19, 20));
        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Null(live.PendingAutomaticSave);
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.South));
        Assert.Equal(Ultima2SurfaceResult.Left, live.Step(Ultima2SurfaceCommand.South));
        Assert.Null(live.PendingAutomaticSave);
        Assert.Equal((20, 20), live.Position);
        Assert.Equal(0x50, live.Snapshot().Map.Cell(19, 20));
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.West));
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.LaunchLand));
        Assert.Equal("LaunchRefused", live.LastDialogue);
        Assert.Null(live.Space);
    }

    [Fact]
    public void SurfaceCombatAndEquipmentRoundTripThePlayerRecord()
    {
        var original = new byte[384];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x15] = original[0x16] = 0x99;
        original[0x1B] = original[0x1D] = 4;
        original[0x20] = 0x01;
        original[0x22] = 0x02;
        original[0x24] = original[0x25] = 20;
        original[0x2B] = 9;
        original[0x2C] = 2;
        original[0x2F] = 0x99;
        original[0x41] = original[0x49] = original[0x61] = original[0x62] = 1;
        original[^1] = 123;
        var module = LoadModule(8, withCombat: true);
        var session = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play().BeginSurface();

        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Attack));
        Assert.Equal("Attack direction", session.LastDialogue);
        Assert.Equal(Ultima2SurfaceResult.ActorKilled, session.Step(Ultima2SurfaceCommand.East));
        Assert.InRange(session.Gold, 201, 217);
        Assert.InRange(session.Experience, 101, 104);
        var killed = session.Snapshot();
        Assert.Equal(1, killed.Character.Keys);
        Assert.Equal(0x41, killed.Character.LastKey);
        Assert.Equal(8, killed.Map.Cells[20 * 64 + 21]);

        Assert.Equal(Ultima2SurfaceResult.AwaitingEquipmentInput, session.Step(Ultima2SurfaceCommand.Ready));
        Assert.Equal("Choose weapon", session.EquipmentPrompt!.Text);
        Assert.Equal(Ultima2SurfaceResult.EquipmentReady, session.PressEquipmentKey('1'));
        Assert.Equal("Weapon 1 accepted", session.LastDialogue);
        Assert.Equal(0x52, session.Snapshot().Character.LastKey);
        Assert.Equal(Ultima2SurfaceResult.AwaitingEquipmentInput, session.Step(Ultima2SurfaceCommand.Wear));
        Assert.Equal("Choose armour", session.EquipmentPrompt!.Text);
        Assert.Equal(Ultima2SurfaceResult.EquipmentReady, session.PressEquipmentKey('1'));

        using var stream = new MemoryStream();
        session.Snapshot().Character.Write(stream);
        Assert.Equal(123, stream.ToArray()[^1]);
        stream.Position = 0;
        var reloaded = new Ultima2DosStartup(module, Ultima2DosSave.Read(stream)).Play().Character;
        Assert.Equal(1, reloaded.Weapon);
        Assert.Equal(1, reloaded.Armour);
        Assert.Equal(1, reloaded.WeaponAmount(9));
        Assert.Equal(1, reloaded.ArmourAmount(2));
        Assert.Equal(1, reloaded.Keys);
        Assert.Equal(session.Gold, reloaded.Gold);
        Assert.Equal(session.Experience, reloaded.Experience);
        Assert.Equal(0x57, reloaded.LastKey);
        Assert.Equal(40_000, reloaded.FoodHundredths);
    }

    [Theory]
    [InlineData(0x17, Ultima2EarthArea.Village)]
    [InlineData(0x1A, Ultima2EarthArea.Town)]
    [InlineData(0x21, Ultima2EarthArea.Castle)]
    public void EnterLoadsTheSettlementAndLeavingRestoresTheLiveSurface(byte tile, Ultima2EarthArea area)
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        original[0x39] = 5;
        var module = LoadModule(tile);
        var start = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play();
        start.Map.Cells[25 * 64 + 25] = 16;
        var session = start.BeginSurface(randomSeed: 255);

        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal((31, 62), session.Position);
        Assert.Equal(area, session.Area);
        var entrySave = Assert.IsType<Ultima2DosCampaignSave>(session.PendingAutomaticSave).Open(module);
        Assert.Equal(start.Position, entrySave.Position);
        Assert.Equal(start.MapId, entrySave.MapId);
        Assert.Equal(0x45, entrySave.Character.LastKey);
        Assert.Equal(5, entrySave.Character.TimeDoorTicks);
        Assert.Equal(40_000, entrySave.Character.FoodHundredths);
        Assert.Equal(16, entrySave.Map.Cell(25, 25));
        session.CompleteAutomaticSave();
        var inside = session.Snapshot();
        Assert.Equal(new Ultima2DosMapId(Ultima2DosDisk.PlayerMaster, 2, (int)area), inside.MapId);
        Assert.Equal((byte)area, inside.Character.Area);
        Assert.Equal(0x45, inside.Character.LastKey);
        Assert.Equal(5, inside.Character.TimeDoorTicks);
        Assert.Equal(40_000, inside.Character.FoodHundredths);
        Assert.Equal(8, inside.Map.Cell(31, 63));
        Assert.Equal(Ultima2SurfaceResult.Blocked, session.Step(Ultima2SurfaceCommand.Enter));

        Assert.Equal(Ultima2SurfaceResult.Moved, session.Step(Ultima2SurfaceCommand.South));
        Assert.Equal(Ultima2SurfaceResult.Left, session.Step(Ultima2SurfaceCommand.South));
        var exitSave = Assert.IsType<Ultima2DosCampaignSave>(session.PendingAutomaticSave).Open(module);
        Assert.Equal(start.Position, exitSave.Position);
        Assert.Equal(39_981, exitSave.Character.FoodHundredths);
        Assert.Equal(5, exitSave.Character.TimeDoorTicks);
        Assert.Equal(0x19, exitSave.Character.LastKey);
        Assert.Equal(entrySave.Map.Cells, exitSave.Map.Cells);
        Assert.Equal(entrySave.Actors, exitSave.Actors);
        var outside = session.Snapshot();
        Assert.Equal(start.MapId, outside.MapId);
        Assert.Equal((20, 20), outside.Position);
        Assert.Equal(39_981, outside.Character.FoodHundredths);
        Assert.Equal(4, outside.Character.TimeDoorTicks);
        Assert.Equal(16, outside.Map.Cell(25, 25));
        Assert.Equal(tile, outside.Map.Cell(20, 20));
        Assert.Equal(0, outside.Character.Area);
        Assert.Equal(0x19, outside.Character.LastKey);
        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal((31, 62), session.Position);
    }

    [Fact]
    public void TransactUsesTheCurrentSettlementsImportedDialogue()
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        var module = LoadModule(0x17, withDialogue: true);
        var start = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play();
        var session = start.BeginSurface(randomSeed: 255);

        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(Ultima2SurfaceResult.Dialogue, session.Step(Ultima2SurfaceCommand.North));
        Assert.Equal("Hi\r\nThere", session.LastDialogue);
        Assert.Equal((31, 62), session.Position);
        Assert.Equal(40_000, session.FoodHundredths);
        Assert.Equal(0x54, session.Snapshot().Character.LastKey);

        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Transact));
        Assert.Null(session.LastDialogue);
        Assert.Equal(Ultima2SurfaceResult.Dialogue, session.Step(Ultima2SurfaceCommand.South));
        Assert.Equal("", session.LastDialogue);

        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(Ultima2SurfaceResult.NoResponse, session.Step(Ultima2SurfaceCommand.East));
        Assert.Null(session.LastDialogue);
    }

    [Theory]
    [InlineData(0x04, 0x00, 0x49, 400, 49, "Hello Traveller.\rTribute. Short of funds.")]
    [InlineData(0x49, 0x99, 0x50, 5299, 0, "Hello Traveller.\rTribute. Award 0300")]
    [InlineData(0x50, 0x00, 0x50, 5200, 0, "Hello Traveller.\rTribute. Award 0200")]
    [InlineData(0x75, 0x00, 0x50, 7600, 0, "Hello Traveller.\rTribute. Award 0100")]
    [InlineData(0x99, 0x00, 0x50, 9900, 0, "Hello Traveller.\rTribute. Award 0000")]
    public void BuiltInTransactUsesModuleTextAndTributeUpdatesTheSnapshot(byte hpHigh, byte hpLow, byte goldLow,
        int hitPoints, int gold, string reply)
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x1B] = hpHigh;
        original[0x1C] = hpLow;
        original[0x1D] = 4;
        original[0x23] = goldLow;
        original[0x24] = original[0x25] = 20;
        var session = new Ultima2DosStartup(LoadModule(0x20, withSettlementActors: true), new Ultima2DosSave(original))
            .Play().BeginSurface(randomSeed: 255);

        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal("Choose a direction.", session.LastDialogue);
        Assert.Equal(Ultima2SurfaceResult.NoResponse, session.Step(Ultima2SurfaceCommand.East));
        Assert.Equal("No reply.", session.LastDialogue);
        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(Ultima2SurfaceResult.Dialogue, session.Step(Ultima2SurfaceCommand.East));
        Assert.Equal("A fixed reply.", session.LastDialogue);
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(Ultima2SurfaceResult.Dialogue, session.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(reply, session.LastDialogue);
        Assert.Equal(40_000, session.FoodHundredths);
        var save = session.Snapshot().Character;
        Assert.Equal((hitPoints, gold, 0x54), (save.HitPoints, save.Gold, (int)save.LastKey));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(Ultima2SurfaceResult.NoResponse, session.Step(Ultima2SurfaceCommand.West));
        Assert.Equal("No reply.", session.LastDialogue);
    }

    [Theory]
    [InlineData(0, Ultima2DosDisk.PlayerMaster, 0)]
    [InlineData(9, Ultima2DosDisk.Galactic, 1)]
    public void CastleBankReplySetsTheRingFlagOnPlanetX(byte planet, Ultima2DosDisk disk, byte ringFlag)
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x13] = planet == 0 ? (byte)2 : planet;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        original[0x37] = planet;
        original[0x38] = 2;
        original[0x39] = 1;
        original[0x3A] = 8;
        var session = new Ultima2DosStartup(LoadModule(0x20, withSettlementActors: true), new Ultima2DosSave(original))
            .Play().BeginSurface(randomSeed: 255);

        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(disk, session.Snapshot().MapId.Disk);
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(Ultima2SurfaceResult.Dialogue, session.Step(Ultima2SurfaceCommand.South));
        Assert.Equal("A bank reply.", session.LastDialogue);
        Assert.Equal(ringFlag, session.Snapshot().Character.RingQuestFlag);
        Assert.Equal(Ultima2SurfaceResult.Moved, session.Step(Ultima2SurfaceCommand.South));
        Assert.Equal(Ultima2SurfaceResult.Left, session.Step(Ultima2SurfaceCommand.South));
        var save = session.Snapshot().Character;
        Assert.Equal(ringFlag, save.RingQuestFlag);
        if (planet == 9)
            Assert.Equal((2, 1, 8), ((int)save.TimeDoorLocation, (int)save.TimeDoorTicks, (int)save.TimeDoorGround));
    }

    [Theory]
    [InlineData(0, Ultima2SurfaceResult.NoKeys, 0, 0xA0)]
    [InlineData(2, Ultima2SurfaceResult.Unlocked, 1, 0x08)]
    public void UnlockChangesTheDoorAndKeyCountOnlyWhenAKeyFits(byte keys, Ultima2SurfaceResult result,
        int keysLeft, byte groundAfter)
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        original[0x2F] = keys;
        var session = new Ultima2DosStartup(LoadModule(0x20, withSettlementActors: true), new Ultima2DosSave(original))
            .Play().BeginSurface(randomSeed: 255);

        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Unlock));
        Assert.Equal(Ultima2SurfaceResult.NoDoor, session.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(keys, session.Snapshot().Character.Keys);
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Unlock));
        Assert.Equal(result, session.Step(Ultima2SurfaceCommand.West));

        var snapshot = session.Snapshot();
        Assert.Equal((keysLeft, 0x55, 40_000), (snapshot.Character.Keys, (int)snapshot.Character.LastKey, session.FoodHundredths));
        Assert.Equal(groundAfter, snapshot.Map.Cell(30, 62));
    }

    [Theory]
    [InlineData(0x20, 'n', Ultima2MerchantOutcome.Declined, 220, 99)]
    [InlineData(0x19, 'y', Ultima2MerchantOutcome.InsufficientGold, 219, 99)]
    [InlineData(0x20, 'y', Ultima2MerchantOutcome.Purchased, 0, 0)]
    public void WeaponCounterUpdatesTheOriginalSaveAtTheEndOfTheTurn(byte goldLow, char answer,
        Ultima2MerchantOutcome outcome, int gold, int weaponAmount)
    {
        var original = new byte[384];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x1B] = original[0x1D] = 4;
        original[0x22] = 2;
        original[0x23] = goldLow;
        original[0x24] = original[0x25] = 20;
        original[0x2B] = 2;
        original[0x41] = 0x99;
        original[0x42] = 1;
        original[383] = 0xFA;
        var module = LoadModule(0x18, withWeaponCounter: true);
        var session = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play().BeginSurface();

        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        for (var step = 0; step < 31; step++)
            Assert.Equal(Ultima2SurfaceResult.Moved, session.Step(Ultima2SurfaceCommand.North));
        var food = session.FoodHundredths;
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(Ultima2SurfaceResult.AwaitingMerchantInput, session.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(new Ultima2MerchantPrompt(Ultima2Merchant.Weapons, Ultima2MerchantInput.Choice, null, null, null),
            session.MerchantPrompt);
        Assert.Equal(Ultima2SurfaceResult.AwaitingMerchantInput, session.PressMerchantKey('!'));
        Assert.Equal(Ultima2SurfaceResult.AwaitingMerchantInput, session.PressMerchantKey('1'));
        Assert.Equal(new Ultima2MerchantPrompt(Ultima2Merchant.Weapons, Ultima2MerchantInput.Confirmation, 1, 220, null),
            session.MerchantPrompt);
        Assert.Equal(Ultima2SurfaceResult.AwaitingMerchantInput, session.Step(Ultima2SurfaceCommand.South));
        Assert.Equal(Ultima2SurfaceResult.MerchantResolved, session.PressMerchantKey(answer));
        Assert.Equal(outcome, session.LastMerchantOutcome);
        Assert.Null(session.MerchantPrompt);
        Assert.Equal((31, 31), session.Position);
        Assert.Equal(food, session.FoodHundredths);
        Assert.Equal(gold, session.Gold);

        var save = session.Snapshot().Character;
        Assert.Equal(gold, save.Gold);
        Assert.Equal(weaponAmount, save.WeaponAmount(1));
        Assert.Equal(1, save.WeaponAmount(2));
        Assert.Equal(2, save.Weapon);
        Assert.Equal(0x54, save.LastKey);
        using var bytes = new MemoryStream();
        save.Write(bytes);
        Assert.Equal(0xFA, bytes.ToArray()[383]);
    }

    [Fact]
    public void GetClearsThePileAndPersistsNewWeaponStock()
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 2;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        var session = new Ultima2DosStartup(LoadModule(0x58, withExchanges: true), new Ultima2DosSave(original))
            .Play().BeginSurface(randomSeed: 0);

        Assert.Equal(Ultima2SurfaceResult.GotWeapon, session.Step(Ultima2SurfaceCommand.Get));
        Assert.Equal("Get weapon pile", session.LastDialogue);
        var snapshot = session.Snapshot();
        Assert.Equal(8, snapshot.Map.Cell(20, 20));
        Assert.Equal(1, Enumerable.Range(1, 9).Sum(snapshot.Character.WeaponAmount));
        Assert.Equal(0x47, snapshot.Character.LastKey);
        Assert.Equal(40_000, session.FoodHundredths);
        Assert.Equal(Ultima2SurfaceResult.NothingToGet, session.Step(Ultima2SurfaceCommand.Get));
    }

    [Theory]
    [InlineData(0, 5, Ultima2SurfaceResult.OfferRingNotEarned, 3, 0)]
    [InlineData(1, 5, Ultima2SurfaceResult.OfferRewarded, 1, 0)]
    [InlineData(1, 4, Ultima2SurfaceResult.OfferAccepted, 3, 100)]
    [InlineData(1, 6, Ultima2SurfaceResult.OfferInsufficientGold, 3, 500)]
    public void OfferPreservesTheRingQuestFlagAndDebitsGoldBeforeReward(byte flag, int digit,
        Ultima2SurfaceResult expected, int ring, int gold)
    {
        var original = new byte[384];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 3;
        original[0x1B] = original[0x1D] = 4;
        original[0x22] = 5;
        original[0x24] = original[0x25] = 20;
        original[0x36] = flag;
        original[0xA0] = 3;
        original[383] = 0xFA;
        var session = new Ultima2DosStartup(LoadModule(0x18, withExchanges: true), new Ultima2DosSave(original))
            .Play().BeginSurface(randomSeed: 255);

        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Offer));
        Assert.Equal("Offer direction", session.LastDialogue);
        Assert.Equal(Ultima2SurfaceResult.AwaitingOfferInput, session.Step(Ultima2SurfaceCommand.East));
        Assert.Equal("Offer amount", session.OfferPrompt!.Text);
        Assert.Equal(Ultima2SurfaceResult.AwaitingOfferInput, session.PressOfferKey('!'));
        Assert.Equal(Ultima2SurfaceResult.AwaitingOfferInput, session.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(500, session.Gold);
        Assert.Equal(expected, session.PressOfferKey((char)('0' + digit)));
        Assert.Null(session.OfferPrompt);
        Assert.Equal((31, 62), session.Position);
        Assert.Equal(40_000, session.FoodHundredths);
        var save = session.Snapshot().Character;
        Assert.Equal((ring, gold, (int)flag, 0x4F), (save.ItemAmount(0), save.Gold, (int)save.RingQuestFlag, (int)save.LastKey));
        using var stream = new MemoryStream();
        save.Write(stream);
        Assert.Equal(0xFA, stream.ToArray()[383]);
    }

    [Fact]
    public void AttributeExchangeAffectsEquipmentAndSurvivesReturningToTheSurface()
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x13] = 3;
        original[0x15] = 0x11;
        original[0x1B] = original[0x1D] = 4;
        original[0x22] = 5;
        original[0x24] = original[0x25] = 20;
        original[0x66] = 1;
        var module = LoadModule(0x18, withExchanges: true, exchangeSelector: 132);
        var session = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play()
            .BeginSurface(randomSeed: 127);

        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingEquipmentInput, session.Step(Ultima2SurfaceCommand.Wear));
        Assert.Equal(Ultima2SurfaceResult.InsufficientAttribute, session.PressEquipmentKey('6'));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Offer));
        Assert.Equal(Ultima2SurfaceResult.AwaitingOfferInput, session.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(Ultima2SurfaceResult.OfferRewarded, session.PressOfferKey('5'));
        Assert.Equal(31, session.Snapshot().Character.Strength);
        Assert.Equal(Ultima2SurfaceResult.AwaitingEquipmentInput, session.Step(Ultima2SurfaceCommand.Wear));
        Assert.Equal(Ultima2SurfaceResult.EquipmentReady, session.PressEquipmentKey('6'));
        Assert.Equal(Ultima2SurfaceResult.Moved, session.Step(Ultima2SurfaceCommand.South));
        Assert.Equal(Ultima2SurfaceResult.Left, session.Step(Ultima2SurfaceCommand.South));
        Assert.True(session.CanSave);
        var save = session.Snapshot().Character;
        using var stream = new MemoryStream();
        save.Write(stream);
        stream.Position = 0;
        var reloaded = new Ultima2DosStartup(module, Ultima2DosSave.Read(stream)).Play().BeginSurface();
        Assert.Equal(31, reloaded.Snapshot().Character.Strength);
        Assert.Equal(6, reloaded.Armour);
        Assert.Equal(0, reloaded.Gold);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void StealUsesImportedRepliesAndPersistsWeaponStock(bool withStealText, bool legacyStealText)
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x11] = 3;
        original[0x13] = 2;
        original[0x16] = 0x99;
        original[0x1B] = original[0x1D] = 4;
        original[0x22] = 4;
        original[0x24] = original[0x25] = 20;
        original[0x2B] = 2;
        original[0x42] = 1;
        var module = LoadModule(0x18, withWeaponCounter: true, withStealText: withStealText,
            legacyStealText: legacyStealText);
        if (withStealText)
            Assert.Equal("Food taken", module.StealText()!["Food"]);
        var session = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play()
            .BeginSurface(randomSeed: 0);

        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        for (var step = 0; step < 31; step++)
            Assert.Equal(Ultima2SurfaceResult.Moved, session.Step(Ultima2SurfaceCommand.North));
        var food = session.FoodHundredths;
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Steal));
        Assert.Equal(withStealText ? "Choose theft direction" : null, session.LastDialogue);
        Assert.Equal(Ultima2SurfaceResult.StoleWeapon, session.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(withStealText ? "Weapon taken" : null, session.LastDialogue);
        Assert.Equal(food, session.FoodHundredths);
        var save = session.Snapshot().Character;
        Assert.Equal(1, save.WeaponAmount(4));
        Assert.Equal(2, save.Weapon);
        Assert.Equal(400, save.Gold);
        Assert.Equal(0x53, save.LastKey);

        for (var step = 0; step < 32; step++)
            Assert.Equal(Ultima2SurfaceResult.Moved, session.Step(Ultima2SurfaceCommand.South));
        Assert.Equal(Ultima2SurfaceResult.Left, session.Step(Ultima2SurfaceCommand.South));
        Assert.True(session.CanSave);
        using var stream = new MemoryStream();
        session.Snapshot().Character.Write(stream);
        stream.Position = 0;
        var reloaded = new Ultima2DosStartup(module, Ultima2DosSave.Read(stream)).Play().BeginSurface();
        Assert.Equal(1, reloaded.Snapshot().Character.WeaponAmount(4));
        Assert.Equal(2, reloaded.Weapon);
    }

    [Fact]
    public void VictoryFramesExposeImportedTextAndTheEarthFlyover()
    {
        var original = new byte[256];
        "Traveller"u8.CopyTo(original);
        original[0x12] = 3;
        original[0x13] = 2;
        original[0x15] = original[0x16] = 0x35;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        original[0x2B] = 4;
        var session = new Ultima2DosStartup(LoadModule(0x20, withEnding: true), new Ultima2DosSave(original))
            .Play().BeginSurface();

        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, session.Step(Ultima2SurfaceCommand.Attack));
        Assert.Equal(Ultima2SurfaceResult.Victorious, session.Step(Ultima2SurfaceCommand.East));
        Assert.Equal("Death", session.Ending!.Message);
        var frame = session.AdvanceEnding();
        Assert.Equal(0x7E, frame.DisplayCodes![109]);
        for (var batch = 1; batch < 64; batch++)
            session.AdvanceEnding();
        Assert.Equal("Strange force", session.AdvanceEnding().Message);
        frame = session.AdvanceEnding();
        Assert.Equal("Completion", frame.Message);
        Assert.Equal((0, 1), frame.Center);
        Assert.Equal(0x3A, frame.DisplayCodes![0]);
        Assert.False(session.CanSave);
        Assert.True(session.IsVictorious);
    }

    [Theory]
    // The matched male Human Fighter: 35 by the DOS program, 30 by the Sierra manual, Intelligence 20 in both.
    [InlineData("11M", false, 35, 15, 15, 15, 15, 20)]
    [InlineData("11M", true, 30, 15, 15, 15, 15, 20)]
    [InlineData("11F", false, 30, 15, 15, 25, 15, 20)]
    [InlineData("11F", true, 25, 15, 15, 25, 15, 20)]
    // Only a Fighter's own bonus differs.
    [InlineData("32M", false, 25, 15, 15, 15, 25, 15)]
    [InlineData("32M", true, 25, 15, 15, 15, 25, 15)]
    [InlineData("43M", true, 20, 15, 15, 15, 20, 25)]
    [InlineData("24F", true, 15, 30, 15, 25, 15, 15)]
    public void TheManualStrengthOptionChangesOnlyTheFightersBonus(string choices, bool manual, int strength,
        int agility, int stamina, int charisma, int wisdom, int intelligence)
    {
        var startup = new Ultima2DosStartup(LoadModule());
        var creation = startup.BeginCreation(new Ultima2Options { ManualStrengthBonuses = manual });
        Enter(creation, "151515151515" + choices + "HERO\rN");
        // Starting over keeps the option.
        Enter(creation, "151515151515" + choices + "HERO\rY");
        var save = startup.SaveCharacter();
        Assert.Equal((strength, agility, stamina, charisma, wisdom, intelligence),
            (save.Strength, save.Agility, save.Stamina, save.Charisma, save.Wisdom, save.Intelligence));
    }

    [Fact]
    public void TheManualStrengthOptionIsOffByDefault() =>
        Assert.False(new Ultima2DosStartup(LoadModule()).BeginCreation().Options.ManualStrengthBonuses);

    [Fact]
    public void AModuleWithoutAHitMarkHasNone()
    {
        var module = LoadModule();
        Assert.False(module.HasHitMark);
        Assert.Null(module.HitMark());
    }

    [Fact]
    public void AHitMarkIsSixteenRowsOfSixteenPaletteValues()
    {
        var mark = Enumerable.Range(0, 256).Select(index => (byte)(index & 3)).ToArray();
        Assert.Equal(mark, LoadModule(hitMark: mark).HitMark());
        Assert.Throws<InvalidDataException>(() => LoadModule(hitMark: mark[1..]).HitMark());
        mark[7] = 4;
        Assert.Throws<InvalidDataException>(() => LoadModule(hitMark: mark).HitMark());
    }

    private static void Enter(Ultima2CharacterCreation creation, string keys)
    {
        foreach (var key in keys)
            creation.Press(key);
    }

    [Fact]
    public void InteriorSessionUsesModuleFloorsAndRestoresExteriorSave()
    {
        var original = new byte[256];
        original[0] = (byte)'A';
        original[0x11] = 1;
        original[0x13] = 2;
        original[0x1B] = original[0x1D] = 4;
        original[0x24] = original[0x25] = 20;
        original[0x2E] = 1;
        var module = LoadModule(0x24, withInteriors: true);
        var session = new Ultima2DosStartup(module, new Ultima2DosSave(original)).Play().BeginSurface(255);
        Assert.Equal(Ultima2SurfaceResult.Entered, session.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2EarthArea.Dungeon, session.Area);
        var entry = Assert.IsType<Ultima2DosCampaignSave>(session.PendingAutomaticSave).Open(module);
        Assert.Equal((20, 20), entry.Position);
        Assert.Equal(40_000, entry.Character.FoodHundredths);
        Assert.Equal(1, entry.Character.Torches);
        session.CompleteAutomaticSave();
        Assert.False(session.CanSave);
        var inside = session.Snapshot();
        Assert.Equal(new Ultima2DosMapId(Ultima2DosDisk.PlayerMaster, 2, 5), inside.MapId);
        Assert.Equal((16, 16, 16), (inside.Map.Width, inside.Map.Height, inside.Map.Floors));
        Assert.Equal(0x10, inside.Map.Cell(5, 5));
        Assert.Equal(Ultima2SurfaceResult.TorchLit, session.Step(Ultima2SurfaceCommand.Ignite));
        Assert.Equal(Ultima2SurfaceResult.AwaitingEquipmentInput, session.Step(Ultima2SurfaceCommand.Magic));
        Assert.Equal(Ultima2SurfaceResult.SpellReady, session.PressEquipmentKey('3'));
        Assert.Equal(Ultima2SurfaceResult.Left, session.Step(Ultima2SurfaceCommand.Climb));
        var exit = Assert.IsType<Ultima2DosCampaignSave>(session.PendingAutomaticSave).Open(module);
        Assert.Equal(entry.Map.Cells, exit.Map.Cells);
        Assert.Equal(0, exit.Character.Torches);
        Assert.Equal(3, exit.Character.Spell);
        Assert.Equal(0x4B, exit.Character.LastKey);
        Assert.True(session.CanSave);
        Assert.Equal((20, 20), session.Position);
        var outside = session.Snapshot();
        Assert.Equal((byte)3, outside.Character.Spell);
        Assert.Equal(0, outside.Character.Torches);
        Assert.Equal((byte)0, outside.Character.Area);
    }

    private Ultima2DosModule LoadModule(byte startTile = 0x64, bool withDialogue = false, bool withWeaponCounter = false,
        bool withSettlementActors = false, bool withCombat = false, bool withExchanges = false, byte exchangeSelector = 130,
        bool withStealText = false, bool withEnding = false, bool withVehicleText = false, bool withSpaceRules = false,
        bool withInteriors = false, bool legacyStealText = false, byte[]? hitMark = null)
    {
        directory.CreateSubdirectory("data");
        directory.CreateSubdirectory(Ultima2DosModule.PackDirectory);
        var resources = new List<object>();
        Add(Ultima2DosModule.PlayerKey, "player", new byte[256]);
        Add(Ultima2DosModule.TimeDoorsKey, "time-doors",
            Enumerable.Range(0, 5).Select(_ => new Ultima2DosTimeDoor[] { new(0, 0), new(1, 0), new(2, 0), new(3, 0) }).ToArray());
        AddMap(new(Ultima2DosDisk.PlayerMaster, 2, 0), "start", 20, 20, startTile);
        if (withInteriors)
        {
            var id = new Ultima2DosMapId(Ultima2DosDisk.PlayerMaster, 2, 5);
            var cells = Enumerable.Repeat((byte)0x80, 4096).ToArray();
            cells[5 * 16 + 5] = 0x10;
            Add(id.Key("map"), "dungeon", new Ultima2DosMap(16, 16, 16, cells));
            Add(id.Key("actor-table"), "dungeon-actors",
                Enumerable.Repeat(new Ultima2DosActor(0, 0, 0, 0, 0, 0, 0, 0), 32).ToArray());
            Add(Ultima2DosModule.InteriorTextKey, "interior-text", new Ultima2DosInteriorText(
                Enum.GetValues<Ultima2InteriorMessage>().ToDictionary(message => message.ToString(), _ => ""),
                Enumerable.Range(0, 10).Select(id => $"Spell {id}").ToArray()));
        }
        foreach (var area in new[] { Ultima2EarthArea.Village, Ultima2EarthArea.Town, Ultima2EarthArea.Castle })
            AddMap(new(Ultima2DosDisk.PlayerMaster, 2, (int)area), $"settlement-{(int)area}", 30, 63, 8);
        AddMap(new(Ultima2DosDisk.PlayerMaster, 4, 0), "earth", 7, 12, 0x60);
        AddMap(new(Ultima2DosDisk.Galactic, 4, 0), "galactic", 7, 12, 0xF0);
        if (withSettlementActors)
        {
            AddMap(new(Ultima2DosDisk.Galactic, 9, 0), "planet-x", 20, 20, 0x20);
            AddMap(new(Ultima2DosDisk.Galactic, 9, 3), "planet-x-castle", 30, 63, 8);
            var lines = Enum.GetValues<Ultima2SettlementMessage>().ToDictionary(message => message.ToString(),
                _ => "A fixed reply.");
            lines["NoResponse"] = "No reply.";
            lines["TransactPrompt"] = "Choose a direction.";
            lines["TributeGreeting"] = "Hello ";
            lines["TributeRequest"] = ".\rTribute.";
            lines["TributeAward"] = " Award ";
            Add(Ultima2DosModule.SettlementTextKey, "settlement-text", lines);
            var merchantLines = Enum.GetValues<Ultima2MerchantMessage>().ToDictionary(message => message.ToString(),
                _ => "");
            merchantLines["InsufficientGold"] = " Short of funds.";
            Add(Ultima2DosModule.MerchantTextKey, "merchant-text", new Ultima2DosMerchantText(merchantLines,
                BlankLines(10), BlankLines(10), BlankLines(8), BlankLines(6), BlankLines(9)));
        }
        if (withCombat)
        {
            var lines = Enum.GetValues<Ultima2CombatMessage>().ToDictionary(message => message.ToString(), _ => "");
            lines["AttackPrompt"] = "Attack direction";
            lines["ReadyMenu"] = "Choose weapon";
            lines["WearMenu"] = "Choose armour";
            lines["WeaponReady"] = lines["ArmourReady"] = " accepted";
            Add(Ultima2DosModule.CombatTextKey, "combat-text", new Ultima2DosCombatText(lines,
                Enumerable.Range(0, 10).Select(id => $"Weapon {id}").ToArray(),
                Enumerable.Range(0, 7).Select(id => $"Armour {id}").ToArray()));
        }
        if (withExchanges)
        {
            AddMap(new(Ultima2DosDisk.PlayerMaster, 3, 0), "exchange-surface", 20, 20, startTile);
            AddMap(new(Ultima2DosDisk.PlayerMaster, 3, 2), "exchange-town", 31, 62, 8);
            var lines = Enum.GetValues<Ultima2ExchangeMessage>().ToDictionary(message => message.ToString(),
                message => message.ToString());
            lines["Get"] = "Get";
            lines["WeaponPile"] = " weapon pile";
            lines["Direction"] = "Offer direction";
            lines["Amount"] = "Offer amount";
            Add(Ultima2DosModule.ExchangeTextKey, "exchange-text", lines);
        }
        if (withStealText)
        {
            var lines = Enum.GetValues<Ultima2StealMessage>().ToDictionary(message => message.ToString(),
                message => message.ToString());
            lines["Direction"] = "Choose theft direction";
            lines["Weapon"] = "Weapon taken";
            lines["Food"] = "Food taken";
            if (legacyStealText)
                lines = lines.ToDictionary(pair => pair.Key == "Food" ? "Key" : pair.Key, pair => pair.Value);
            Add(Ultima2DosModule.StealTextKey, "steal-text", lines);
        }
        if (withEnding)
        {
            AddMap(new(Ultima2DosDisk.PlayerMaster, 3, 0), "ending-world", 55, 60, 0x74);
            Add(Ultima2DosModule.EndingTextKey, "ending-text", new Dictionary<string, string>
            {
                ["Death"] = "Death",
                ["StrangeForce"] = "Strange force",
                ["Completion"] = "Completion"
            });
        }
        if (withVehicleText)
        {
            var lines = Enum.GetValues<Ultima2VehicleMessage>().ToDictionary(message => message.ToString(),
                message => message.ToString());
            Add(Ultima2DosModule.VehicleTextKey, "vehicle-text", lines);
        }
        if (withSpaceRules)
        {
            var lines = Enum.GetValues<Ultima2SpaceMessage>().ToDictionary(message => message.ToString(), message => message.ToString());
            var coordinates = Enumerable.Range(0, 10).Select(id => new Ultima2SpaceCoordinates(id, 0, id)).ToArray();
            coordinates[0] = new(6, 6, 6);
            coordinates[4] = new(1, 3, 4);
            coordinates[9] = new(9, 9, 9);
            Add(Ultima2DosModule.SpaceRulesKey, "space-rules", new Ultima2SpaceRules(coordinates, lines,
                Enumerable.Range(0, 10).Select(id => $"Planet {id}").ToArray()));
        }
        Write("module.json", new
        {
            formatVersion = 1, game = "ultima2", rulesProfile = Ultima2DosModule.Profile, resources,
            presentationPacks = new[] { new { id = Ultima2DosModule.PackId, path = Ultima2DosModule.PackPath } }
        });
        Write(Ultima2DosModule.PackPath, new
        {
            resources = hitMark is null ? Array.Empty<object>() :
                [new { key = Ultima2DosModule.HitMarkKey, path = Ultima2DosModule.HitMarkPath }]
        });
        if (hitMark is not null)
            Write(Ultima2DosModule.HitMarkPath, hitMark);
        return Ultima2DosModule.Load(directory.FullName);

        static string[] BlankLines(int count) => Enumerable.Repeat("", count).ToArray();

        void AddMap(Ultima2DosMapId map, string name, int x, int y, byte tile)
        {
            var cells = new byte[64 * 64];
            cells[y * 64 + x] = tile;
            cells[y * 64 + x + 1] = 8;
            if (withSpaceRules && map.World == 4 && map.Area == 0)
                cells[8 * 64 + 1] = 8;
            if (withSettlementActors && map.Area == (int)Ultima2EarthArea.Castle)
            {
                cells[62 * 64 + 30] = 0xA0;
                cells[62 * 64 + 31] = 8;
            }
            if (withWeaponCounter && map.Area == (int)Ultima2EarthArea.Town)
            {
                Array.Fill(cells, (byte)8);
                cells[30 * 64 + 31] = 0x7C;
                cells[29 * 64 + 31] = 0x68;
            }
            if (withCombat && name == "start")
                cells[20 * 64 + 21] = 0x60;
            if (withExchanges && name == "exchange-town")
            {
                Array.Fill(cells, (byte)8);
                cells[62 * 64 + 32] = 0x60;
            }
            if (withEnding && map.Area == (int)Ultima2EarthArea.Castle)
                cells[62 * 64 + 32] = 0x40;
            Add(map.Key("map"), name, new Ultima2DosMap(64, 64, 1, cells));
            var actors = Enumerable.Repeat(new Ultima2DosActor(0, 0, 0, 0, 0, 0, 0, 0), 32).ToArray();
            if (!withWeaponCounter || map.Area != (int)Ultima2EarthArea.Town)
                actors[31] = new(1, 2, 31, 4, 5, 6, 7, 8);
            if (withCombat && name == "start")
                actors[31] = new(21, 20, 1, 0x60, 8, 0, 0, 0);
            if (withEnding && map.Area == (int)Ultima2EarthArea.Castle)
                actors[31] = new(32, 62, 20, 0x40, 8, 0x84, 0, 0);
            if (withExchanges && name == "exchange-town")
            {
                actors[31] = new(0, 0, 0, 0, 0, 0, 0, 0);
                actors[5] = new(32, 62, 10, 0x60, 8, exchangeSelector, 0, 0);
            }
            if (withDialogue && map.Area == (int)Ultima2EarthArea.Village)
            {
                actors[4] = new(31, 61, 10, 0x60, 8, 0x82, 0, 0);
                actors[5] = new(31, 61, 10, 0x60, 8, 0x81, 0, 0);
                actors[6] = new(31, 63, 10, 0x60, 8, 0x80, 0, 0);
                actors[7] = new(32, 62, 10, 0x60, 8, 0xFF, 0, 0);
                Add(map.Key("string-table"), "village-dialogue", new Ultima2DosDialogue(
                    [[0xC8, 0xE9, 0x8D, 0x8A, .. "There"u8], "Other"u8.ToArray()], []));
            }
            if (withSettlementActors && map.Area == (int)Ultima2EarthArea.Castle)
            {
                actors[4] = new(31, 61, 10, 0x6C, 8, 0, 0, 0);
                actors[5] = new(32, 62, 10, 0x60, 8, 0, 0, 0);
                actors[6] = new(31, 63, 10, 0xF4, 8, 0x81, 0, 0);
                Add(map.Key("string-table"), $"{name}-dialogue", new Ultima2DosDialogue(["A bank reply."u8.ToArray()], []));
            }
            Add(map.Key("actor-table"), $"{name}-actors", actors);
        }

        void Add<T>(string key, string name, T value)
        {
            var path = $"data/{name}.json";
            resources.Add(new { key, path });
            Write(path, value);
        }

        void Write<T>(string path, T value) =>
            File.WriteAllText(Path.Combine(directory.FullName, path), JsonSerializer.Serialize(value, JsonOptions));
    }

    public void Dispose() => directory.Delete(recursive: true);
}
