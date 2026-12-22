namespace OpenSosaria.Core;

/// <summary>Steps, transport and places. See docs/re/ultima3/movement-and-places.md.</summary>
public sealed partial class Ultima3Session
{
    private const byte ForceMark = 0x10, FireMark = 0x20, SnakeMark = 0x40, KingsMark = 0x80;
    private const byte HorseCell = 0x28, DoorCell = 0xB8, ShrineCell = 0xF8;

    private void StepNorth() => Walk("command-north", Ultima3Wind.North, tileNorth, 0, -1);
    private void StepSouth() => Walk("command-south", Ultima3Wind.South, tileSouth, 0, 1);
    private void StepEast() => Walk("command-east", Ultima3Wind.East, tileEast, 1, 0);
    private void StepWest() => Walk("command-west", Ultima3Wind.West, tileWest, -1, 0);

    private void Walk(string name, Ultima3Wind against, byte tile, int directionX, int directionY)
    {
        Print(text[name]);
        var becalmed = Party.Transport == Ultima3Transport.Ship &&
            (Wind == Ultima3Wind.Calm || Wind == against);
        if (becalmed || !CanEnter(tile))
        {
            Refuse("invalid-move", Unable);
            return;
        }
        X = Stride(X, directionX);
        Y = Stride(Y, directionY);
    }

    private bool CanEnter(byte tile)
    {
        const byte firstCreature = 12;
        const int stepPause = 0x2000;
        if (Party.Transport == Ultima3Transport.Ship)
            return tile is WaterTile or (byte)Ultima3Transport.Whirlpool;
        switch (tile)
        {
            case ForceFieldTile:
                if (!PassForceField())
                    return false;
                break;
            case LavaTile:
                CrossLava();
                return true;
            case MoonGateTile or ShrineTile:
                break;
            case >= firstCreature or WaterTile or MountainTile:
                return false;
        }
        Sound(Step, occasion: Party.Transport == Ultima3Transport.Horse ? Ultima3Occasion.Horse : Ultima3Occasion.AsCue);
        Report(new Ultima3DelayEvent(stepPause));
        Sound(Step, occasion: Ultima3Occasion.Continued);
        if (Party.Transport == Ultima3Transport.Horse)
        {
            Report(new Ultima3DelayEvent(stepPause));
            Sound(Step, occasion: Ultima3Occasion.Continued);
        }
        return true;
    }

    /// <summary>Everyone needs the Mark of Force. The first without it, dead or alive, is struck and the way stays shut.</summary>
    private bool PassForceField()
    {
        const byte strike = 0x99, humPitch = 0x10;
        Report(new Ultima3InvertViewEvent());
        Sound(Humming, humPitch);
        for (var i = 0; i < Party.Size; i++)
        {
            var member = Party.Members[i];
            if ((member.MarksAndCards & ForceMark) != 0)
                continue;
            Damage(member, strike);
            FlashHit(i);
            Report(new Ultima3InvertViewEvent());
            ReportStatus();
            return false;
        }
        Report(new Ultima3InvertViewEvent());
        return true;
    }

    private void CrossLava()
    {
        const byte burn = 0x50;
        Sound(Lava);
        for (var i = 0; i < Party.Size; i++)
        {
            var member = Party.Members[i];
            if (!member.IsActive || (member.MarksAndCards & FireMark) != 0)
                continue;
            Damage(member, burn);
            FlashHit(i);
        }
        ReportStatus();
    }

    private void BoardCommand()
    {
        var cell = map[X, Y];
        // The horses of Ambrosia cannot be ridden; trying also ends Negate Time.
        if (Party.Transport == Ultima3Transport.Foot && cell == HorseCell && Place == Ultima3Place.Ambrosia)
            negatedTurns = 0;
        else if (Party.Transport == Ultima3Transport.Foot && cell is HorseCell or ShipCell)
        {
            var horse = cell == HorseCell;
            map[X, Y] = horse ? Grass : Water;
            Party.Transport = horse ? Ultima3Transport.Horse : Ultima3Transport.Ship;
            Print(text[horse ? "mount-horse" : "frigate"]);
            return;
        }
        Print(text["command-board"]);
        Refuse("what", Refused);
    }

    private void ExitCommand()
    {
        Print(text["command-exit"]);
        if (Party.Transport == Ultima3Transport.Foot)
            Refuse("what", Refused);
        else if (map[X, Y] > Grass)
            Refuse("not-here", Unable);
        else
        {
            map[X, Y] = (byte)((byte)Party.Transport << 2);
            Party.Transport = Ultima3Transport.Foot;
            Print(text["left-craft"]);
        }
    }

