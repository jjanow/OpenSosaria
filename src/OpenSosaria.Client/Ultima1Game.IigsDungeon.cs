using Microsoft.Xna.Framework;
using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Client.Ultima1Canvas;
using static OpenSosaria.Client.Ultima1PreviewText;

namespace OpenSosaria.Client;

/// <summary>Draws the dungeon with the Vitesse corridor lines and creature pictures when that pack has them.</summary>
internal sealed partial class Ultima1Game
{
    private bool DrawIigsDungeon(Ultima1DungeonEntry dungeon, long turn, Rectangle box)
    {
        if (!view.HasIigsDungeon)
            return false;
        var facing = dungeon.Facing switch
        {
            OverworldAction.North => (0, -1), OverworldAction.South => (0, 1),
            OverworldAction.West => (-1, 0), _ => (1, 0)
        };
        view.Frame(new(box.Left - 1, box.Top - 1, box.Width + 2, box.Height + 2), Panel);
        view.IigsDungeon(Read, dungeon.Position, facing, turn, box);

        // Vitesse prints the level above the map and the facing below it; the Client keeps them on one line.
        view.Text(Ui("DungeonDepth", dungeon.Depth, Ui(dungeon.Facing.ToString())), Margin, box.Top - 8, Brass);
        return true;

        Ultima1IigsDungeonCell Read(int x, int y) => dungeon.Floor.TryGetTerrain((x, y), out var cell)
            ? new(Ultima1IigsDungeon.CellCode(cell), cell.CreatureIndex)
            : new(Ultima1IigsDungeon.Wall, Ultima1DungeonFloor.NoCreature);
    }
}
