namespace OpenSosaria.Core;

/// <summary>Going into places and out of them, craft, doors and ladders. See docs/re/ultima4/places.md.</summary>
public sealed partial class Ultima4Session
{
    private const byte AbyssX = 0xE9, AbyssY = 0xE9;
    private const int DoorTurns = 5, LastObject = Ultima4Objects.Count - 1;

    /// <summary>The open door (17fa, 17fc) and the turns until it closes (17fe).</summary>
    private (int X, int Y) openDoor;
    private int doorTurns;
    /// <summary>Where the party last left a ship (9442). Boarding one anywhere else finds a whole hull.</summary>
    internal (byte X, byte Y) ShipLeftAt { get; set; }

    private bool IsAtAbyss => Party.Location == 0 && Party.X == AbyssX && Party.Y == AbyssY;

    /// <summary>Enters what stands on the party's cell in Britannia (routine 4018).</summary>
    private async Task EnterPlace()
    {
        await Say("enter");
        var place = Party.Location == 0 && Party.Transport != Ultima4Places.Balloon ? rules.PlaceAt(Party.X, Party.Y) : 0;
        if (place == 0)
        {
            await RefuseWhat();
            return;
        }
        Party.Location = (ushort)place;
        (Party.OtherX, Party.OtherY) = (Party.X, Party.Y);
        var name = text["place", place - 1];
        switch (CellAt(Local.X, Local.Y))
        {
            case Ultima4WorldTiles.Dungeon:
                await Say("enter-dungeon");
                await Print(name);
                await EnterDungeon();
                break;
            case Ultima4WorldTiles.Towne: await EnterTowne("enter-towne", name); break;
            case Ultima4WorldTiles.Village: await EnterTowne("enter-village", name); break;
            case Ultima4WorldTiles.Ruin: await EnterTowne("enter-ruin", name); break;
            case Ultima4WorldTiles.Castle or Ultima4WorldTiles.CastleGate:
                await Say("enter-castle");
                await Print(name);
                NewLine();
                NewLine();
                Local = (Party.X, Party.Y) = (15, 30);
                Party.Level = 0;
                LoadPlace();
                break;
            case Ultima4WorldTiles.Shrine:
                await Say("enter-shrine");
                await Print(name);
                NewLine();
                await EnterShrine();
                break;
            case Ultima4WorldTiles.Fire: await EnterAbyss(name); break;
            case Ultima4WorldTiles.Lava when (Party.X, Party.Y) == (AbyssX, AbyssY): await EnterAbyss(name); break;
            // The program leaves the party "in" the place here. No place of the map looks like this.
            default: await RefuseWhat(); break;
        }
    }

    // Routine 3f4a
    private async Task EnterTowne(string kind, string name)
    {
        await Say(kind);
        await Print(name);
        NewLine();
        NewLine();
        Local = (Party.X, Party.Y) = (1, 15);
        LoadPlace();
        // Whoever can join lives in the towne of their virtue, and is not there twice.
        var virtue = Party.Location - Ultima4Places.FirstTowne;
        if (virtue is < 0 or >= Ultima4Party.Virtues)
            return;
        for (var i = Party.Size - 1; i > 0; i--)
            if ((int)Party.Members[i].Profession == virtue)
            {
                PutOffObject(LastObject);
                Objects.Behaviour[LastObject] = 0;
            }
    }

    /// <summary>Loads a towne or castle and keeps Britannia's objects in a file (routine 3e30).</summary>
    private void LoadPlace()
    {
        files.Write(OutdoorObjectsFile, Objects.ToFile());
        LoadPlaceFile(text["place-file", Party.Location - 1]);
        Scene = Ultima4Scene.Building;
        RestartMusic(Ultima4Music.Place);
    }

    /// <summary>A .ULT file: the 32 by 32 cells and the people.</summary>
    private void LoadPlaceFile(string name)
    {
        var file = files.Read(name);
        placeFile = name;
        file.AsSpan(0, Cells.Length).CopyTo(Cells);
        Objects = new(file.AsSpan(Cells.Length, Ultima4Objects.Length));
    }

    // Routine 3f03
    private async Task EnterDungeon()
    {
        NewLine();
        NewLine();
        if (Party.Transport != Ultima4Places.OnFoot)
        {
            Party.Location = 0;
            await RefuseOnlyOnFoot();
            return;
        }
        (Party.X, Party.Y) = (1, 1);
        files.Write(OutdoorObjectsFile, Objects.ToFile());
        await GoIntoDungeon();
    }

    // Routine 3ee4
    private Task GoIntoDungeon()
    {
        LoadDungeonOrStandIn();
        Scene = Ultima4Scene.Dungeon;
        Party.Facing = East;
        Party.Level = 0;
        RestartMusic(Ultima4Music.Place);
        return HandOver("dungeon", 0, RunDungeon);
    }

