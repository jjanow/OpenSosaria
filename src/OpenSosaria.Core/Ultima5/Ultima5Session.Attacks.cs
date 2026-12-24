namespace OpenSosaria.Core;

/// <summary>Hits, damage and what comes of it, for weapons, foes and spells. See docs/re/ultima5/battle.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>What a hit or a spell depends on.</summary>
    internal enum AbilityKind { Intelligence, Evasion, Strength }

    /// <summary>
    /// An ability of one in a fight (routine b672, with b62a). Those who sleep, mimics and foes in a stopped time evade nothing: theirs is 1.
    /// </summary>
    internal int Ability(AbilityKind kind, int index)
    {
        var actor = Actor(index);
        return kind switch
        {
            AbilityKind.Evasion when State.Aura == TimeStop && actor.IsFoe || actor.Number == Ultima5Foe.Mimic || actor.Is(Ultima5ActorFlags.Asleep) => 1,
            AbilityKind.Evasion => actor.Dexterity,
            AbilityKind.Intelligence => actor.IsFoe ? rules.Foe(actor.Number).Intelligence : State.Character(actor.Number).Intelligence,
            _ => actor.IsFoe ? rules.Foe(actor.Number).Strength : State.Character(actor.Number).Strength
        };
    }

    /// <summary>
    /// What an attacker hits with: strength for blunt weapons and for some foes, else dexterity. The program has no rule for a charmed foe that the
    /// player commands; it takes the number it worked out last, which is how well the target evades. Ours uses the foe's own.
    /// </summary>
    private int SkillWith(byte attack, int attacker, int evasion)
    {
        var actor = Actor(attacker);
        if (actor.IsFoe && attack != 0 && rules.PlaysAsProgram)
            return evasion;
        var isBlunt = actor.IsFoe ? rules.Foe(actor.Number).Is(Ultima5FoeTraits.Bludgeons) :
            attack != Ultima5Attack.BareHands && rules.IsBlunt(attack);
        return Ability(isBlunt ? AbilityKind.Strength : AbilityKind.Evasion, attacker);
    }

    /// <summary>
    /// Whether an attack hits (routine b766): a number from 1 to 30 must reach half of 30 plus the target's dexterity less the attacker's skill. Spells
    /// compare intelligence instead. The great swords and several spells never miss.
    /// </summary>
    /// <param name="attack">The weapon or spell, or 0 for a foe's own attack.</param>
    internal bool Hits(byte attack, int attacker, int target)
    {
        int defence, skill;
        if (SpellPower == 0)
        {
            if (attack is Ultima5Attack.GlassSword or Ultima5Attack.SwordOfChaos or Ultima5Attack.JewelledSword)
                return true;
            defence = Ability(AbilityKind.Evasion, target);
            skill = SkillWith(attack, attacker, defence);
        }
        else
        {
            if (attack is >= 0x2A and <= Ultima5Attack.Fireball or Ultima5Attack.PoisonField)
                return true;
            defence = Ability(AbilityKind.Intelligence, target);
            skill = Ability(AbilityKind.Intelligence, attacker);
        }
        return (defence - skill + 30) / 2 <= Roll30();
    }

    /// <summary>
    /// Whether one withstands a spell, by both intelligences (routine e1e0). Nothing withstands magic missiles, fireballs and the fields.
    /// </summary>
    /// <param name="spell">Its number as an attack, or 0.</param>
    internal bool Resists(int spell, int target, int caster)
    {
        if (spell is Ultima5Attack.MagicMissile or Ultima5Attack.Fireball or >= Ultima5Attack.PoisonField)
            return false;
        return Roll30() < (Ability(AbilityKind.Intelligence, target) - Ability(AbilityKind.Intelligence, caster) + 30) / 2;
    }

    /// <summary>
    /// The points that a hit takes: a foe's full damage, or a random part of a weapon's, less a random part of the armour (routine b540). A glass sword breaks.
    /// The program takes it off the member whose place in the party is the attacker's number in the fight, which is another one when a member before is dead.
    /// </summary>
    internal int DamageOf(int target, int attacker)
    {
        int damage;
        if (Actor(attacker).IsFoe)
            damage = rules.Foe(Actor(attacker).Number).Damage;
        else
            switch (AttackInUse)
            {
                case Ultima5Attack.GlassSword:
                    PrintText("sword-shattered");
                    TakeOff(Ultima5Attack.GlassSword, rules.PlaysAsProgram ? attacker : Actor(attacker).Number);
                    damage = Ultima5Attack.Kills;
                    break;
                case Ultima5Attack.JewelledSword:
                    damage = 0;
                    break;
                case Ultima5Attack.BareHands:
                    damage = 1;
                    break;
                default:
                    damage = rules.Attack(AttackInUse).Damage;
                    if (damage is > 1 and not Ultima5Attack.Kills)
                        damage = Random.Next(damage, 1);
                    break;
            }
        if (damage == Ultima5Attack.Kills)
            return damage;
        int number = Actor(target).Number;
        var armour = Actor(target).IsFoe ? rules.Foe(number).Armour : rules.PlaysAsProgram ? State.Character(number).Armour : ProtectionOf(number);
        return armour == 0 ? damage : damage - Random.Next(armour, 1);
    }

    /// <summary>
    /// One loses hit points and may die (routine b804). A foe's body stays, turns into a chest or disappears. A slime that lives divides, a gazer
    /// becomes insects, and a Shadowlord vanishes. Spells call this after they have found their target.
    /// </summary>
    /// <param name="points"><see cref="Ultima5Attack.Kills"/> always kills.</param>
    /// <returns>The experience it is worth, for <see cref="AddExperience"/>.</returns>
    internal int Damage(int points, int index)
    {
        var actor = Actor(index);
        if (points < 1)
            (Outcome, points) = (OutcomeGrazed, 0);
        if (actor.IsMember)
        {
            HurtMember(points, actor);
            return 0;
        }
        var foe = rules.Foe(actor.Number);
        if (foe.Is(Ultima5FoeTraits.Undead) && IsMagicAttack == 0)
            points /= 2;
        if (foe.Is(Ultima5FoeTraits.Invulnerable))
            points = 0;
        actor.HitPoints = (byte)Math.Max(actor.HitPoints - points, 0);
        if (actor.HitPoints == 0 || points == Ultima5Attack.Kills)
        {
            KillFoe(index, foe);
            return (foe.HitPoints >> 2) + 1;
        }
        if (foe.Is(Ultima5FoeTraits.Divides))
            DivideFoe(index);
        return 0;
    }

    private void HurtMember(int points, Ultima5Actor actor)
    {
        var character = State.Character(actor.Number);
        character.HitPoints -= (short)points;
        if (character.HitPoints < 1 || points == Ultima5Attack.Kills)
        {
            character.HitPoints = 0;
            character.Status = Ultima5Character.Dead;
            actor.Set(Ultima5ActorFlags.Gone);
            var thing = State.Object(actor.Thing);
            thing.Tile = thing.Shown = DeadMemberTile;
            if (actor.Number == State.ActivePlayer)
                State.ActivePlayer = None;
        }
        ShowParty();
    }

    private void KillFoe(int index, Ultima5Foe foe)
    {
        const byte rubble = 0x4C, trapped = 0x80;
        var actor = Actor(index);
        var thing = State.Object(actor.Thing);
        (int x, int y) = (actor.X, actor.Y);
        ref var cell = ref State.Cell(y, x);
        actor.Flags = Ultima5ActorFlags.Gone;
        actor.HitPoints = 0;
        if (foe.Is(Ultima5FoeTraits.Vanishes))
        {
            ShowActor(index);
            PrintText("vanishes");
            Outcome = OutcomeVanished;
            thing.Tile = thing.Shown = NothingTile;
            DissolveTile(y, x, cell);
            RemoveActor(index);
            FreeCharmed();
        }
        else if (foe.Is(Ultima5FoeTraits.LeavesNothing))
            RemoveActor(index);
        else if (actor.Number == Ultima5Foe.Gazer)
        {
            thing.Tile = thing.Shown = DeadFoeTile;
            PlaceFoe(Ultima5Foe.InsectSwarm, x, y);
            Redraw();
        }
        else if (actor.Number == Ultima5Foe.Gargoyle)
        {
            cell = rubble;
            RemoveActor(index);
        }
        else if (cell is PoolTile or < 4)
            RemoveActor(index);
        else if (foe.Treasure < Roll30())
            thing.Tile = thing.Shown = DeadFoeTile;
        else
        {
            thing.Tile = thing.Shown = ChestTile;
            thing.Quality = foe.Treasure;
            if (Roll30() < foe.Treasure)
                thing.Quality |= trapped;
        }
    }

    /// <summary>A second one with the same hit points comes up beside it, if one of eight tries finds room.</summary>
    private void DivideFoe(int index)
    {
        const int tries = 8;
        var actor = Actor(index);
        for (var i = 0; i < tries; i++)
        {
            PickNeighbour(actor.Y, actor.X);
            var tile = State.Object(actor.Thing).Tile;
            if (!CanStandInFight(State.StepY, State.StepX, tile) ||
                PlaceFoe(tile - Ultima5Foe.FirstTile >> 2, State.StepX, State.StepY) is not (>= 0 and var other))
                continue;
            Actor(other).HitPoints = actor.HitPoints;
            ShowActor(index);
            PrintText("divides");
            return;
        }
    }

    /// <summary>A member who killed gains experience, up to 9999.</summary>
    internal void AddExperience(int index, int points)
    {
        const int most = 9999;
        var character = State.Character(Actor(index).Number);
        character.Experience = (ushort)Math.Min((short)character.Experience + points, most);
    }

    /// <summary>A member who is well is poisoned. All others lose up to 20 points (routine bb4a).</summary>
    /// <param name="attacker">Who gains the experience, or -1.</param>
    internal void PoisonActor(int attacker, int target)
    {
        const int most = 20;
        var actor = Actor(target);
        if (!actor.IsMember || State.Character(actor.Number).Status != Ultima5Character.Good)
        {
            var experience = Damage(Random.Next(most), target);
            if (attacker >= 0 && Actor(attacker).IsMember)
                AddExperience(attacker, experience);
            return;
        }
        State.Character(actor.Number).Status = Ultima5Character.Poisoned;
        Print(State.Character(actor.Number).Name);
        PrintText("is-poisoned");
        Outcome = OutcomePoisoned;
        PartyChanged = true;
    }

    /// <summary>
    /// What a hit does (routine bbda): the poison of spiders and the like three times in four, a gazer's sleep, the effect of a spell's field, or damage.
    /// </summary>
    internal void Strike(int attacker, int target)
    {
        var actor = Actor(attacker);
        var victim = Actor(target);
        var isFoe = !actor.IsMember;
        if (isFoe && rules.Foe(actor.Number).Is(Ultima5FoeTraits.Venomous | Ultima5FoeTraits.Diseased) && Random.Next(3) != 0)
        {
            PoisonActor(attacker, target);
            return;
        }
        if (isFoe && actor.Number == Ultima5Foe.Gazer && !victim.Is(Ultima5ActorFlags.Asleep) ||
            IsMagicAttack != 0 && AttackInUse == Ultima5Attack.SleepField)
        {
            PutToSleep(target);
            return;
        }
        if (IsMagicAttack != 0 && AttackInUse == Ultima5Attack.PoisonField)
        {
            PoisonActor(attacker, target);
            return;
        }
        var damage = DamageOf(target, attacker);
        if (damage < 0 && victim.IsMember)
        {
            Outcome = OutcomeGrazed;
            return;
        }
        var experience = Damage(damage, target);
        if (!isFoe)
            AddExperience(attacker, experience);
    }

    /// <summary>What the cell does to one at the end of its turn: swamp, lava, fires and the fields of spells (routine bdae).</summary>
    internal void SufferField(int index)
    {
        const byte swamp = 4, lava = 0x8F, fireplace = 0xBC, firstCreature = 0x80;
        var actor = Actor(index);
        var harm = State.Cell(actor.Y, actor.X) switch
        {
            lava or fireplace => FireFieldTile,
            swamp => PoisonFieldTile,
            _ => (byte)0
        };
        for (var i = 0; i < Ultima5Object.Count && harm == 0; i++)
        {
            var thing = State.Object(i);
            if (i != actor.Thing && thing.X == actor.X && thing.Y == actor.Y && thing.Tile is FireFieldTile or PoisonFieldTile or SleepFieldTile)
                harm = thing.Tile;
        }
        switch (harm)
        {
            case PoisonFieldTile when State.Object(actor.Thing).Tile < firstCreature:
                PoisonActor(-1, index);
                FlashObject(index);
                break;
            case FireFieldTile:
                FlashObject(index);
                Damage(Random.Next(10), index);
                ShowWound(-1, index);
                PartyChanged = true;
                break;
            case SleepFieldTile:
                PutToSleep(index);
                break;
        }
    }

    /// <summary>The name of one in a fight (routine e274).</summary>
    internal void ShowActor(int index) =>
        Print(Actor(index).IsMember ? State.Character(Actor(index).Number).Name : text["foe", Actor(index).Number]);

    /// <summary>A weapon missed its target, or a spell failed (routine e2b2).</summary>
    internal void ShowMiss(int target)
    {
        if (SpellPower == 0)
        {
            ShowActor(target);
            PrintText("fight-missed");
        }
        else
            PrintText("spell-failed");
    }

    /// <summary>Tells what the last hit did, by <see cref="Outcome"/> and the hit points that are left (routine e4f2). A corpser drags a member under.</summary>
    /// <param name="attacker">Who hit, or -1 for a field.</param>
    internal void ShowWound(int attacker, int target)
    {
        var actor = Actor(target);
        var flags = actor.Flags;
        Outcome &= unchecked((byte)~OutcomeKilled);
        if ((Outcome & OutcomeGrazed) != 0)
        {
            ShowActor(target);
            PrintText("grazed");
            SoundLeaving();
        }
        if ((Outcome & (OutcomeGrazed | OutcomeVanished)) != 0)
        {
            Outcome &= unchecked((byte)~(OutcomeGrazed | OutcomeVanished));
            return;
        }
        if (actor.IsFree || actor.Is(Ultima5ActorFlags.Gone))
        {
            ShowActor(target);
            PrintText("killed");
            Outcome |= OutcomeKilled;
        }
        else if ((Outcome & OutcomeSlept) != 0)
        {
            ShowActor(target);
            PrintText("slept");
        }
        else if ((Outcome & OutcomePoisoned) == 0)
        {
            ShowActor(target);
            if (!actor.IsMember)
                PrintText($"wounded-{JudgeWounds(target)}");
            else if (attacker >= 0 && Actor(attacker).Number == Ultima5Foe.Corpser)
            {
                PrintText("dragged-under");
                SoundLeaving();
                actor.Set(Ultima5ActorFlags.Swallowed);
                State.Object(actor.Thing).Shown = 0;
                Watch(4);
            }
            else
                PrintText("hit");
        }
        if (flags.HasFlag(Ultima5ActorFlags.Member))
        {
            ShowParty();
            Redraw();
        }
        Outcome &= unchecked((byte)~(OutcomeSlept | OutcomePoisoned));
    }
}
