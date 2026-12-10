using static OpenSosaria.Core.Ultima1DungeonFloor;
using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

public sealed partial class Ultima1Session
{
    private const int CoffinAmbushThreshold = 104;
    private const int CoffinCreatureAttempts = 50;
    private const int CreatureSlotRollWidth = 10;
    private const int ChestTrapRollMaximum = 75;

    private Ultima1SurfaceInformation SearchDungeon(Ultima1DungeonEntry dungeon)
    {
        BeginDungeonCommand();
        var text = RequireText();
        var ahead = DungeonCellAhead(dungeon);
        dungeon.Floor.TryGetTerrain(dungeon.Position, out var player);
        var found = dungeon.Floor.TryGetTerrain(ahead, out var door) && door.Geometry == ConcealedDoor &&
            player.Geometry != Doorway;
        if (found)
            ChangeDungeonCell(dungeon, ahead, door with { Geometry = Doorway });

        var description = text.Read(DungeonSearchPrefix) + text.Read(found ? DungeonSecretDoorFound : DungeonSearchNothing);
        session.TakeAction(OverworldAction.Wait);
        return new(null, description);
    }

    private Ultima1OutdoorResponse InteractInDungeon(Ultima1DungeonEntry dungeon, Ultima1OutdoorCommand command)
    {
        BeginDungeonCommand();
        var text = RequireText();
        dungeon.Floor.TryGetTerrain(dungeon.Position, out var player);
        var response = command switch
        {
            Ultima1OutdoorCommand.Open => OpenDungeonCoffin(dungeon, player, text),
            Ultima1OutdoorCommand.Unlock => UnlockDungeonChest(dungeon, player, text),
            Ultima1OutdoorCommand.Get => new(text.Read(GetCommand) + text.Read(QuestionMark), Character.SoundEnabled),
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };
        session.TakeAction(OverworldAction.Wait);
        return response;
    }

    private Ultima1OutdoorResponse OpenDungeonCoffin(Ultima1DungeonEntry dungeon, Ultima1DungeonCell player,
        Ultima1TextCatalogue text)
    {
        var heading = text.Read(OpenCommand) + text.Read(DungeonOpenCoffin);
        if (player.Fixture != Coffin)
            return new(heading + text.Read(DungeonNoContainer), Character.SoundEnabled);

        var ahead = DungeonCellAhead(dungeon);
        if (random.Roll(1, MaxDungeonRoll) >= CoffinAmbushThreshold || !dungeon.Floor.TryGetTerrain(ahead, out var cell) ||
            cell.Geometry is Wall or ConcealedDoor || cell.CreatureIndex != NoCreature)
            return new(heading + "\n" + LootDungeonContainer(dungeon, player, text), false) { CoffinLooted = true };

        if (cell.Geometry is Ultima1DungeonFloor.Open or UpLadder or DownLadder)
        {
            var choice = 0;
            for (var attempt = 0; attempt < CoffinCreatureAttempts; attempt++)
            {
                choice = random.Roll(0, CreatureTypesPerBand * CreatureSlotRollWidth - 1) / CreatureSlotRollWidth;
                if ((dungeonCreatureTypes & (1 << choice)) == 0)
                    break;
            }

            var ambusher = AddCreature(cell, dungeon.Depth, choice, ref dungeonCreatureTypes, random);
            ChangeDungeonCell(dungeon, ahead, ambusher);
        }

        return new(heading, false) { CoffinAmbush = true };
    }

    private Ultima1OutdoorResponse UnlockDungeonChest(Ultima1DungeonEntry dungeon, Ultima1DungeonCell player,
        Ultima1TextCatalogue text)
    {
        var heading = text.Read(UnlockCommand) + text.Read(DungeonUnlockChest);
        var roll = random.Roll(1, ChestTrapRollMaximum);
        if (player.Fixture != Chest)
            return new(heading + text.Read(DungeonNoContainer), Character.SoundEnabled);

        if (roll > (short)Character.Agility && Character.ClassIndex != Ultima1Class.Thief)
        {
            ApplyDungeonDamage(dungeon.Depth);
            return new(heading + "\n" + text.Read(DungeonChestTrap), false) { PlayTrapSound = Character.SoundEnabled };
        }

        return new(heading + "\n" + LootDungeonContainer(dungeon, player, text), false) { ContainerOpened = true };
    }

    private string LootDungeonContainer(Ultima1DungeonEntry dungeon, Ultima1DungeonCell cell, Ultima1TextCatalogue text)
    {
        ChangeDungeonCell(dungeon, dungeon.Position, cell with { Fixture = NoFixture });
        return AwardDungeonCoin(random.Roll(3, dungeon.Depth * dungeon.Depth + 9), text);
    }
}