    private void LoadDungeonOrStandIn()
    {
        if (StandIn?.Invoke("load dungeon", 0) is null)
            LoadDungeon();
    }

    /// <summary>The Abyss opens after bell, book and candle, to whoever still has them (routine 3fb9).</summary>
    private async Task EnterAbyss(string name)
    {
        const ushort needed = Ultima4Items.AbyssItems | Ultima4Items.AbyssOpen;
        if ((Party.Items & needed) != needed)
        {
            Party.Location = 0;
            await RefuseCannot();
            return;
        }
        await Print(name);
        await EnterDungeon();
    }

    /// <summary>Leaves a towne, castle or dungeon for Britannia (routine 2747).</summary>
    private async Task LeavePlace()
    {
        await Say("leaving");
        Play(Ultima4Music.Silence);
        Scene = Ultima4Scene.Picture;
        Objects = new(files.Read(OutdoorObjectsFile));
        (Party.X, Party.Y) = (Party.OtherX, Party.OtherY);
        LoadSurroundings();
        Scene = Ultima4Scene.Outdoors;
        (Party.Location, Party.Lit) = (0, 0);
        Play(Ultima4Music.Place);
        HasLineOfSight = true;
        // The balloon waits where the party comes out of the dungeon Hythloth.
        if ((Party.X, Party.Y) == (0xEF, 0xF0))
        {
            Objects.Shown[LastObject] = Objects.Tile[LastObject] = Ultima4Places.Balloon;
            (Objects.X[LastObject], Objects.Y[LastObject]) = (0xE9, 0xF2);
        }
        Drain();
    }

    /// <summary>Boards a ship or the balloon, or mounts a horse (routine 4253).</summary>
    private async Task Board()
    {
        if (Party.Transport != Ultima4Places.OnFoot)
        {
            await Say("board-refused");
            await RefuseCannot();
            return;
        }
        switch (Under)
        {
            case Ultima4WorldTiles.HorseWest or Ultima4WorldTiles.HorseEast:
                TakeCraft(Ultima4WorldTiles.HorseWest);
                await Say("board-horse");
                break;
            case Ultima4Places.Balloon:
                await Say("board");
                TakeCraft(Ultima4Places.Balloon);
                await Say("board-balloon");
                Party.Lit = 0;
                break;
            case >= Ultima4WorldTiles.ShipWest and < Ultima4WorldTiles.FirstNotShip:
                await Say("board");
                TakeCraft(Ultima4WorldTiles.ShipWest);
                await Say("board-ship");
                if ((Party.X, Party.Y) != ShipLeftAt)
                    Party.Hull = MaximumHull;
                break;
            default:
                await Say("board");
                await RefuseWhat();
                break;
        }
    }

    // Routine 4206
    private void TakeCraft(byte tile)
    {
        for (var i = LastObject; i >= Ultima4Objects.Creatures; i--)
            if ((Objects.X[i], Objects.Y[i]) == (Party.X, Party.Y) && (Objects.Tile[i] & 0xFC) == tile)
            {
                PutOffObject(i);
                break;
            }
        Party.Transport = Under;
    }

    /// <summary>Leaves a ship, horse or landed balloon (routine 41c0).</summary>
    private async Task Xit()
    {
        await Say("x-it");
        switch (Party.Transport)
        {
            case < Ultima4WorldTiles.FirstNotShip: ShipLeftAt = (Party.X, Party.Y); break;
            case < Ultima4WorldTiles.FirstNotHorse: gallops = false; break;
            case Ultima4Places.Balloon when Party.Lit == 0: break;
            default:
                await RefuseWhat();
                return;
        }
        PlaceCraft();
    }

    /// <summary>Puts the party's craft down as an object and goes on on foot (routine 4164).</summary>
    private void PlaceCraft()
    {
        var place = LastObject;
        while (place >= Ultima4Objects.Creatures && Objects.Tile[place] != 0)
            place--;
        if (place < Ultima4Objects.Creatures)
            place = Random.Next() & 15 | 16;
        Objects.Tile[place] = Objects.Shown[place] = (byte)Party.Transport;
        (Objects.X[place], Objects.Y[place]) = (Party.X, Party.Y);
        Objects.Talk[place] = Objects.Behaviour[place] = 0;
        Party.Transport = Ultima4Places.OnFoot;
        NewLine();
    }

    /// <summary>Spurs a horse on or holds it back (routine 42e8).</summary>
    private async Task Yell()
    {
        await Say("yell");
        if (IsRiding)
        {
            gallops = !gallops;
            await Say(gallops ? "giddyup" : "whoa");
        }
        else
            await RefuseWhat();
    }

    /// <summary>Lets the open door come nearer to closing (routine 431d).</summary>
    private void CloseDoor()
    {
        if (Scene != Ultima4Scene.Building || doorTurns == 0)
            doorTurns = 0;
        else if (--doorTurns == 0)
            Cells[openDoor.Y * MapSize + openDoor.X] = Ultima4WorldTiles.Door;
    }

