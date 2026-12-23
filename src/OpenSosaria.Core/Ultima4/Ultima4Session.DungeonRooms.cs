namespace OpenSosaria.Core;

/// <summary>Dungeon rooms, and what can be found in a dungeon. See docs/re/ultima4/dungeons.md, "Rooms".</summary>
public sealed partial class Ultima4Session
{
    private const int RoomLength = 256, TriggersLength = 16, AltarRoom = 15, NoAltarRoom = -1;

    /// <summary>
    /// The room's four triggers of four bytes (95b2): a tile, the cell that springs it, and two cells that become the tile.
    /// A cell is a column in the high half and a row in the low; zero is none.
    /// </summary>
    internal byte[] RoomTriggers { get; } = new byte[TriggersLength];
    /// <summary>The altar room's principle, 0 truth, 1 love, 2 courage, or none (943e).</summary>
    internal int AltarPrinciple { get; set; } = NoAltarRoom;

    /// <summary>Fights in the room behind the party's cell until everybody has left it (routine 7ffd).</summary>
    private async Task EnterRoom()
    {
        const int roomsPerFloor = 16, partyAt = 0x40, cellsAt = 0x80;
        var number = Under & 0xF;
        var room = Party.Location == Ultima4Places.LastDungeon ? (Party.Level >> 1) * roomsPerFloor + number : number;
        var bytes = files.Read(DungeonFile).AsMemory(DungeonLength + room * RoomLength, RoomLength);
        SceneBefore = Ultima4Scene.Dungeon;
        Scene = Ultima4Scene.DungeonRoom;
        bytes.Span[..TriggersLength].CopyTo(RoomTriggers);
        AltarPrinciple = NoAltarRoom;
        if (number == AltarRoom && Party.Location < Ultima4Places.LastDungeon)
        {
            // The altar rooms are told apart by their column.
            await Print(text["altar-room"]);
            AltarPrinciple = Party.X switch { < 3 => 0, 3 => 1, _ => 2 };
            await Print(text["altar-room", AltarPrinciple]);
        }
        // The party's places come four times, for coming from the north, east, south and west.
        var side = partyAt + ((Party.Facing - 1 ^ 2) & 3) * 2 * Ultima4Battlefield.Members;
        bytes.Span.Slice(side, Ultima4Battlefield.Members).CopyTo(Battlefield.MemberX);
        bytes.Span.Slice(side + Ultima4Battlefield.Members, Ultima4Battlefield.Members).CopyTo(Battlefield.MemberY);
        for (var i = Party.Size - 1; i >= 0; i--)
            if (Party.Members[i].IsAlive)
                ShowMemberAs(i, PictureOf(i));
            else
                Battlefield.MemberTile[i] = 0;
        const int count = Ultima4Battlefield.Creatures;
        for (var i = count - 1; i >= 0; i--)
        {
            Battlefield.X[i] = bytes.Span[count * 2 + i];
            Battlefield.Y[i] = bytes.Span[count * 3 + i];
            var tile = Battlefield.Tile[i] = bytes.Span[count + i];
            Battlefield.HitPoints[i] = RollHitPoints(tile);
            Battlefield.Shown[i] = tile == Ultima4Creatures.Mimic ? Ultima4Tiles.Chest : tile;
        }
        bytes.Span.Slice(cellsAt, View.Length).CopyTo(View);
        Play(Ultima4Music.Silence);
        Play(Ultima4Music.Fight);
        await RunFight();
        Scene = SceneBefore;
        Play(Ultima4Music.Resume);
    }

    /// <summary>Changes the cells that a step on (x, y) works on (routine 7a15).</summary>
    private void SpringTriggers(byte x, byte y)
    {
        const int size = 4;
        for (var at = TriggersLength - size; at >= 0; at -= size)
        {
            var trigger = RoomTriggers.AsSpan(at, size);
            if (trigger[0] == 0 || trigger[1] != (byte)(x << 4 | y))
                continue;
            foreach (var cell in trigger[2..])
                if (cell != 0)
                    View[CellIndex(cell >> 4, cell & 0xF)] = trigger[0];
        }
    }

