namespace OpenSosaria.Core;

/// <summary>The creatures' half of a combat round. See docs/re/ultima3/combat.md.</summary>
public sealed partial class Ultima3Session
{
    private const byte ManOWarTile = 14, SerpentTile = 13, WizardTile = 22, DaemonTile = 27, PincherTile = 28,
        DragonTile = 29, BalronTile = 30;
    /// <summary>The distance reported when no step towards a member is open.</summary>
    private const byte NoPath = 0xFF;

    /// <summary>The member a creature turns to, and the step that brings it nearer.</summary>
    private readonly record struct Pursuit(byte Distance, int Member, sbyte StepX, sbyte StepY, byte X, byte Y);

    private async Task RunCreatures()
    {
        if (negatedTurns != 0)
        {
            negatedTurns--;
            return;
        }
        foreach (var creature in Field.Creatures)
            if (creature.HitPoints != 0)
                await RunCreature(creature);
    }

    private async Task RunCreature(Ultima3Combatant creature)
    {
        var pursuit = Pursue(creature);
        if (pursuit.Distance == 0)
        {
            await StrikeMember(pursuit.Member, StrikeMark);
            return;
        }
        if (pursuit.Member >= 0 && Random.Next(ByteRange) < HalfRange && Foe == DragonTile)
        {
            await SpitFire(creature, pursuit);
            return;
        }
        if (Random.Next(0xC0) >= HalfRange)
        {
            if (Foe is SerpentTile or ManOWarTile or WizardTile or DaemonTile or DragonTile or BalronTile)
            {
                // Magic reaches any healthy member, however far away. A poisoned one is never chosen.
                var member = Random.Next(ByteRange) & 3;
                if (Party.Members[member].Status == Ultima3Character.Good)
                {
                    Report(new Ultima3InvertViewEvent());
                    Sound(Transition, Tone(0x40, 0x40), Ultima3Occasion.FoeSpell);
                    Report(new Ultima3InvertViewEvent());
                    await StrikeMember(member, SpellMark);
                    return;
                }
            }
        }
        // When Lord British has no open step the original moves him to a place left over in memory. He stays here.
        if (pursuit.Distance != NoPath)
            MoveCreature(creature, pursuit.X, pursuit.Y);
    }

    /// <summary>
    /// Looks at the members in order. The first one next to the creature, diagonals included, is attacked. Otherwise the
    /// nearest one that a step is open towards is followed, the last of equals winning.
    /// </summary>
    private Pursuit Pursue(Ultima3Combatant creature)
    {
        var best = new Pursuit(NoPath, -1, 0, 0, 0, 0);
        for (var i = 0; i == 0 || i < Party.Size; i++)
        {
            if (!Party.Members[i].IsActive)
                continue;
            var dx = (sbyte)(Field.Members[i].X - creature.X);
            var dy = (sbyte)(Field.Members[i].Y - creature.Y);
            var (across, down) = (Math.Abs((int)dx), Math.Abs((int)dy));
            if ((across | down) <= 1)
                return new(0, i, 0, 0, 0, 0);
            if (across + down > best.Distance)
                continue;
            var (stepX, stepY) = ((sbyte)Math.Sign(dx), (sbyte)Math.Sign(dy));
            var (x, y) = ((byte)(creature.X + stepX), (byte)(creature.Y + stepY));
            if (CreatureMayEnter(x, y)) { }
            else if (CreatureMayEnter(creature.X, y))
                x = creature.X;
            else if (CreatureMayEnter(x, creature.Y))
                y = creature.Y;
            else
                continue;
            best = new((byte)(across + down), i, stepX, stepY, x, y);
        }
        return best;
    }

    private bool CreatureMayEnter(byte x, byte y)
    {
        var tile = Field[x, y];
        var open = Foe is >= FrigateTile and < FirstLandFoe ? tile == WaterTile : IsOpenGround(tile);
        return open && Field.CreatureAt(x, y) < 0;
    }

    private void MoveCreature(Ultima3Combatant creature, byte x, byte y)
    {
        Field[creature.X, creature.Y] = creature.Ground;
        (creature.X, creature.Y, creature.Ground) = (x, y, Field[x, y]);
        Field[x, y] = Foe;
        DrawField();
    }

