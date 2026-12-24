using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Spells for the party and for the world around it (overlay CAST). Those of fights are in BattleSpells. See docs/re/ultima5/magic.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>What stands in a dungeon's cell: the upper half of its byte. The bit for a ladder in the ceiling stays when it changes.</summary>
    private const byte DungeonKind = 0xF0;

    /// <summary>The next cell that the party looks at in a dungeon.</summary>
    private ref byte DungeonCellAhead => ref DungeonCell(State.Floor, State.Y + Facing switch { 0 => -1, 2 => 1, _ => 0 }, State.X + Facing switch { 1 => 1, 3 => -1, _ => 0 });
    /// <summary>The party's own cell if it is of a kind, else the next.</summary>
    private ref byte DungeonCellNear(byte kind)
    {
        if ((OwnDungeonCell & DungeonKind) == kind)
            return ref OwnDungeonCell;
        return ref DungeonCellAhead;
    }

    /// <summary>A sleeping member wakes (CAST_c094).</summary>
    private async Task<MagicResult> Awaken()
    {
        var member = await ChooseSpellMember();
        if (member < 0)
            return MagicResult.Told;
        var character = State.Character(member);
        if (character.Status != Ultima5Character.Asleep)
            return MagicResult.Failed;
        character.Status = Ultima5Character.Good;
        if (State.IsInFight)
            for (var index = 0; index < Ultima5Actor.Count; index++)
                if (IsMemberAsleep(index) && Actor(index).Number == member)
                {
                    Wake(index);
                    break;
                }
        SoundSpell(1);
        PartyChanged = true;
        return MagicResult.Told;
    }

    private bool IsMemberAsleep(int index)
    {
        var actor = Actor(index);
        return actor.IsMember && actor.Is(Ultima5ActorFlags.Asleep) && !actor.Is(Ultima5ActorFlags.Gone | Ultima5ActorFlags.Foe);
    }

    /// <summary>CAST_c12e.</summary>
    private async Task<MagicResult> CurePoison()
    {
        var member = await ChooseSpellMember();
        if (member < 0)
            return MagicResult.Told;
        var character = State.Character(member);
        if (character.Status != Ultima5Character.Poisoned)
            return MagicResult.Failed;
        character.Status = Ultima5Character.Good;
        SoundSpell(1);
        PartyChanged = true;
        return MagicResult.Succeeded;
    }

    /// <summary>CAST_c17a. It sounds also when nobody was chosen.</summary>
    private async Task<MagicResult> CastHeal()
    {
        var member = await ChooseSpellMember();
        var result = member < 0 ? MagicResult.Told : Heal(member) ? MagicResult.Succeeded : MagicResult.Failed;
        if (result != MagicResult.Failed)
            SoundSpell(1);
        return result;
    }

    /// <summary>A member who lives gains 1 to 30 hit points (CAST2_e5a2).</summary>
    private bool Heal(int member)
    {
        var character = State.Character(member);
        if (character.Status == Ultima5Character.Dead)
            return false;
        character.HitPoints = (short)Math.Min(character.HitPoints + Roll30(), character.MaximumHitPoints);
        PartyChanged = true;
        return true;
    }

    /// <summary>A member who lives gets all its hit points, but not during a fight that is not won yet (CAST_c82c).</summary>
    private async Task<MagicResult> CastGreatHeal()
    {
        var member = await ChooseSpellMember();
        if (member < 0)
            return MagicResult.Told;
        var character = State.Character(member);
        if (character.Status == Ultima5Character.Dead || State.IsInFight && IsWon == 0)
            return MagicResult.Failed;
        character.HitPoints = character.MaximumHitPoints;
        SoundSpell(5);
        PartyChanged = true;
        return MagicResult.Succeeded;
    }

    /// <summary>A mirror, a plant or a piece of furniture is gone for good (CAST_c1b0).</summary>
    private async Task<MagicResult> MakeVanish()
    {
        if (await ChooseSpellCell() == 0)
            return MagicResult.Told;
        SoundSpell(1);
        ref var cell = ref State.Cell(State.StepY, State.StepX);
        if (cell is not (Plant or >= Chair and < Chair + 4 or Mirror or 0xA5 or 0xA6 or 0xA8 or 0xA9 or >= 0xAD and <= 0xAF))
            return MagicResult.Failed;
        cell = FloorTile;
        PrintText("spell-poof");
        MarkSight();
        Redraw();
        SoundLeaving();
        return MagicResult.Told;
    }

    /// <summary>
    /// A locked door opens, or a chest loses its trap (CAST_c252). In a dungeon the chest here or ahead opens, whatever its trap.
    /// </summary>
    private async Task<MagicResult> OpenByMagic()
    {
        if (State.IsInDungeon)
        {
            SoundSpell(2);
            return OpenDungeonChest();
        }
        if (await ChooseSpellCell() == 0)
            return MagicResult.Told;
        if (UnlockDoor())
        {
            SoundSpell(2);
            return MagicResult.Succeeded;
        }
        for (var index = 0; index < Ultima5Object.Count; index++)
        {
            var thing = State.Object(index);
            if (thing.Tile != ChestThing || !IsAt(thing, State.StepX, State.StepY, State.Floor))
                continue;
            thing.Quality &= unchecked((byte)~Trapped);
            SoundSpell(2);
            return MagicResult.Succeeded;
        }
        return MagicResult.Failed;
    }

    private bool UnlockDoor()
    {
        ref var cell = ref State.Cell(State.StepY, State.StepX);
        if (cell is not (LockedDoorTile or LockedWindowedDoorTile))
            return false;
        cell--;
        MarkSight();
        return true;
    }

    private MagicResult OpenDungeonChest()
    {
        ref var cell = ref DungeonCellNear(ClosedChestCell);
        if ((cell & DungeonKind) != ClosedChestCell)
            return MagicResult.Failed;
        if ((cell & 1) != 0)
            PrintText("spell-disarmed");
        cell = (byte)(cell & CeilingLadder | OpenChestCell);
        PrintText("spell-chest-opened");
        return MagicResult.Told;
    }

    /// <summary>One to three rations (CAST_c534).</summary>
    private MagicResult CreateFood()
    {
        SoundSpell(2);
        State.Food = Ultima5State.More(State.Food, Random.Next(3, 1));
        PartyChanged = true;
        return MagicResult.Succeeded;
    }

    /// <summary>A field in an empty cell ahead in a dungeon, or shot at a cell in a fight (CAST_bfcc).</summary>
    /// <param name="attack">The field, by its number as an attack.</param>
    private async Task<MagicResult> CastField(byte attack)
    {
        const byte sleep = 0, poison = 1, fire = 2, energy = 3;
        if (State.IsInFight)
            return await CastAt(attack);
        SoundSpell(attack == Ultima5Attack.EnergyField ? 4 : 3);
        var field = attack switch
        {
            Ultima5Attack.SleepField => sleep,
            Ultima5Attack.PoisonField => poison,
            Ultima5Attack.FireField => fire,
            _ => energy
        };
        return FillDungeonCell((byte)(FieldCell | field));
    }

    private MagicResult FillDungeonCell(byte content)
    {
        ref var cell = ref DungeonCellAhead;
        if ((cell & ~CeilingLadder) != 0)
            return MagicResult.Failed;
        cell |= content;
        return MagicResult.Told;
    }

    /// <summary>
    /// The party goes to the farthest meadow in a direction, as far as the map around it is loaded (CAST_c55c). Where that begins at the western or
    /// northern edge of the world the program does not stop there but goes round and round the loaded part, so that a meadow behind the party counts too.
    /// </summary>
    private async Task<MagicResult> Blink()
    {
        const int last = Ultima5State.MapSide - 1, worldSide = 0x100;
        var direction = await ChooseSpellCell();
        if (direction == 0)
            return MagicResult.Told;
        SoundSpell(3);
        int x = (byte)State.StepX, y = (byte)State.StepY;
        var (stepX, stepY) = direction switch { West => (-1, 0), East => (1, 0), North => (0, -1), _ => (0, 1) };
        if (rules.PlaysAsProgram && direction == West && State.CornerX == 0 && IsLoaded(x, y))
            x = last;
        else if (rules.PlaysAsProgram && direction == North && State.CornerY == 0 && IsLoaded(x, y))
            y = last;
        var hasMoved = false;
        for (; IsLoaded(x, y); (x, y) = (x + stepX, y + stepY))
            if (State.Cell(y, x) == Grass)
                (State.X, State.Y, SightChanged, hasMoved) = ((byte)x, (byte)y, 1, true);
        if (!hasMoved)
            return MagicResult.Failed;
        LoadBritannia();
        return MagicResult.Told;

        bool IsLoaded(int column, int row) => IsNear(column, State.CornerX) && IsNear(row, State.CornerY);
        static bool IsNear(int place, int corner) => place >= corner && place < Math.Min(corner + Ultima5State.MapSide, worldSide);
    }

    /// <summary>
    /// A field of energy is gone: the one here or ahead in a dungeon, or one beside the caster in a fight (CAST2_e99c). The Sceptre does this too. The
    /// spell also works outdoors and in places, as the manual allows, on a field beside the party.
    /// </summary>
    private async Task<MagicResult> DispelField(bool isSpell)
    {
        const int circle = 4;
        if (State.IsInDungeon || !State.IsInFight && !isSpell)
        {
            if (isSpell)
                SoundSpell(circle);
            return ClearDungeonField();
        }
        if (await ChooseSpellCell() == 0)
            return MagicResult.Told;
        if (isSpell)
            SoundSpell(circle);
        for (var index = 0; index < Ultima5Object.Count; index++)
        {
            var thing = State.Object(index);
            if (Kind(thing.Tile) != Field || !IsAt(thing, State.StepX, State.StepY, State.Floor))
                continue;
            SetObject(index, 0, 0, 0, 0, 0, 0);
            return MagicResult.Succeeded;
        }
        return MagicResult.Failed;
    }

    /// <summary>
    /// The Sceptre comes here on the map too. The program then takes other parts of the saved game for a dungeon and can change them. Here there is no field.
    /// </summary>
    private MagicResult ClearDungeonField()
    {
        if (!State.IsInDungeon)
            return MagicResult.Failed;
        ref var cell = ref DungeonCellNear(FieldCell);
        if ((cell & DungeonKind) != FieldCell)
            return MagicResult.Failed;
        cell &= CeilingLadder;
        PrintText("spell-field-gone");
        return MagicResult.Told;
    }

    /// <summary>Up or down through a dungeon's floor, but not in Doom. Above the first floor the party is outside.</summary>
    private MagicResult PassThroughFloor(int levels)
    {
        if (State.Location == Doom)
            return MagicResult.Failed;
        SoundSpell(4);
        if (ChangeLevel(1, levels) != 0)
            LeaveDungeon();
        return MagicResult.Told;
    }

    /// <summary>A door gets a magic lock, whether it was locked or not (CAST_c7c6).</summary>
    private async Task<MagicResult> LockByMagic()
    {
        if (await ChooseSpellCell() == 0)
            return MagicResult.Told;
        SoundSpell(5);
        return ChangeDoor(static door => door switch
        {
            DoorTile or LockedDoorTile => MagicDoorTile,
            WindowedDoorTile or LockedWindowedDoorTile => MagicWindowedDoorTile,
            _ => 0
        });
    }

    /// <summary>A door loses its magic lock and is only shut from now on (CAST2_e948). A skull key does the same.</summary>
    private async Task<MagicResult> UnlockByMagic() => await ChooseSpellCell() == 0 ? MagicResult.Told : ChangeDoor(static door => door switch
    {
        MagicDoorTile => DoorTile,
        MagicWindowedDoorTile => WindowedDoorTile,
        _ => 0
    });

    private MagicResult ChangeDoor(Func<byte, byte> change)
    {
        ref var cell = ref State.Cell(State.StepY, State.StepX);
        var door = change(cell);
        if (door == 0)
            return MagicResult.Failed;
        cell = door;
        MarkSight();
        return MagicResult.Succeeded;
    }

    /// <summary>To the moonstone of a phase, which must be buried. Not from a ship or a skiff (CAST_cc70).</summary>
    private async Task<MagicResult> TravelByGate()
    {
        const byte boats = 0x20;
        if ((State.Vehicle & 0xF0) == boats)
            return MagicResult.Failed;
        PrintText("spell-phase");
        var key = (byte)await ReadCommandKey(Ultima5Input.Choice, "12345678" + EscapeKey);
        if (key >= ' ')
            Put(key);
        Put((byte)'\n');
        if (key is < (byte)'1' or > (byte)'8')
            return MagicResult.Failed;
        SoundSpell(8);
        return TravelToGate(key - '1') == 0 ? MagicResult.Failed : MagicResult.Told;
    }

    /// <summary>Time stands still for ten turns, unless a Shadowlord is there (CAST_cccc).</summary>
    private MagicResult StopTime()
    {
        const byte turns = 10;
        SoundSpell(8);
        if (IsShadowlordSeen())
        {
            PrintText("spell-absorbed");
            SoundAbsorbed();
            return MagicResult.Failed;
        }
        (State.Aura, State.AuraTurns) = (TimeStop, turns);
        ShowParty();
        return MagicResult.Told;
    }
}
