namespace OpenSosaria.Core;

/// <summary>Commands of the world that need no screen of their own. See docs/re/ultima4/commands.md.</summary>
public sealed partial class Ultima4Session
{
    private bool IsAloft => Scene < Ultima4Scene.Dungeon && Party.Lit != 0;

    /// <summary>
    /// Attacks a neighbour (routine 628f). Hitting people, or anybody in a towne, is a sin, and there it brings the guards.
    /// </summary>
    private async Task Attack()
    {
        const int sin = 5;
        if (IsAloft)
        {
            await Say("attack");
            await RefuseDriftOnly();
            return;
        }
        var way = await ReadDirection(text["attack-direction"]);
        if (way == (0, 0))
            return;
        var foe = FindObject((byte)(Party.X + way.X), (byte)(Party.Y + way.Y));
        if (foe < 0 || Objects.Tile[foe] is Ultima4WorldTiles.Whirlpool or Ultima4WorldTiles.Twister or Ultima4WorldTiles.Shallows)
        {
            await Say("attack-nothing");
            return;
        }
        if (Scene == Ultima4Scene.Building)
            CallGuards();
        if (Scene == Ultima4Scene.Building || IsInnocent(Objects.Tile[foe]))
        {
            await LowerKarma(Ultima4Virtue.Compassion, sin);
            await LowerKarma(Ultima4Virtue.Justice, sin);
            await LowerKarma(Ultima4Virtue.Honor, sin);
        }
        await MeetInFight(foe);
    }

    /// <summary>Sets all guards and Lord British on the party.</summary>
    private void CallGuards()
    {
        for (var i = LastObject; i >= 0; i--)
            if (Objects.Tile[i] is Ultima4WorldTiles.Guard or Ultima4WorldTiles.LordBritish)
                (Objects.Behaviour[i], Objects.Talk[i]) = (Attacks, 0);
    }

    /// <summary>Fires a ship's cannons to one of its sides (routine 73c9).</summary>
    private async Task Fire()
    {
        await Say("fire");
        if (!IsSailing)
        {
            await RefuseWhat();
            return;
        }
        await Say("fire-cannon");
        var way = await ReadDirection(text["fire-direction"]);
        if (way == (0, 0))
            return;
        if (way.X != 0 == Party.Transport is Ultima4WorldTiles.ShipWest or Ultima4WorldTiles.ShipEast)
        {
            await Say("fire-broadsides");
            Sound(UnknownCue);
            return;
        }
        Sound(Cue.Shot);
        var (x, y) = ((byte)(Party.X + way.X), (byte)(Party.Y + way.Y));
        EffectAt = ((byte)(5 + way.X), (byte)(5 + way.Y));
        Effect = Ultima4WorldTiles.Shot;
        for (var step = 1; step <= ShotRange; step++)
        {
            var struck = FindAnyObject(x, y);
            if (struck >= 0 && Objects.Tile[struck] is not (Ultima4WorldTiles.Whirlpool or Ultima4Places.Balloon))
            {
                Effect = Ultima4WorldTiles.Hit;
                ShowView();
                Effect = 0;
                Sound(HarmCue);
                if ((struck >= Ultima4Objects.Creatures || (Random.Next() & 3) == 0) &&
                    Objects.Tile[struck] != Ultima4WorldTiles.LordBritish)
                    PutOffObject(struck);
                return;
            }
            ShowView();
            (x, y) = ((byte)(x + way.X), (byte)(y + way.Y));
            EffectAt = ((byte)(EffectAt.X + way.X), (byte)(EffectAt.Y + way.Y));
        }
        Effect = 0;
    }

    /// <summary>Opens the chest the party stands on (routine 72ec).</summary>
    private async Task GetChest()
    {
        if (Party.Lit != 0 && Party.Transport == Ultima4Places.Balloon)
        {
            await Say("get-chest-aloft");
            await RefuseDriftOnly();
            return;
        }
        await Say("get-chest");
        var member = await ReadMember(text["get-chest-member"]);
        if (member < 0)
            return;
        if (CanAct(member))
            await OpenChestHere(member);
        else
            await RefuseDisabled();
    }

