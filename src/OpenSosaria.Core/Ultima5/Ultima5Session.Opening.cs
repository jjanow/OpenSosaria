namespace OpenSosaria.Core;

/// <summary>Jimmy, open and chests (overlay SJOG). See docs/re/ultima5/searching.md.</summary>
public sealed partial class Ultima5Session
{
    private const byte StocksTile = 0x84, ManaclesTile = 0x85, HeavyDoorTile = 0x99;

    private void BreakKey(string message)
    {
        PrintText(message);
        State.Keys--;
    }

    private void SoundCrack() => Slide(800, 2000, 1, 50);

    /// <summary>The kinds of cell of a dungeon that have a chest, by the upper half.</summary>
    private const int ClosedChestCell = 0x40, OpenChestCell = 0x70, CeilingLadder = 8;

    /// <summary>The cell of a dungeon that the party stands on.</summary>
    private ref byte OwnDungeonCell => ref DungeonCell(State.Floor, State.Y, State.X);

    /// <summary>Tries a key on a chest's lock (routine cb2a). A chest without one breaks the key too.</summary>
    private async Task JimmyChest(int index)
    {
        var member = await ChooseActor();
        if (member == NoMember)
            return;
        var quality = State.Object(index).Quality;
        if (quality < Trapped)
            PrintText("jimmy-chest-breaks");
        else if (Random.Next(30, 1) > (byte)((quality & 0x7F) - State.Character(member).Dexterity + 30 >> 1))
        {
            PrintText("jimmy-chest-opens");
            State.Object(index).Quality &= 0x7F;
            return;
        }
        else
            PrintText("jimmy-chest-fails");
        SoundCrack();
        State.Keys--;
    }

    /// <summary>Jimmy in a dungeon: the chest where the party stands (routine cbbe).</summary>
    private async Task JimmyInDungeon()
    {
        PrintText("jimmy-below");
        var member = await ChooseActor();
        if (member == NoMember)
            return;
        var cell = OwnDungeonCell;
        switch (cell & 0xF0)
        {
            case ClosedChestCell when (cell & ~CeilingLadder) == ClosedChestCell:
                if (State.Keys != 0)
                    BreakKey("jimmy-below-breaks");
                else
                    PrintText("jimmy-below-no-keys");
                break;
            case ClosedChestCell:
                if (State.Keys == 0)
                    PrintText("jimmy-below-none");
                else if (State.Floor * 2 - State.Character(member).Dexterity + 30 >> 1 < Random.Next(30, 1))
                {
                    PrintText("jimmy-below-opens");
                    OwnDungeonCell = (byte)(cell & CeilingLadder | ClosedChestCell);
                }
                else
                    BreakKey("jimmy-below-fails");
                break;
            case OpenChestCell:
                PrintText("jimmy-below-open");
                break;
            default:
                PrintText("jimmy-below-what");
                break;
        }
    }

    /// <summary>Jimmy (routine ccca).</summary>
    internal async Task Jimmy()
    {
        if (State.IsInDungeon)
        {
            await JimmyInDungeon();
            return;
        }
        if (State.Keys == 0)
        {
            PrintText("jimmy-no-keys");
            return;
        }
        if (!await ChooseDirection())
            return;
        int x = State.X + State.StepX, y = State.Y + State.StepY;
        var tile = State.Cell(y, x);
        switch (tile)
        {
            case MagicDoorTile or MagicWindowedDoorTile:
                BreakKey("jimmy-magic");
                return;
            case StocksTile or ManaclesTile:
                await JimmyPrisoner(x, y);
                return;
            case LockedDoorTile or LockedWindowedDoorTile:
                var member = await ChooseActor();
                if (member == NoMember)
                    return;
                if (IsClumsy(member))
                {
                    BreakKey("jimmy-door-fails");
                    return;
                }
                State.Cell(y, x) = (byte)(tile - 1);
                MarkSight();
                PrintText("jimmy-door-opens");
                return;
        }
        if (FindChest(y, x) is < Ultima5Object.Count and var chest)
            await JimmyChest(chest);
        else
            PrintText("jimmy-no-lock");
    }

    private bool IsClumsy(int member) => State.Character(member).Dexterity <= Random.Next(29);

    /// <summary>Frees whoever sits in stocks or manacles. A prisoner of a place says thanks and walks off.</summary>
    private async Task JimmyPrisoner(int x, int y)
    {
        if (!State.IsInFight && FindObject(x, y, State.Floor) == 0)
        {
            PrintText("jimmy-nobody");
            return;
        }
        var index = State.StepX;
        var member = await ChooseActor();
        if (member == NoMember)
            return;
        if (IsClumsy(member))
        {
            BreakKey("jimmy-stocks-fail");
            return;
        }
        if (State.Location >= FirstFight - 1)
        {
            State.Cell(y, x) = FloorTile;
            MarkSight();
            PrintText("jimmy-manacles");
            return;
        }
        var person = PersonAt(index);
        if (person == NoPerson)
        {
            PrintText("jimmy-no-person");
            return;
        }
        var prisoner = State.Person(person);
        prisoner.Conversation = 0;
        if (!IsLost(person))
        {
            prisoner.Behaviour.Fill(Ultima5Person.Greets);
            PrintText("jimmy-thanks");
            Raise(ref State.Karma, 2, Ultima5State.MostOfAThing);
        }
        LosePerson(person);
    }

    private const int NoPerson = -1;

