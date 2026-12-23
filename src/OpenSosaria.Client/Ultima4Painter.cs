using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Shows what the game session reports on the screen, as AVATAR.EXE does. See docs/re/ultima4/screen.md.</summary>
/// <param name="random">The driver's generator, for flags and fires.</param>
internal sealed class Ultima4Painter(Ultima4Screen screen, Ultima4DosModule module, Func<byte> random)
{
    private const int PeerLeft = 32, PeerTop = 32, PeerCells = 32, PeerSize = 4;
    private const byte OtherKind = 5, Solid = 7, DeepWater = 12;
    /// <summary>
    /// Sixteen points for each kind of cell seen from above, row by row, in the colours of the CGA. Deep water has one point,
    /// two rows lower in every second column.
    /// </summary>
    private static readonly string[] PeerPatterns =
    [
        "0000000000000000", "0100000101000001", "0101010101010101", "2020202020202020", "3333000000003333", "0000033003300000",
        "3333300330033333", "3333333333333333", "3300330000330033", "0101010001010001", "2000002020000020", "2000000000200000",
        "0030000000000000"
    ];

    private readonly byte[] peerKinds = module.GameTables()["peer-kinds"];
    private (int X, int Y)? marker;
    private int markerPhase;

    /// <summary>The cell of the view where the character stood whose turn was marked last.</summary>
    internal (int Row, int Column)? Marked { get; private set; }

    /// <summary>Shows an event at once. The shaking and the slow picture are shown step by step by the caller.</summary>
    internal void Show(Ultima4Event value)
    {
        switch (value)
        {
            case Ultima4TextEvent text:
                for (var i = 0; i < text.Text.Length; i++)
                    screen.Character(text.Row, text.Column + i, (byte)text.Text[i]);
                break;
            case Ultima4ScrollEvent: screen.Scroll(); break;
            case Ultima4ClearPartyEvent: screen.ClearParty(); break;
            case Ultima4ClearViewEvent:
                marker = null;
                screen.ClearView();
                break;
            case Ultima4AnkhEvent ankh: screen.Ankh(ankh.Eighths); break;
            case Ultima4InvertMemberEvent member: screen.InvertMember(member.Member); break;
            case Ultima4InvertViewEvent: screen.InvertView(); break;
            case Ultima4FlowTileEvent flow: screen.Flow(flow.Tile); break;
            case Ultima4ViewEvent view:
                marker = null;
                // The program does both at each of its redraws, before it draws.
                screen.Burn(random);
                screen.Flicker(random);
                screen.View(view.Tiles);
                break;
            case Ultima4PeerEvent peer: Peer(peer); break;
            case Ultima4PictureEvent picture: screen.AddPicture(Picture(picture.Name)); break;
            case Ultima4ActiveMarkEvent mark:
                screen.Mark(mark.Row, mark.Column);
                Marked = (mark.Row, mark.Column);
                break;
            case Ultima4DungeonViewEvent dungeon:
                marker = null;
                foreach (var part in dungeon.Parts)
                    Draw(part);
                break;
        }
    }

    internal byte[] Picture(string name) => screen.Picture(module, name.EndsWith(".EGA", StringComparison.OrdinalIgnoreCase) ? name : name + ".EGA");

    /// <summary>A call of the display driver by its number, with the arguments the program gives it.</summary>
    private void Draw(Ultima4DungeonPart part)
    {
        const int halfByte = 4;
        var at = part.Arguments;
        switch (part.Operation)
        {
            case 0x02: screen.TileRow((byte)at[0], at[1], at[2], at[3], at[4] != 1); break;
            case 0x04: screen.TileBlock(at[0], at[1], (byte)at[2], at[3], at[4] * halfByte); break;
            case 0x0C: screen.Point(at[0], at[1], at[2]); break;
            case 0x14: screen.ClearView(); break;
            case 0x1C: screen.AddPoint(at[0], at[1], at[2]); break;
            case 0x24: screen.Wall(at[0], at[1], at[2], at[3], at[4], at[5], at[6], at[7]); break;
            default: throw new NotSupportedException($"The dungeon view uses driver call {part.Operation:x2}, which is not drawn yet.");
        }
    }

    // Routine b9ef
    private void Peer(Ultima4PeerEvent peer)
    {
        ReadOnlySpan<int> middleFirst = [1, 2, 0, 3];
        for (var place = 0; place < peer.Cells.Length; place++)
        {
            var (row, column, cell) = (place / PeerCells, place % PeerCells, peer.Cells[place]);
            var kind = cell < peerKinds.Length ? peerKinds[cell] : OtherKind;
            var pattern = PeerPatterns[kind];
            var lower = kind == DeepWater ? column % 2 * 2 : 0;
            for (var i = 0; i < pattern.Length; i++)
            {
                // The program sets the middle of a solid cell first. That shows where a point is not set on its own, as on the Tandy.
                var point = kind == Solid && i / PeerSize is 1 or 2 ? i / PeerSize * PeerSize + middleFirst[i % PeerSize] : i;
                if (pattern[point] != '0')
                    screen.Point(PeerTop + row * PeerSize + point / PeerSize + lower, PeerLeft + column * PeerSize + point % PeerSize,
                        pattern[point] - '0');
            }
        }
        (marker, markerPhase) = (peer.Marker, 0);
    }

    /// <summary>The party's cell on the map from above blinks, a column of points at a time (c174).</summary>
    internal void Blink()
    {
        if (marker is not var (x, y))
            return;
        for (var row = 0; row < PeerSize; row++)
            screen.TogglePoint(PeerTop + y * PeerSize + row, PeerLeft + x * PeerSize + markerPhase, 3);
        markerPhase = (markerPhase + 1) % PeerSize;
    }
}