    /// <summary>
    /// Takes the chest away and opens it (routine 722f). One of a towne's own is stolen. The spell that opens chests has no
    /// member: -1.
    /// </summary>
    internal async Task OpenChestHere(int member)
    {
        const byte dungeonChest = 0x40;
        if (Under != (Scene == Ultima4Scene.Dungeon ? dungeonChest : Ultima4WorldTiles.Chest))
        {
            await RefuseNotHere();
            return;
        }
        if (Scene == Ultima4Scene.Dungeon)
            DungeonCell(Party.X, Party.Y) = 0;
        else if (Party.Location == 0 || CellAt(Party.X, Party.Y) != Ultima4WorldTiles.Chest)
        {
            for (var i = LastObject; i >= 0; i--)
                if (Objects.Tile[i] == Ultima4WorldTiles.Chest && IsAtParty(i))
                {
                    PutOffObject(i);
                    break;
                }
        }
        else
        {
            Cells[Party.Y * MapSize + Party.X] = Ultima4WorldTiles.OpenDoor;
            await LowerKarma(Ultima4Virtue.Honesty, 1);
            await LowerKarma(Ultima4Virtue.Justice, 1);
            await LowerKarma(Ultima4Virtue.Honor, 1);
        }
        await SpringAndEmptyChest(member);
    }

    /// <summary>
    /// Half of the chests have a trap, which dexterity helps to evade (routine 7150). The program takes the kind of trap
    /// from numbers that leave only acid and poison.
    /// </summary>
    private async Task SpringAndEmptyChest(int member)
    {
        const int acid = 0, sleep = 1, poison = 2, evasion = 25;
        var chance = Random.Next();
        if ((chance & 1) == 0)
        {
            var trap = chance & 3 & Random.Next();
            await Print(text["chest-trap", trap]);
            await Say("chest-trap-end");
            if (member < 0 || Random.Next() % 100 <= Party.Members[member].Dexterity + evasion)
            {
                await Say("chest-trap-evaded");
                Sound(Cue.Evaded);
            }
            else
                switch (trap)
                {
                    case acid:
                        FlashHurt(member);
                        Harm(member, Random.Next() % 30);
                        break;
                    case sleep:
                        Party.Members[member].Status = Ultima4Character.Asleep;
                        if (Scene > Ultima4Scene.Dungeon)
                            Battlefield.MemberTile[member] = Ultima4Tiles.Body;
                        FlashHurt(member);
                        break;
                    case poison:
                        Party.Members[member].Status = Ultima4Character.Poisoned;
                        ShowParty();
                        FlashHurt(member);
                        break;
                    default:
                        await DamageParty();
                        break;
                }
        }
        await Say("chest-found");
        var gold = Random.Next() % 80;
        gold += (Random.Next() & 7) + 10;
        PutNumber(gold, 1, ' ');
        await Say("chest-found-gold");
        GainGold(gold);
    }

    private void GainGold(int amount) => Party.Gold = (ushort)Math.Min(Party.Gold + amount, MaximumGold);

    /// <summary>Lights a torch, which only a dungeon needs (routine 7525).</summary>
    private async Task Ignite()
    {
        const int turns = 100;
        await Say("ignite");
        if (Scene != Ultima4Scene.Dungeon)
            await RefuseNotHere();
        else if (Party.Torches == 0)
            await Say("none-left");
        else
        {
            Party.Torches--;
            Party.Lit += turns;
            LookAroundOrStandIn();
        }
    }

    private void LookAroundOrStandIn()
    {
        if (StandIn?.Invoke("look around", 0) is null)
            LookAround();
    }

    /// <summary>Tells the place in sixteenths and cells, as letters (routine 755e).</summary>
    private async Task Locate()
    {
        await Say("locate");
        if (Party.Sextants == 0)
        {
            await RefuseWhat();
            return;
        }
        await Say("locate-latitude");
        PutPlace(Party.Y);
        await Say("locate-longitude");
        PutPlace(Party.X);
        Put('"');
        NewLine();

        void PutPlace(byte place)
        {
            Put((char)('A' + (place >> 4)));
            Put('\'');
            Put((char)('A' + (place & 15)));
        }
    }

    /// <summary>Lets two characters change places (routine 7034). The first always leads.</summary>
    private async Task NewOrder()
    {
        await Say("new-order");
        var first = await ReadMember(text["new-order-first"]);
        if (first < 0)
            return;
        var second = first == 0 ? 0 : await ReadMember(text["new-order-second"]);
        if (second < 0)
            return;
        if (second == 0)
        {
            await Print(Party.Members[0].Name);
            await Say("new-order-leader");
        }
        else if (first == second)
            await RefuseWhat();
        else
        {
            SwapMembers(first, second);
            ClearParty();
            ShowParty();
        }
    }

    // Routine 6ff9
    private void SwapMembers(int first, int second)
    {
        Span<byte> kept = stackalloc byte[Ultima4Character.Length];
        Party.Members[first].Record.CopyTo(kept);
        Party.Members[second].Record.CopyTo(Party.Members[first].Record);
        kept.CopyTo(Party.Members[second].Record);
    }

