using Microsoft.Xna.Framework;
using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Client.Ultima1Canvas;
using static OpenSosaria.Client.Ultima1PreviewText;
using static OpenSosaria.Core.Ultima1DungeonFloor;

namespace OpenSosaria.Client;

/// <summary>Draws the dungeon as the DOS program's line view when the module holds its tables.</summary>
internal sealed partial class Ultima1Game
{
    private Ultima1DosDungeonView? dosDungeonView;
    private string[] dosDungeonSeen = [];

    /// <summary>Draws the DOS line view at twice its size, or returns false when the module lacks its tables.</summary>
    private bool DrawDosDungeon(Ultima1DungeonEntry dungeon, Ultima1Session session, Rectangle box)
    {
        if (art.Dungeon is not { } lines)
            return false;
        dosDungeonView ??= new(lines);
        dosDungeonView.Compose(position => dungeon.Floor.TryGetTerrain(position, out var cell)
            ? cell : new(Wall, NoCreature, NoFixture, 0), dungeon.Position, dungeon.Facing);
        var (screen, scale) = DosScreen(box);
        view.DosScreenFrame(screen, scale);
        view.EgaPixels(dosDungeonView.Pixels, Ultima1DosDungeonView.Width, Ultima1DosDungeonView.Height, box);

        // The original prints the level and the facing in tabs cut into the frame above and below the view.
        view.DosFrameTab(screen, scale, Ultima1DosScreenFrame.LevelTabColumn,
            Ultima1DosScreenFrame.LevelRow, Ultima1DosScreenFrame.LevelText(Ui("Level"), dungeon.Depth));
        view.DosFrameTab(screen, scale, Ultima1DosScreenFrame.FacingTabColumn,
            Ultima1DosScreenFrame.FacingRow, Ultima1DosScreenFrame.FacingText(Ui(dungeon.Facing.ToString())));

        // The original prints one line per creature or container it drew, after each turn's messages.
        dosDungeonSeen = dosDungeonView.Names.Select(name => name switch
        {
            Ultima1DosDungeonView.CoffinName => Ui("Coffin"),
            Ultima1DosDungeonView.ChestName => Ui("Chest"),
            _ => session.DungeonCreatureName((short)name)
        }).ToArray();
        return true;
    }
}
