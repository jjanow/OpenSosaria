namespace OpenSosaria.Core;

/// <summary>Fields of energy, pits and bombs in corridors (overlay DUNGEON). See docs/re/ultima5/dungeons.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Traps by their cells, without the bit for a hole above.</summary>
    private const int SleepCell = 0x80, PoisonCell = 0x81, FireCell = 0x82, PitTrap = 0x61, BombTrap = 0x62;

    /// <summary>What the party's cell does to it at the end of a turn (the end of routine 8e46).</summary>
    private async Task SufferCell(byte cell)
    {
        switch (cell & ~CeilingLadder)
        {
            case SleepCell:
                PassSleepField();
                break;
            case PoisonCell:
                PassPoisonField();
                break;
            case FireCell:
                PrintText("fire-field");
                HurtAll();
                break;
            case PitTrap:
                await FallThroughPits(cell);
                break;
            case BombTrap:
                PrintText("bomb-trap");
                PrintText("kaboom");
                DungeonCell(State.Floor, State.Y, State.X) &= CeilingLadder;
                HurtAll();
                break;
        }
    }

    /// <summary>Whether a member who lives fails to dodge: a throw of 30 reaches its dexterity.</summary>
    private bool IsCaught(Ultima5Character character) => Random.Next(30, 1) >= character.Dexterity && character.Status != Ultima5Character.Dead;

    /// <summary>A field of sleep, which is gone then (routine 8b18).</summary>
    private void PassSleepField()
    {
        PrintText("sleep-field");
        for (var index = 0; index < State.PartyCount; index++)
        {
            if (!IsCaught(State.Character(index)))
                continue;
            State.Character(index).Status = Ultima5Character.Asleep;
            TurnMemberOver(index);
            Noise(3500, 50, 1);
            PartyChanged = true;
        }
        (State.IsOutdoors ? ref CellOutside : ref OwnDungeonCell) &= CeilingLadder;
    }

    /// <summary>A field of poison, which stays (routine 8bb6). It wakes whom it poisons.</summary>
    private void PassPoisonField()
    {
        PrintText("poison-field");
        for (var index = 0; index < State.PartyCount; index++)
        {
            if (!IsCaught(State.Character(index)))
                continue;
            State.Character(index).Status = Ultima5Character.Poisoned;
            Noise(3500, 50, 1);
        }
    }

    /// <summary>An electric field throws the party back to where it came from (routine 8640).</summary>
    /// <param name="step">1 if it walked ahead, -1 if it backed up.</param>
    private void TouchElectricField(int step)
    {
        ShowCorridor();
        PrintText("field-ouch");
        PrintText("electric-field");
        SetColour(White);
        TurnOver(ViewLeft, ViewTop, ViewRight, ViewBottom);
        Pause(1);
        TurnOver(ViewLeft, ViewTop, ViewRight, ViewBottom);
        Noise(20000, 500, 1);
        // At the edge of the floor this leaves the co-ordinates at 8 or FF until the step ends.
        var ahead = StepTo(Facing);
        (State.X, State.Y) = ((byte)(State.X - ahead.X * step), (byte)(State.Y - ahead.Y * step));
        HurtAll();
        ShowCorridor();
    }

    /// <summary>
    /// The party falls through trapdoors, one below the other, until it lands (routine 8c1c). Each is gone then, with a hole in the ceiling
    /// below it. A party that lands in a room fights there.
    /// </summary>
    private async Task FallThroughPits(byte cell)
    {
        const int floors = 8;
        CameBy = FromAbove;
        while ((cell & ~CeilingLadder) == PitTrap && State.Floor < floors)
        {
            PrintText("pit-trap");
            PrintText("falling");
            OwnDungeonCell &= 0xF8;
            State.Floor++;
            if (OwnDungeonCell < OddCell)
                OwnDungeonCell |= CeilingLadder;
            cell = OwnDungeonCell;
            ShowCorridor();
            PrintText("splat");
            HurtAll();
        }
        // No dungeon has such a trapdoor on its lowest floor.
        if (State.Floor == floors)
            State.Location = 0;
        if (State.IsOutdoors)
            return;
        if (IsRoom(OwnKind))
        {
            EndDungeonView();
            await EnterRoom(OwnDungeonCell);
            if (IsOver || State.IsOutdoors)
                return;
            BeginDungeonView(true);
        }
        PlaceWanderer(true);
    }
}