    /// <summary>Uses up a gem to see the place from above (routine c41d).</summary>
    private async Task Peer()
    {
        await Say("peer");
        if (Party.Gems == 0)
        {
            await RefuseWhat();
            return;
        }
        await Say("peer-gem");
        Party.Gems--;
        await PeerFromAbove();
    }

    /// <summary>Shows the place until a key (routine c403). The view spell does the same.</summary>
    internal async Task PeerFromAbove()
    {
        Play(Ultima4Music.Vision);
        await (Party.Location < Ultima4Places.FirstDungeon ? ShowMap(true) : ShowLevel());
        Play(Ultima4Music.Resume);
    }

    /// <summary>A towne, or Britannia's cells around the party, from above (routine b9ef).</summary>
    private async Task ShowMap(bool marksParty)
    {
        var scene = Scene;
        Scene = Ultima4Scene.Picture;
        Report(new Ultima4ClearViewEvent());
        Report(new Ultima4PeerEvent([.. Cells], marksParty ? (Local.X, Local.Y) : null));
        Drain();
        await ReadKeyQuietly();
        Scene = scene;
    }

    /// <summary>
    /// A dungeon's level, written with the font's signs around the party in the middle (routine c23b). It follows open
    /// cells from there, over the level's joined edges.
    /// </summary>
    private async Task ShowLevel()
    {
        const int side = 22, middle = 11, depth = 150;
        const char partySign = (char)1;
        var scene = Scene;
        Scene = Ultima4Scene.Picture;
        Report(new Ultima4ClearViewEvent());
        var seen = new bool[side * side];
        var waiting = new (int Row, int Column, int X, int Y)[depth];
        waiting[0] = (middle, middle, Party.X, Party.Y);
        var count = 1;
        seen[Place(middle, middle)] = true;
        (Row, Column) = (middle, middle);
        PutSign(partySign, Ultima4TextEvent.PartyCell);
        do
        {
            var from = waiting[--count];
            for (var across = -1; across <= 1; across++)
                for (var down = -1; down <= 1; down++)
                {
                    (Row, Column) = (from.Row + down, from.Column + across);
                    if ((across, down) == (0, 0) || Row is < 1 or > side || Column is < 1 or > side || seen[Place(Row, Column)])
                        continue;
                    var (x, y) = (from.X + across & 7, from.Y + down & 7);
                    var kind = DungeonCell(x, y) >> 4;
                    PutSign(rules.PeerSign(kind), kind);
                    if (kind == 15)
                        continue;
                    waiting[count] = (Row, Column, x, y);
                    // The program's list starts over when it is full.
                    count = (count + 1) % depth;
                    seen[Place(Row, Column)] = true;
                }
        }
        while (count != 0);
        (Row, Column) = (WindowRow, WindowColumn);
        await WaitForKey();
        Scene = scene;
        redrawsDungeon = true;

        void PutSign(char sign, int cell) => Report(new Ultima4TextEvent(Row, Column, sign.ToString()) { MapCell = cell });

        static int Place(int row, int column) => (row - 1) * side + column - 1;
    }

    /// <summary>Saves the game in Britannia or a dungeon (routine 6f29). It goes on afterwards.</summary>
    private async Task Quit()
    {
        await Say("quit");
        PutNumber(Party.Moves, 1);
        await Say("quit-moves");
        var inDungeon = Party.Location is >= Ultima4Places.FirstDungeon and <= Ultima4Places.LastDungeon;
        if (Party.Location != 0 && !inDungeon)
        {
            await Say("quit-refused");
            return;
        }
        Play(Ultima4Music.Silence);
        files.Write(PartyFile, Party.ToFile());
        files.Write(ObjectsFile, Objects.ToFile());
        if (inDungeon)
            files.Write(SavedDungeonFile, Cells.AsSpan(0, 512));
        SaveAutomap();
        Play(Ultima4Music.Resume);
    }

    /// <summary>Turns the sounds off and on (routine 70ad).</summary>
    private async Task ToggleVolume()
    {
        await Say("volume");
        SoundOn = !SoundOn;
        await Say(SoundOn ? "volume-on" : "volume-off");
    }

    /// <summary>The virtues as numbers, which two keys with Alt and Ctrl show (routine 1c21).</summary>
    private void PrintKarma()
    {
        NewLine();
        for (var i = 0; i < Ultima4Party.Virtues; i++)
            PutNumber(Party.Karma[i], 2);
        NewLine();
    }
}

public sealed partial class Ultima4Rules
{
    /// <summary>The font's sign for a kind of dungeon cell seen through a gem (2ff2).</summary>
    internal char PeerSign(int kind) => (char)Word("peer-sign", kind);
}