    /// <summary>Goes on in the direction the room was left by. An altar room can lead to another dungeon (in 837a).</summary>
    private async Task LeaveRoom()
    {
        const byte west = 0, north = 1, east = 2, south = 3;
        await Print(text["leave-room"]);
        Party.Facing = ExitColumn == 0 ? (sbyte)ExitRow < 0 ? north : south : (sbyte)ExitColumn < 0 ? west : east;
        if (AltarPrinciple != NoAltarRoom)
        {
            Party.Location = rules.AltarRoomExit(AltarPrinciple, Party.Facing - 1 & 3);
            (Party.OtherX, Party.OtherY) = rules.AltarRoomPlace(Party.Location);
            await Print(text["into-dungeon"]);
            await Print(text["place", Party.Location - 1]);
            LoadDungeon();
        }
        NewLine();
        Drain();
        var (x, y) = rules.DungeonStep(Party.Facing);
        (Party.X, Party.Y) = ((byte)(Party.X + x & 7), (byte)(Party.Y + y & 7));
    }

    // Searching

    /// <summary>Searches the party's cell of a dungeon (routine b9b2).</summary>
    internal async Task SearchDungeon()
    {
        await Print(text["dungeon-search"]);
        switch (Under & 0xF0)
        {
            case DungeonOrb: await TouchOrb(); break;
            case DungeonFountain: await DrinkFromFountain(); break;
            case DungeonAltar: await SearchAltar(); break;
            default: await Print(text["dungeon-search-nothing"]); break;
        }
    }

    /// <summary>A magic ball raises attributes and harms (routine b795).</summary>
    private async Task TouchOrb()
    {
        await Print(text["orb-found"]);
        var member = await ReadMember(text["orb-member"]);
        if (member < 0)
            return;
        if (!CanAct(member))
        {
            await Print(text["orb-disabled"]);
            return;
        }
        var character = Party.Members[member];
        DungeonCell(Party.X, Party.Y) = 0;
        // The Abyss has no balls.
        var orb = rules.Orb(Party.Location - Ultima4Places.FirstDungeon);
        HarmHundreds(member, orb.Damage);
        if (orb.Strength)
        {
            character.Strength = Raised(character.Strength);
            await Print(text["orb-strength"]);
        }
        if (orb.Dexterity)
        {
            character.Dexterity = Raised(character.Dexterity);
            await Print(text["orb-dexterity"]);
        }
        if (orb.Intelligence)
        {
            character.Intelligence = Raised(character.Intelligence);
            await Print(text["orb-intelligence"]);
        }

        // Routine b770
        static ushort Raised(ushort attribute) => (ushort)Math.Min(attribute + 5, 50);
    }

    // Routine b730
    private void HarmHundreds(int member, int hundreds)
    {
        InvertMember(member);
        for (var i = 0; i < 3; i++)
            Sound(StruckCue);
        InvertMember(member);
        Harm(member, hundreds * 100);
    }

    // Routine b863
    private async Task DrinkFromFountain()
    {
        const int plain = 0, healing = 1, acid = 2, curing = 3, poison = 4;
        await Print(text["fountain-found"]);
        var member = await ReadMember(text["fountain-member"]);
        if (member < 0)
            return;
        if (!CanAct(member))
        {
            await Print(text["fountain-disabled"]);
            return;
        }
        var character = Party.Members[member];
        switch (Under & 0xF)
        {
            case healing when character.HitPoints != character.MaximumHitPoints:
                await Print(text["fountain-heals"]);
                character.HitPoints = character.MaximumHitPoints;
                break;
            case acid:
                await Print(text["fountain-harms"]);
                HarmHundreds(member, 1);
                break;
            case curing when character.Status == Ultima4Character.Poisoned:
                character.Status = Ultima4Character.Good;
                await Print(text["fountain-cures"]);
                break;
            case poison when character.Status != Ultima4Character.Poisoned:
                character.Status = Ultima4Character.Poisoned;
                await Print(text["fountain-poisons"]);
                HarmHundreds(member, 1);
                break;
            case >= plain and <= poison:
                await Print(text["fountain-no-effect"]);
                break;
        }
    }

    /// <summary>The altar of a dungeon but Hythloth and the Abyss holds its stone (routine b93f).</summary>
    private async Task SearchAltar()
    {
        const int spirit = 5, experience = 200;
        var dungeon = Party.Location - Ultima4Places.FirstDungeon;
        if (Party.Location >= Ultima4Places.LastDungeon - 1 || (Party.Stones & 1 << dungeon) != 0)
        {
            await Print(text["altar-nothing"]);
            return;
        }
        Party.Stones |= (byte)(1 << dungeon);
        await Print(text["altar-found"]);
        await Print(text["stone-colour", dungeon]);
        await Print(text["altar-stone"]);
        RaiseKarma(Ultima4Virtue.Honor, spirit);
        AddExperience(0, experience);
    }
}