    private async Task EnterCommand()
    {
        Print(text["command-enter"]);
        if (Place == Ultima3Place.Ambrosia && map[X, Y] == ShrineCell)
        {
            await VisitShrine();
            return;
        }
        var place = Place == Ultima3Place.Sosaria ? rules.FindPlace(X, Y) : -1;
        if (place < 0)
        {
            Refuse("what", Refused);
            return;
        }
        (Party.SosariaX, Party.SosariaY) = (X, Y);
        Ultima3Place kind;
        switch (tileHere)
        {
            case DungeonTile:
                Print(text["enter-dungeon"]);
                kind = Ultima3Place.Dungeon;
                (X, Y, Level) = (1, 1, 0);
                break;
            case TowneTile:
                Print(text["enter-towne"]);
                kind = Ultima3Place.Towne;
                (X, Y) = (1, 0x20);
                edgeless = false;
                break;
            case CastleTile:
                Print(text["enter-castle"]);
                kind = Ultima3Place.Castle;
                (X, Y) = (0x20, 0x3E);
                edgeless = false;
                cardsInserted = 0;
                break;
            default:
                // Dawn's place while Dawn is not there.
                Refuse("what", Refused);
                return;
        }
        Print(text["please-wait"]);
        SaveSosaria();
        Party.Place = kind;
        var file = text[$"place-file-{place}"];
        if (kind == Ultima3Place.Dungeon)
            await RunDungeon(file);
        else
            LoadPlace(file);
    }

    /// <summary>Asks for a direction and fights what stands there. False if there was no fight.</summary>
    private async Task<bool> AttackCommand()
    {
        Print(text["command-attack"]);
        var (directionX, directionY) = await ReadDirection();
        if ((directionX, directionY) == (0, 0))
            return false;
        var slot = map.FindCreature(Stride(X, directionX), Stride(Y, directionY));
        if (slot < 0)
        {
            Refuse("not-here", Unable);
            return false;
        }
        await StartCombat(slot);
        return true;
    }

    /// <summary>
    /// Takes the creature off the map and leaves a chest on land, or a ship when pirates are met from the shore.
    /// The combat itself ends with a turn.
    /// </summary>
    private async Task StartCombat(int slot)
    {
        const byte pirateTile = PirateShip >> 2, groundBits = 3;
        DrawView();
        var (x, y) = (map.CreatureX[slot], map.CreatureY[slot]);
        var ground = map.CreatureGrounds[slot];
        var tile = (byte)(map.CreatureTiles[slot] >> 2);
        map[x, y] = ground == Water ? Water : (byte)(ground >> 2 & groundBits | ChestCell);
        map.CreatureTiles[slot] = 0;
        if (tile == pirateTile && Party.Transport != Ultima3Transport.Ship)
            map[x, y] = ShipCell;
        await RunCombat(slot, tile, ground);
    }

    /// <summary>A shot from the party's ship: three cells, over anything. The dead leave nothing behind.</summary>
    private async Task FireCommand()
    {
        const int range = 3;
        const byte explosionCell = Explosion << 2;
        Print(text["command-fire"]);
        if (Party.Transport != Ultima3Transport.Ship)
        {
            Refuse("what", Refused);
            return;
        }
        Print(text["fire-direction"]);
        var (directionX, directionY) = await ReadDirection();
        if ((directionX, directionY) == (0, 0))
            return;
        Sound(Shot);
        var (x, y) = (X, Y);
        for (var step = 0; step < range; step++)
        {
            (x, y) = (Stride(x, directionX), Stride(y, directionY));
            var slot = map.FindCreature(x, y);
            var cell = map[x, y];
            map[x, y] = explosionCell;
            DrawView();
            if (slot < 0)
            {
                map[x, y] = cell;
                continue;
            }
            Sound(Blast);
            var tile = map.CreatureTiles[slot];
            if (tile == PirateShip && Random.Next(Anything) < HalfByte || Random.Next(Anything) < HalfByte)
            {
                map[x, y] = cell;
                break;
            }
            Print(ItemName((tile >> 2) + 1));
            Print(text["fire-destroyed"]);
            map[x, y] = map.CreatureGrounds[slot];
            map.CreatureTiles[slot] = 0;
            return;
        }
        DrawView();
    }

    /// <summary>The program's one list of names: tiles from 1, weapons from 65, armour from 81.</summary>
    private string ItemName(int number) => number is >= 1 and <= 136 ? text[$"name-{number}"] : "";
}
