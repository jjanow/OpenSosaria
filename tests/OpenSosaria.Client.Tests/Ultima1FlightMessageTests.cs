using System.Buffers.Binary;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// The message lines and status labels of a launch with drained shields (docs/re/ultima1/space-flight.md,
/// "Launch and the sector chart" and "Status rows").
/// </summary>
public sealed class Ultima1FlightMessageTests
{
    private static readonly Ultima1DosSpaceText Lines = new("Lift-off line", "..", "Drained line");

    [Fact]
    public void DosLaunchWithoutShieldsPrintsTheLiftOffLineAndNoDeathLine()
    {
        var client = Launch(new Ultima1SurfaceClient(Session(), _ => { }) { DosPresentation = true, DosFlightText = Lines });

        Assert.False(client.Session.IsAlive);
        Assert.Equal(["10..", "Lift-off line"], client.Messages.TakeLast(2));
        Assert.Null(client.SpaceEventLine(client.SpaceEvent));
        Assert.True(client.ShowsFlightStatusLabels);
    }

    [Fact]
    public void DosSeparatorComesFromTheModule()
    {
        var client = new Ultima1SurfaceClient(Session(), _ => { })
        {
            DosPresentation = true, DosFlightText = Lines with { CountdownSeparator = "--" }
        };

        Assert.Equal("10--9--8--", client.CountdownLine(8));
        Assert.Equal("10--9--8--7--6--5--4--3--2--1", client.CountdownLine(1));
    }

    [Fact]
    public void OlderDosModulesKeepTheClientWordingButStaySilentOnTheLaunchDeath()
    {
        var client = Launch(new Ultima1SurfaceClient(Session(), _ => { }) { DosPresentation = true });

        Assert.Equal(["10..", Ultima1PreviewText.Ui("LiftedOff")], client.Messages.TakeLast(2));
        Assert.Null(client.SpaceEventLine(client.SpaceEvent));
        Assert.True(client.ShowsFlightStatusLabels);
    }

    [Fact]
    public void VitesseKeepsItsShieldsDepletedLineAndSurfaceLabels()
    {
        var client = Launch(new Ultima1SurfaceClient(Session(), _ => { }));

        Assert.Equal(["10..", Ultima1PreviewText.Ui("LiftedOff"), Ultima1PreviewText.Ui("SpaceEventShieldsDepleted")],
            client.Messages.TakeLast(3));
        Assert.False(client.ShowsFlightStatusLabels);
    }

    [Fact]
    public void ShieldsDrainedInFlightUseTheImportedLine()
    {
        var client = new Ultima1SurfaceClient(Session(), _ => { }) { DosPresentation = true, DosFlightText = Lines };

        Assert.Equal("Drained line", client.SpaceEventLine(Ultima1SpaceEvent.ShieldsDepleted));
    }

    [Fact]
    public void FlightLabelsEndWithResurrection()
    {
        var client = Launch(new Ultima1SurfaceClient(Session(), _ => { }) { DosPresentation = true, DosFlightText = Lines });

        for (var i = 0; i < 2000 && !client.Session.IsAlive; i++)
        {
            client.Advance(1);
            if (client.Session.Resurrection?.SiteUnavailable == true)
                client.Input(' ');
        }
        client.Advance(0);

        Assert.True(client.Session.IsAlive);
        Assert.False(client.ShowsFlightStatusLabels);
    }

    // Board, then a key ends the countdown after ten; the launch check finds no shields.
    private static Ultima1SurfaceClient Launch(Ultima1SurfaceClient client)
    {
        client.Input('b');
        Assert.NotNull(client.Session.Space);
        client.Input(' ');
        Assert.Null(client.Session.Space);
        return client;
    }

    private static Ultima1Session Session()
    {
        var text = new Ultima1TextCatalogue(id => id.ToString(), (list, index) => $"{list} {index}", (_, _) => []);
        var placeholder = new Ultima1SpaceShape(1, 1, [0]);
        var space = new Ultima1SpaceRules(new (int, int)[4, 3],
            Enumerable.Repeat(new Ultima1SpaceAimBounds(-320, 320, -200, 200), 7).ToArray(),
            placeholder, placeholder, placeholder, new byte[12 * 4 * 32 * 19]);
        var rules = new Ultima1Rules([0], new ushort[15], new ushort[15], [0, 1],
            new ushort[8], [2, 1, 2, 3, 4, 3, 1, 0])
        {
            Text = text,
            Inventory = new Ultima1InventoryRules(text),
            LoadSpace = () => space
        };
        var slot = new byte[Ultima1DosSave.RecordLength];
        "Rill"u8.CopyTo(slot);
        SetWord(slot, 0x16, 120);
        SetWord(slot, 0x28, 8);
        SetWord(slot, 0x2a, 1);
        SetWord(slot, 0x34, 1);
        SetWord(slot, 0x36, 1);
        SetWord(slot, 0xb0, 1000);
        SetWord(slot, 0xb2, 0);
        SetWord(slot, 0xaa, 1);
        PutObject(slot, 0, Ultima1SurfaceFrame.Player);
        PutObject(slot, 1, Ultima1SurfaceFrame.Shuttle);
        using var stream = new MemoryStream(slot);
        return new(new(3, 3, Enumerable.Repeat((byte)1, 9).ToArray()), Ultima1DosSave.Read(stream), _ => { }, rules,
            default);
    }

    private static void PutObject(byte[] slot, int index, ushort frame)
    {
        var offset = 0xb4 + 16 * index;
        SetWord(slot, offset, frame);
        SetWord(slot, offset + 4, 1);
        SetWord(slot, offset + 6, 1);
    }

    private static void SetWord(byte[] slot, int offset, ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(slot.AsSpan(offset), value);
}
