namespace OpenSosaria.Core;

/// <summary>Opening chests. See docs/re/ultima4/battle.md, "Chests".</summary>
public sealed partial class Ultima4Session
{
    // Routine 73b8
    private async Task GetChestInFight()
    {
        await Print(text["battle-get-chest"]);
        await TakeChestInFight(Active);
    }

    /// <summary>
    /// Opens the chest under the character whose turn it is (routine 7337). The spell has no member: a trap then harms nobody.
    /// </summary>
    private async Task TakeChestInFight(int member)
    {
        ref var cell = ref View[CellIndex(Battlefield.MemberX[Active], Battlefield.MemberY[Active])];
        if (cell != Ultima4Tiles.Chest)
        {
            await Decline("not-here");
            return;
        }
        cell = Ultima4Tiles.FloorBrick;
        // The chest in the dungeon that the battlefield stands for goes too.
        var place = DungeonIndex(Party.X, Party.Y);
        if (place >= 0 && Cells[place] == DungeonChest)
            Cells[place] = 0;
        await SpringAndEmptyChest(member);
    }
}
