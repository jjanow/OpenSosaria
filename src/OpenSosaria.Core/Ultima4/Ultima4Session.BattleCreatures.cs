namespace OpenSosaria.Core;

/// <summary>The creatures' turns in a fight. See docs/re/ultima4/battle.md, "The creatures".</summary>
public sealed partial class Ultima4Session
{
    private const byte SpellCue = 9, CastCue = 10;

    /// <summary>All creatures act, and the round ends (routine 9f7b).</summary>
    private async Task RunCreatures()
    {
        const int farthest = 99;
        var field = Battlefield;
        Redraw();
        for (var i = Ultima4Battlefield.Creatures - 1; i >= 0; i--)
        {
            if (field.Tile[i] == 0)
                continue;
            if (!field.Asleep[i] || (Random.Next() & 7) == 0)
            {
                field.Asleep[i] = false;
                if (field.Tile[i] == Ultima4Creatures.Zorn)
                {
                    // It keeps magic from working while it is there.
                    (Aura, AuraTurns) = ((byte)'N', 2);
                    ShowParty();
                }
                else if (field.Tile[i] == Ultima4Creatures.Wisp && (Random.Next() & 7) == 0)
                    Teleport(i);
                var (nearest, distance) = (NoMember, farthest);
                for (var member = Party.Size - 1; member >= 0; member--)
                {
                    if (!Party.Members[member].IsAlive || field.MemberTile[member] == 0)
                        continue;
                    var away = Math.Abs(field.MemberX[member] - field.X[i]) + Math.Abs(field.MemberY[member] - field.Y[i]);
                    if (away < distance)
                        (nearest, distance) = (member, away);
                }
                if (nearest != NoMember)
                    await RunCreature(distance, nearest, i);
            }
            await BurnCreature(i);
        }
        RegainMagic();
        Party.Moves++;
        if (AuraTurns != 0 && --AuraTurns == 0)
            Aura = NoAura;
    }

    private void Teleport(int creature)
    {
        byte x, y;
        do
            (x, y) = ((byte)(Random.Next() % ViewSize), (byte)(Random.Next() % ViewSize));
        while (!CanStand(creature, x, y));
        (Battlefield.X[creature], Battlefield.Y[creature]) = (x, y);
    }

    /// <summary>What the cell does to a creature after its turn, even when it has just left or died.</summary>
    private async Task BurnCreature(int i)
    {
        var tile = Battlefield.Tile[i];
        switch (CellOrBeyond(Battlefield.X[i], Battlefield.Y[i]))
        {
            case Ultima4Tiles.PoisonField:
            case Ultima4Tiles.EnergyField when !PlaysAsProgram && tile is not Ultima4Creatures.LavaLizard and < Ultima4Creatures.Daemon:
            case Ultima4Tiles.FireField or Ultima4Tiles.Lava when tile is not Ultima4Creatures.LavaLizard and < Ultima4Creatures.Daemon:
                Sound(HarmCue);
                await HarmCreature((byte)(Random.Next() & 0x7F), NoMember, i);
                break;
            case Ultima4Tiles.SleepField when !Ultima4Creatures.IsUndead(tile) && Random.Next() <= Battlefield.HitPoints[i]:
                Battlefield.Asleep[i] = true;
                Sound(HarmCue);
                break;
        }
    }