    /// <summary>A dragon's fire flies on in the direction of its step and hurts the first member it meets.</summary>
    private async Task SpitFire(Ultima3Combatant dragon, Pursuit pursuit)
    {
        Sound(Shot, occasion: Ultima3Occasion.DragonFire);
        var (x, y) = (dragon.X, dragon.Y);
        while (true)
        {
            x = (byte)(x + pursuit.StepX);
            y = (byte)(y + pursuit.StepY);
            if (!Ultima3Battlefield.Contains(x, y))
                break;
            var target = -1;
            for (var i = Party.Size - 1; i >= 0 && target < 0; i--)
                if (Field.Members[i].X == x && Field.Members[i].Y == y)
                    target = i;
            if (target >= 0)
            {
                await WoundMember(target, StrikeMark);
                break;
            }
            ShowMark(x, y, StrikeMark);
        }
        DrawField();
    }

    private async Task StrikeMember(int member, byte mark)
    {
        if (Foe is ManOWarTile or BalronTile or PincherTile)
            Poison(member);
        else if (Foe == ThiefTile)
            Pilfer(member);
        PrintMember(member);
        Sound(Lava, occasion: Ultima3Occasion.Swing);
        var armour = Party.Members[member].Armour[0];
        // Armour widens the roll that 8 or more turns aside. In the Exodus castle only the exotic suit counts.
        if (FightsInExodusCastle && armour != ExoticArmour || Random.Next((byte)(armour + 16)) < 8)
        {
            Print(text["combat-creature-hit"]);
            await WoundMember(member, mark);
        }
        else
            Print(text["combat-creature-missed"]);
    }

    private void PrintMember(int member)
    {
        Print(text["combat-player"]);
        Write(((char)('1' + member)).ToString());
    }

    private void Poison(int member)
    {
        if ((Random.Next(ByteRange) & 3) != 0 || Party.Members[member].Status != Ultima3Character.Good)
            return;
        Party.Members[member].Status = Ultima3Character.Poisoned;
        PrintMember(member);
        Print(text["combat-poisoned"]);
        Sound(Escaped, occasion: Ultima3Occasion.Swing);
        ReportStatus();
    }

    /// <summary>A thief takes one weapon or piece of armour that is owned but not in use.</summary>
    private void Pilfer(int member)
    {
        var weapons = Random.Next(ByteRange) < HalfRange;
        var owned = weapons ? Party.Members[member].Weapons : Party.Members[member].Armour;
        var item = Random.Next((byte)owned.Length);
        if (item == 0 || item == owned[0] || owned[item] == 0)
            return;
        owned[item] = Decrease(owned[item], 1);
        PrintMember(member);
        Print(text["combat-pilfered"]);
        Sound(Escaped, occasion: Ultima3Occasion.Swing);
    }

    private async Task WoundMember(int member, byte mark)
    {
        var record = Party.Members[member];
        // The limit adds an eighth of the foe's strength to the first two digits of the maximum hit points.
        var limit = (byte)((rules.FoeStrength[Foe % Ultima3Rules.FoeKinds] >> 3) + (record.MaximumHitPoints >> 8) | 1);
        Damage(record, PackDecimal((byte)(Random.Next(limit) + 1)));
        // Deeper places hurt more: 10 in a dungeon, 20 in a towne, 30 in a castle or Ambrosia.
        Damage(record, (byte)(((byte)combatPlace & 3) << 4));
        Report(new Ultima3FlashMemberEvent(member));
        var figure = Field.Members[member];
        ShowMark(figure.X, figure.Y, mark);
        Sound(Blast);
        DrawField();
        Report(new Ultima3FlashMemberEvent(member));
        if (record.Status == Ultima3Character.Dead)
        {
            Field[figure.X, figure.Y] = figure.Ground;
            figure.X = figure.Y = Ultima3Battlefield.OffField;
            Print(text["combat-member-killed"]);
            await HaltWhenAllAreOut();
        }
        ReportStatus();
    }
}