    /// <summary>Opens a door to the east or west (routine 4353). One that is still open closes first.</summary>
    private async Task Open()
    {
        while (doorTurns != 0)
            CloseDoor();
        if (Scene != Ultima4Scene.Building)
            await Say("open-refused");
        else
        {
            var way = await ReadDirection(text["open"]);
            if (way == (0, 0))
                return;
            var x = Party.X + way.X;
            if (way.Y == 0 && x is >= 0 and < MapSize)
                switch (CellAt(x, Party.Y))
                {
                    case Ultima4WorldTiles.LockedDoor:
                        await RefuseCannot();
                        return;
                    case Ultima4WorldTiles.Door:
                        (openDoor, doorTurns) = ((x, Party.Y), DoorTurns);
                        Cells[Party.Y * MapSize + x] = Ultima4WorldTiles.OpenDoor;
                        if (ReportsMusic && SoundOn)
                            Report(new Ultima4DoorEvent());
                        await Say("opened");
                        return;
                }
        }
        await RefuseNotHere();
    }

    /// <summary>Opens the lock of a door with a key (routine 43f8).</summary>
    private async Task Jimmy()
    {
        await Say("jimmy");
        var way = await ReadDirection(text["jimmy-direction"]);
        if (way == (0, 0))
            return;
        var x = Party.X + way.X;
        if (Scene != Ultima4Scene.Building || way.Y != 0 || x is < 0 or >= MapSize ||
            CellAt(x, Party.Y) != Ultima4WorldTiles.LockedDoor)
            await RefuseNotHere();
        else if (Party.Keys == 0)
            await Say("no-keys");
        else
        {
            Party.Keys--;
            Cells[Party.Y * MapSize + x] = Ultima4WorldTiles.Door;
        }
    }

    /// <summary>Up a ladder, or up with the balloon (routines 4477, 89db).</summary>
    private async Task Klimb()
    {
        if (Scene == Ultima4Scene.Dungeon)
        {
            await KlimbInDungeon();
            return;
        }
        await Say("klimb");
        if (Party.Location == 0 && Party.Transport == Ultima4Places.Balloon)
        {
            await Say("klimb-balloon");
            Party.Lit = 1;
            HasLineOfSight = false;
        }
        else if (Party.Location == Ultima4Places.Castle && Under == Ultima4WorldTiles.LadderUp)
        {
            if (Party.Transport != Ultima4Places.OnFoot)
            {
                NewLine();
                await RefuseOnlyOnFoot();
                return;
            }
            await Say("klimb-castle");
            LoadPlaceFile(text["castle-upstairs"]);
            RestartMusic(Ultima4Music.Resume);
        }
        else
            await RefuseWhat();
    }

    /// <summary>Down a ladder, or down with the balloon (routines 44ee, 8a1f).</summary>
    private async Task Descend()
    {
        if (Scene == Ultima4Scene.Dungeon)
        {
            await DescendInDungeon();
            return;
        }
        if (Party.Transport == Ultima4Places.Balloon)
        {
            await Say("land-balloon");
            if (Under != Ultima4WorldTiles.Grass)
            {
                Sound(Refused);
                await RefuseNotHere();
            }
            else if (Party.Lit == 0)
                await Say("already-landed");
            else
            {
                Party.Lit = 0;
                HasLineOfSight = true;
            }
            return;
        }
        if (Party.Location != Ultima4Places.Castle)
        {
            await Say("descend-refused");
            await RefuseWhat();
            return;
        }
        if (Party.Transport != Ultima4Places.OnFoot)
        {
            await RefuseOnlyOnFoot();
            return;
        }
        await Say("descend");
        if (Under != Ultima4WorldTiles.LadderDown)
            await RefuseWhat();
        else if (Party.Y == 2)
        {
            // A ladder in the castle's north leads to the dungeon Hythloth.
            await Say("descend-depths");
            (Party.OtherX, Party.OtherY) = (0xEF, 0xF0);
            (Party.X, Party.Y) = (5, 5);
            Party.Location = Ultima4Places.Hythloth;
            await GoIntoDungeon();
        }
        else
        {
            await Say("descend-castle");
            LoadPlaceFile(text["castle-downstairs"]);
            RestartMusic(Ultima4Music.Resume);
        }
    }
}

public sealed partial class Ultima4Rules
{
    /// <summary>The number of the place at a cell of Britannia from 1, or 0 (0844, 0864).</summary>
    internal int PlaceAt(byte x, byte y)
    {
        var place = Table("place-x").Length;
        while (place > 0 && (Table("place-x")[place - 1], Table("place-y")[place - 1]) != (x, y))
            place--;
        return place;
    }
}