    /// <summary>One creature's turn against the nearest character (routine 9cbc).</summary>
    private async Task RunCreature(int distance, int member, int creature)
    {
        const int mimicWakes = 5;
        var field = Battlefield;
        var tile = field.Tile[creature];
        var way = (X: Math.Sign(field.MemberX[member] - field.X[creature]), Y: Math.Sign(field.MemberY[member] - field.Y[creature]));
        var hides = false;
        if (tile == Ultima4Creatures.Mimic)
        {
            hides = distance >= mimicWakes;
            field.Shown[creature] = hides ? Ultima4Tiles.Chest : tile;
        }
        if (!hides && (Random.Next() & 3) == 0 && MissileOf(tile) is var missile and not 0 &&
            (missile != Ultima4Tiles.MagicBolt || Aura != 'N'))
        {
            await ShootAtParty(way, creature, missile);
            Redraw();
            return;
        }
        if ((Random.Next() & 3) == 0 && tile is Ultima4Creatures.Balron or Ultima4Creatures.Reaper && Aura != 'N')
        {
            PutPartyToSleep();
            return;
        }
        if (field.HitPoints[creature] < FleesBelow)
            way = (-way.X, -way.Y);
        else if (distance < 2)
        {
            if (tile == Ultima4Creatures.Gremlin)
                StealFood();
            else if (tile == Ultima4Creatures.Rogue)
                StealGold();
            await StrikeMember(member, creature);
            return;
        }
        if (tile is Ultima4Creatures.Mimic or Ultima4Creatures.Reaper)
            return;
        for (var tries = 2; tries > 0; tries--)
        {
            var (x, y) = (field.X[creature], field.Y[creature]);
            var (across, down) = (((byte)(x + way.X), y), (x, (byte)(y + way.Y)));
            if ((Random.Next() & 1) != 0 && way.X != 0 && await TryStep(across) is var first and not CreatureStep.Blocked)
            {
                await FinishStep(first, across);
                return;
            }
            if (way.Y != 0 && await TryStep(down) is var second and not CreatureStep.Blocked)
            {
                await FinishStep(second, down);
                return;
            }
            if (way.X != 0 && await TryStep(across) is var third and not CreatureStep.Blocked)
            {
                await FinishStep(third, across);
                return;
            }
            way.X = RandomSign();
            way.Y = RandomSign();
        }
        if (distance < 2)
            await StrikeMember(member, creature);

        async Task<CreatureStep> TryStep((byte X, byte Y) to) => await Jinxed(to.X, to.Y) ? CreatureStep.Fought :
            CanStand(creature, to.X, to.Y) ? CreatureStep.Free : CreatureStep.Blocked;

        async Task FinishStep(CreatureStep result, (byte X, byte Y) to)
        {
            if (result == CreatureStep.Fought)
                return;
            (field.PreviousX[creature], field.PreviousY[creature]) = (field.X[creature], field.Y[creature]);
            (field.X[creature], field.Y[creature]) = to;
            if (IsOnField(to.X, to.Y))
                RedrawBattle();
            else
                await CreatureFlees(creature);
        }
    }

    private enum CreatureStep { Blocked, Free, Fought }

    /// <summary>-1, 0 or 1 by the sign of a random byte.</summary>
    private int RandomSign() => Math.Sign((sbyte)Random.Next());

    /// <summary>What a creature shoots, or zero (routine 9a41).</summary>
    private byte MissileOf(byte tile) => tile switch
    {
        Ultima4Creatures.Reaper or Ultima4Creatures.Balron => (byte)((Random.Next() & 3) + Ultima4Tiles.PoisonField),
        Ultima4Creatures.Squid => Ultima4Tiles.EnergyField,
        Ultima4Creatures.Nixie or Ultima4Creatures.Troll => Ultima4Tiles.Missile,
        Ultima4Creatures.Serpent or Ultima4Creatures.Hydra or Ultima4Creatures.Dragon => Ultima4Tiles.Blast,
        Ultima4Creatures.Spider or Ultima4Creatures.Mimic or Ultima4Creatures.Python => Ultima4Tiles.PoisonField,
        Ultima4Creatures.Gazer => Ultima4Tiles.SleepField,
        Ultima4Creatures.Ettin or Ultima4Creatures.Cyclops => 0x37,
        Ultima4Creatures.LavaLizard => Ultima4Tiles.Lava,
        Ultima4Tiles.FirstPerson or Ultima4Tiles.LordBritish or Ultima4Creatures.Seahorse or Ultima4Creatures.Mage or
            Ultima4Creatures.Liche or Ultima4Creatures.Daemon => Ultima4Tiles.MagicBolt,
        _ => 0
    };