    /// <summary>
    /// Puts a thing from a chest on the ground, under the others that are there (routine cf08). The first one is announced.
    /// </summary>
    private void DropFound(ref bool found, int quality, int x, int y, int value, byte kind)
    {
        const byte settled = 0x20;
        if (kind is PotionThing or ScrollThing)
            value--;
        else if (kind == ChestThing)
            value = Random.Next(quality, 1);
        else if (kind == GoldThing)
            value = Random.Next(quality * 3, 1);
        var index = FindLastUnused();
        if (index == 0)
            return;
        SetObject(index, kind, kind, (byte)x, (byte)y, State.Floor, (byte)value);
        State.Object(index).Extra = State.IsInFight ? settled : (byte)0;
        MarkSight();
        Redraw();
        if (!found)
            PrintText("chest-found");
        found = true;
        ShowFound(kind);
    }

    /// <summary>What lies in a chest: the better its quality, the more and the rarer (routines cfc0 and d038).</summary>
    private bool EmptyChest(int quality, int x, int y)
    {
        var found = false;
        for (var entry = rules.ChestKinds.Length - 1; entry >= 0; entry--)
        {
            int value = rules.ChestValues[entry], most = rules.ChestAmounts[entry];
            if (value <= quality && value <= Random.Next(30, 1))
                DropFound(ref found, quality, x, y, most == 1 ? 1 : Random.Next(most, 1), rules.ChestKinds[entry]);
        }
        for (var tries = quality / 2; tries >= 0; tries--)
        {
            var arms = Random.Next(Ultima5State.ArmsKinds - 1);
            int value = rules.ChestArmsValues[arms];
            if (value <= quality && value <= Random.Next(30, 1))
                DropFound(ref found, quality, x, y, arms, rules.ChestArmsKinds[arms]);
        }
        return found;
    }

    /// <summary>Opens a chest, which is gone then (routine d0ac). In a place it costs karma.</summary>
    private async Task OpenChest(int y, int x)
    {
        var index = 1;
        for (; index < Ultima5Object.Count; index++)
        {
            var thing = State.Object(index);
            if (!IsAt(thing, x, y, State.Floor))
                continue;
            if (thing.Tile == ChestThing)
                break;
            if (thing.Tile == BoxThing)
            {
                PrintText("open-cannot");
                return;
            }
        }
        if (index == Ultima5Object.Count)
        {
            PrintText("open-nothing");
            return;
        }
        var member = await ChooseActor();
        if (member == NoMember)
            return;
        int quality = State.Object(index).Quality;
        SetObject(index, 0, 0, 0, 0, 0, 0);
        MarkSight();
        if (State.IsInPlace)
            Lower(ref State.Karma, 2);
        if (quality >= Trapped)
        {
            quality &= 0x7F;
            PrintText("open-trapped");
            SpringTrap(member);
            if (State.IsInFight && State.Character(member).Status == Ultima5Character.Dead)
                FallInFight(member);
        }
        if (!EmptyChest(quality, x, y))
            PrintText("open-empty");
    }

    /// <summary>A member that a trap killed in a fight lies on the ground.</summary>
    private void FallInFight(int member)
    {
        for (var index = 0; index < Ultima5Actor.Count; index++)
        {
            var actor = Actor(index);
            if (!IsMember(actor, member))
                continue;
            actor.Set(Ultima5ActorFlags.Gone);
            var body = State.Object(actor.Thing);
            (body.Shown, body.Tile) = (BodyThing, BodyThing);
            break;
        }
        if (member == State.ActivePlayer)
            State.ActivePlayer = None;
        Redraw();
    }

    /// <summary>Open in a dungeon: the chest where the party stands (routine d254).</summary>
    private async Task OpenInDungeon()
    {
        var cell = OwnDungeonCell;
        switch (cell & 0xF0)
        {
            case ClosedChestCell:
                var member = await ChooseActor();
                if (member == NoMember)
                    return;
                if ((cell & 7) != 0)
                    SpringTrap(member);
                OwnDungeonCell = (byte)(cell & CeilingLadder | OpenChestCell);
                PrintText("open-below");
                break;
            case OpenChestCell:
                PrintText("open-below-again");
                break;
            default:
                PrintText("open-below-what");
                break;
        }
    }

    /// <summary>Open (routine d2f4). A door stays open for four turns, and the one opened before it shuts.</summary>
    internal async Task Open()
    {
        const byte turnsOpen = 4;
        if (State.IsInDungeon)
        {
            await OpenInDungeon();
            return;
        }
        SetPlaceCell(State.DoorY, State.DoorX, State.DoorTile);
        if (!await ChooseDirection())
            return;
        int x = State.X + State.StepX, y = State.Y + State.StepY;
        var tile = State.Cell(y, x);
        switch (tile)
        {
            case TrunkTile:
                PrintText("open-trunk");
                break;
            case HeavyDoorTile:
                PrintText("open-heavy");
                break;
            case MagicDoorTile or MagicWindowedDoorTile or LockedDoorTile or LockedWindowedDoorTile:
                PrintText("open-locked");
                break;
            case DoorTile or WindowedDoorTile:
                (State.DoorTile, State.DoorTurns, State.DoorX, State.DoorY) = (tile, turnsOpen, (byte)x, (byte)y);
                State.Cell(y, x) = FloorTile;
                SightChanged = 1;
                PrintText("open-done");
                break;
            default:
                await OpenChest(y, x);
                break;
        }
    }
}