    /// <summary>Something flies from a creature until it meets a character or an obstacle (routine 978c).</summary>
    private async Task ShootAtParty((int X, int Y) way, int creature, byte missile)
    {
        Effect = missile;
        EffectAt = (Battlefield.X[creature], Battlefield.Y[creature]);
        Sound(HeavyCue, occasion: Ultima4Occasion.Missile);
        var member = NoMember;
        while (member == NoMember && MoveEffect(way))
        {
            RedrawBattle();
            member = MemberAtEffect();
        }
        if (member == NoMember)
        {
            if (Effect == Ultima4Tiles.Lava)
                View[CellIndex(EffectAt.X, EffectAt.Y)] = Ultima4Tiles.Lava;
            Effect = 0;
            return;
        }
        NewLine();
        await Print(Party.Members[member].Name);
        Put(' ');
        switch (missile)
        {
            case Ultima4Tiles.PoisonField:
                await Afflict("battle-poisoned", "battle-poison-failed", Ultima4Character.Poisoned);
                break;
            case Ultima4Tiles.SleepField:
                await Afflict("battle-slept", "battle-sleep-failed", Ultima4Character.Asleep);
                break;
            default:
                await Print(text[missile switch
                {
                    Ultima4Tiles.EnergyField => "battle-electrified",
                    Ultima4Tiles.FireField => "battle-fiery-hit",
                    Ultima4Tiles.Lava => "battle-lava-hit",
                    Ultima4Tiles.MagicBolt => "battle-magical-hit",
                    _ => "battle-hit"
                }]);
                await HarmMember(creature, member);
                break;
        }
        Effect = 0;
        ShowParty();

        async Task Afflict(string done, string failed, byte status)
        {
            await Print(text[done]);
            // Routine 9764
            InvertMember(member);
            RedrawBattle();
            Sound(StruckCue);
            InvertMember(member);
            Effect = 0;
            var character = Party.Members[member];
            if ((Random.Next() & 1) != 0 || character.Status != Ultima4Character.Good)
            {
                await Print(text[failed]);
                return;
            }
            character.Status = status;
            if (status == Ultima4Character.Asleep)
                Battlefield.MemberTile[member] = Ultima4Tiles.Body;
        }
    }

    /// <summary>The living character where something flies, or none (routine 9683).</summary>
    private int MemberAtEffect()
    {
        for (var i = Party.Size - 1; i >= 0; i--)
            if (Party.Members[i].IsAlive && Battlefield.MemberX[i] == EffectAt.X && Battlefield.MemberY[i] == EffectAt.Y)
                return i;
        return NoMember;
    }

    /// <summary>A creature's hit takes effect. True when the character dies (routine 96b9).</summary>
    private async Task<bool> HarmMember(int creature, int member)
    {
        InvertMember(member);
        RedrawBattle();
        Sound(StruckCue);
        Effect = 0;
        RedrawBattle();
        var harm = Remainder(Random.Next(), rules.CreatureHitPoints(Battlefield.Tile[creature]) >> 2);
        InvertMember(member);
        // The harm is a decimal number made from the two hexadecimal digits.
        var dies = Harm(member, (harm >> 4) * 10 + harm % 10);
        if (dies)
        {
            await Print(Party.Members[member].Name);
            await Print(text["battle-member-killed"]);
            RaiseKarma(Ultima4Virtue.Sacrifice, 1);
        }
        ShowParty();
        if (dies)
            await AnyoneActs();
        return dies;
    }

    /// <summary>A creature strikes a character next to it (routine 9be5).</summary>
    private async Task StrikeMember(int member, int creature)
    {
        EffectAt = (Battlefield.MemberX[member], Battlefield.MemberY[member]);
        Effect = Ultima4Tiles.Missile;
        RedrawBattle();
        Sound(SwingCue);
        Effect = 0;
        if (Aura == 'P' && (Random.Next() & 1) != 0 || Random.Next() <= rules.ArmourDefence(Party.Members[member].Armour))
            RedrawBattle();
        else
            await HarmMember(creature, member);
    }

    /// <summary>A balron or a reaper casts sleep on everybody.</summary>
    private void PutPartyToSleep()
    {
        Redraw();
        Report(new Ultima4InvertViewEvent());
        Sound(SpellCue, 0x80);
        Report(new Ultima4InvertViewEvent());
        for (var i = Party.Size - 1; i >= 0; i--)
        {
            if (Battlefield.MemberTile[i] == 0 || Party.Members[i].Status != Ultima4Character.Good || (Random.Next() & 1) == 0)
                continue;
            Party.Members[i].Status = Ultima4Character.Asleep;
            Battlefield.MemberTile[i] = Ultima4Tiles.Body;
        }
        ShowParty();
    }

    // Routine 9b6b
    private void StealFood()
    {
        const uint meal = 2500;
        Party.Food = Party.Food < meal ? 0 : Party.Food - meal;
        ShowParty();
        Sound(FleeCue, occasion: Ultima4Occasion.Theft);
    }

    // Routine 9ba6
    private void StealGold()
    {
        if ((Random.Next() & 3) != 0)
            return;
        Party.Gold = (ushort)Math.Max(Party.Gold - (Random.Next() & 0x3F), 0);
        ShowParty();
        Sound(FleeCue, occasion: Ultima4Occasion.Theft);
    }

    /// <summary>Under a jinx creatures fight whoever of their own is in the way (routine 9b03).</summary>
    private async Task<bool> Jinxed(byte x, byte y)
    {
        if (Aura != 'J' || CreatureAt(x, y) is var other && other < 0)
            return false;
        Effect = Ultima4Tiles.Blast;
        EffectAt = (x, y);
        RedrawBattle();
        Effect = 0;
        Sound(HarmCue);
        await HarmCreature((byte)(Random.Next() & 0x3F), NoMember, other);
        RedrawBattle();
        return true;
    }

    // Routine 9c56
    private async Task CreatureFlees(int creature)
    {
        var tile = Battlefield.Tile[creature];
        NewLine();
        await Print(NameOf(tile));
        await Print(text["battle-flees"]);
        if (IsInnocent(tile))
        {
            RaiseKarma(Ultima4Virtue.Compassion, 1);
            RaiseKarma(Ultima4Virtue.Justice, 1);
        }
        Sound(FleeCue, occasion: Ultima4Occasion.CreatureFlees);
        Battlefield.HitPoints[creature] = Battlefield.Tile[creature] = 0;
    }

    /// <summary>Whether a creature can go to a cell. Off the field only those that flee can (routine 98e4).</summary>
    private bool CanStand(int creature, byte x, byte y)
    {
        var field = Battlefield;
        var cell = CellOrBeyond(x, y);
        if (IsSlowed(cell))
            return false;
        if (!IsOnField(x, y))
            return field.HitPoints[creature] < FleesBelow;
        if (field.PreviousX[creature] == x && field.PreviousY[creature] == y && (Random.Next() & 3) != 0)
            return false;
        if (CreatureAt(x, y) >= 0)
            return false;
        for (var i = 0; i < Ultima4Battlefield.Members; i++)
            if (field.MemberTile[i] != 0 && field.MemberX[i] == x && field.MemberY[i] == y)
                return false;
        var isWater = cell < Ultima4Tiles.Waters;
        return field.Tile[creature] switch
        {
            < Ultima4Creatures.First => IsWalkable(cell),
            < Ultima4Creatures.Twister => isWater,
            // The program looks at the picture here, so an animated creature has the walk of the first picture only.
            _ => field.Shown[creature] switch
            {
                Ultima4Creatures.Insects or Ultima4Creatures.Twister or Ultima4Creatures.Bat or Ultima4Creatures.Daemon or
                    Ultima4Creatures.Dragon or Ultima4Creatures.Balron => isWater || IsWalkable(cell),
                Ultima4Creatures.Ghost or Ultima4Creatures.Zorn => !isWater && cell != Ultima4Tiles.EnergyField,
                _ => IsWalkable(cell)
            }
        };
    }

    /// <summary>
    /// A cell of the field. For a step off its edge the program reads on in memory all the same: the next row's first
    /// cell to the right, the end of the file and the creatures' last places below. Rough ground there can hold back a
    /// creature that flees.
    /// </summary>
    private byte CellOrBeyond(byte x, byte y)
    {
        const int lastColumn = byte.MaxValue, trigger = 8;
        var place = CellIndex(x, y);
        if (place < View.Length)
            return View[place];
        place -= View.Length;
        if (place < fieldTail.Length)
            return fieldTail[place];
        place -= fieldTail.Length;
        if (place < Ultima4Battlefield.Creatures)
            return Battlefield.PreviousX[place];
        return x == lastColumn && y == 1 ? RoomTriggers[trigger] : (byte)0;
    }
}
