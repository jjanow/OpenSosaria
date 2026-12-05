using System.Globalization;
using static OpenSosaria.Core.Ultima1MondainText;

namespace OpenSosaria.Core;

public sealed partial class Ultima1MondainEncounter
{
    private const byte TargetMarker = 2;
    private const int BatThreshold = 500;
    private const int WizardBehavior = 20;
    private const int FallenBehavior = 30;
    private const int BatBehavior = 40;

    /// <summary>Attacks in a cardinal direction using a DOS directional attack shortcut.</summary>
    public void AttackShortcut(OverworldAction direction)
    {
        var step = DirectionStep(direction);
        BeginCommand();
        if (StartAttack())
        {
            messages.Add(DirectionName(direction));
            AttackWithWeapon(step);
        }
        FinishTurn();
    }

    /// <summary>Completes Attack or directional Cast. A null key or Wait cancels the direction.</summary>
    public void ChooseDirection(OverworldAction? direction)
    {
        var command = directionCommand ?? throw new InvalidOperationException("The chamber direction prompt is closed.");
        var cardinal = direction is { } key && key != OverworldAction.Wait;
        var step = cardinal ? DirectionStep(direction!.Value) : default;
        directionCommand = null;
        Animate();

        if (cardinal)
        {
            messages.Add(DirectionName(direction!.Value));
            if (command == Ultima1MondainCommand.Attack)
                AttackWithWeapon(step);
            else
                CastDirected(step);
        }
        else
        {
            Reject(InvalidDirection);
            if (command == Ultima1MondainCommand.Cast && Character.SpellIndex == Ultima1Spell.MagicMissile)
                Say(SpellFailed);
        }
        FinishTurn();
    }

    private bool StartAttack()
    {
        var weapon = Character.WeaponIndex;
        awakeFlag = 1;
        var label = Read(Attack) + (weapon < rules.AttackWeapons.Length ? rules.AttackWeapons[weapon] : string.Empty);
        if (weapon >= rules.WeaponRanges.Length || rules.WeaponRanges[weapon] == 0)
        {
            messages.Add(label + Read(UnavailableWeapon));
            PlayRejectionSound = Character.SoundEnabled;
            return false;
        }
        messages.Add(label + Read(DirectionPrompt));
        return true;
    }

    private void AttackWithWeapon((int X, int Y) step)
    {
        var weapon = Character.WeaponIndex;
        var damage = random.RollChamberDamage(unchecked((ushort)((short)Character.Strength + 3 * weapon)));
        Shoot(step, rules.WeaponRanges[weapon], (short)Character.Agility + 50, damage);
    }

    private void Shoot((int X, int Y) step, int range, int accuracy, int damage)
    {
        var (x, y) = Position;
        for (var distance = 0; distance < range; distance++)
        {
            x += step.X;
            y += step.Y;
            var cell = (X: x, Y: y);
            var index = Index(cell);
            var tile = ReadSpellCell(index);
            var target = tile == TargetMarker || (tile == Empty && cell == MondainPosition);
            if (target)
            {
                if (random.Roll(1, 100) <= accuracy)
                {
                    MondainHitPoints = unchecked((short)(MondainHitPoints - damage));
                    messages.Add(Read(HitMondain) + damage.ToString(CultureInfo.InvariantCulture) + Read(Damage));
                    return;
                }
                break;
            }
            if (x <= 0 || x >= Width || y <= 0 || y >= Height)
                break;
        }
        Say(Missed);
    }

    private bool StartCast()
    {
        var spell = Character.SpellIndex;
        if (spell >= Ultima1DosSave.SpellCount)
        {
            Reject(SpellFailed);
            return false;
        }

        messages.Add(Read(Cast) + text.ReadName(Ultima1NameList.Spells, spell));
        var charges = Character.GetSpellQuantity(spell);
        if (charges == 0)
        {
            Reject(SpellExhausted);
            return false;
        }
        if (spell != Ultima1Spell.Prayer)
            Character = Character.WithSpellQuantity(spell, (ushort)(charges - 1));

        switch (spell)
        {
            case Ultima1Spell.MagicMissile or Ultima1Spell.Create or Ultima1Spell.Destroy:
                messages[^1] += Read(DirectionPrompt);
                return true;
            case Ultima1Spell.Blink:
                if (CanCast() is true)
                    Blink();
                break;
            case Ultima1Spell.Kill:
                if (CanCast() is true)
                {
                    if (DistanceToMondain() >= 7)
                        Reject(SpellFailed);
                    else
                        pendingDecisions.Add(Ultima1MondainDecision.KillSpell); // [U] Manual destroys the target; DOS strengthens it.
                }
                break;
            default:
                Reject(SpellFailed);
                break;
        }
        return false;
    }

    private bool? CanCast()
    {
        var roll = random.Roll(1, 249);
        if (Character.ClassIndex == Ultima1Class.Cleric)
            return true;

        var intelligence = roll < (short)Character.Intelligence + 160;
        var wisdom = roll < (short)Character.Wisdom + 160;
        if (intelligence != wisdom)
        {
            pendingDecisions.Add(Ultima1MondainDecision.CastingAttribute); // [U] DOS reads Intelligence; the reference card credits Wisdom.
            return null;
        }
        if (!intelligence)
            Reject(SpellFailed);
        return intelligence;
    }

    private void CastDirected((int X, int Y) step)
    {
        if (CanCast() is not true)
            return;

        if (Character.SpellIndex == Ultima1Spell.MagicMissile)
        {
            if (DistanceToMondain() >= 7)
                Reject(SpellFailed);
            else
            {
                var damage = random.RollChamberDamage(Character.Intelligence);
                damage = Character.WeaponIndex switch
                {
                    Ultima1Weapon.Amulet => damage * 3 / 2,
                    Ultima1Weapon.Wand => damage * 2,
                    Ultima1Weapon.Staff or Ultima1Weapon.Triangle => damage * 3,
                    _ => damage
                };
                Shoot(step, 5, 500, damage);
            }
            return;
        }

        var target = (X: Position.X + step.X, Y: Position.Y + step.Y);
        var index = Index(target);
        var tile = ReadSpellCell(index);
        var replacement = Character.SpellIndex switch
        {
            Ultima1Spell.Create when tile == Empty && target.X != MondainPosition.X && target.Y != MondainPosition.Y => Barrier,
            Ultima1Spell.Destroy when tile == Barrier => Empty,
            _ => (byte?)null
        };
        if (replacement is not { } value)
        {
            Reject(SpellFailed);
            return;
        }
        WriteSpellCell(index, value);
        Say(SpellDone);
    }

    private int ReadSpellCell(int index)
    {
        // Shots and barrier spells sample the DOS column-major index before considering chamber edges.
        if (index >= 0 && index < chamber.Length)
            return chamber[index];
        if (index >= -Height && index < -4)
            return graphicsLengthBytes[index + Height];
        if (index == chamber.Length)
            return outsideMapPadding;

        var adjacent = index < 0 ? index : index - chamber.Length;
        var word = adjacent switch
        {
            -4 or -3 => gemFrame,
            -2 or -1 => gemStep,
            1 or 2 => mondainForm,
            3 or 4 => mondainFrameOffset,
            5 or 6 => mondainBehavior,
            7 or 8 => awakeFlag,
            _ => -1
        };
        return (word >> (IsHighByte(adjacent) ? 8 : 0)) & 255;
    }

    private void WriteSpellCell(int index, byte value)
    {
        if (index >= 0 && index < chamber.Length)
            chamber[index] = value;
        else if (index >= -Height && index < -4)
            graphicsLengthBytes[index + Height] = value;
        else if (index == chamber.Length)
            outsideMapPadding = value;
        else
        {
            var adjacent = index < 0 ? index : index - chamber.Length;
            var high = IsHighByte(adjacent);
            switch (adjacent)
            {
                case -4 or -3: gemFrame = WithByte(gemFrame, high, value); break;
                case -2 or -1: gemStep = WithByte(gemStep, high, value); break;
                case 1 or 2: mondainForm = WithByte(mondainForm, high, value); break;
                case 3 or 4: mondainFrameOffset = WithByte(mondainFrameOffset, high, value); break;
                case 5 or 6: mondainBehavior = WithByte(mondainBehavior, high, value); break;
                case 7 or 8: awakeFlag = WithByte(awakeFlag, high, value); break;
            }
        }
    }

    private static bool IsHighByte(int adjacent) => (adjacent & 1) == (adjacent < 0 ? 1 : 0);

    private static short WithByte(int word, bool high, byte value) =>
        unchecked((short)(high ? (word & 0x00ff) | value << 8 : (word & 0xff00) | value));

    private void Blink()
    {
        if (!chamber.Contains(Empty))
        {
            Reject(SpellFailed);
            return;
        }

        (int X, int Y) target;
        do
        {
            target = (random.Roll(1, 255) % Width, random.Roll(1, 255) % Height);
        }
        while (Tile(target) != Empty);
        MovePlayer(target);
        Say(SpellDone);
    }

    private void UpdateMondain()
    {
        if (MondainAwake && fieldPhase < 0 && random.Roll(1, 200) < 36)
            PlaceField();

        if (MondainHitPoints > BatThreshold)
        {
            mondainForm = WizardFrame;
            mondainBehavior = WizardBehavior;
        }
        else if (MondainHitPoints > 0 && mondainForm != BatFrame)
        {
            mondainForm = BatFrame;
            mondainBehavior = BatBehavior;
            mondainFrameOffset = 0;
        }
        else if (MondainHitPoints <= 0 && mondainBehavior != FallenBehavior)
        {
            mondainForm = FallenFrame;
            mondainBehavior = FallenBehavior;
            mondainFrameOffset = 0;
            Say(MondainFallen);
            if (GemDestroyed)
                victory = true;
            else
                Say(StillAlive);
        }
    }

    private void PlaceField()
    {
        for (var i = 0; i < 100; i++)
        {
            var x = (random.Roll(1, 255) + random.Roll(1, 255)) % Width;
            var y = (random.Roll(1, 255) + random.Roll(1, 255)) % Height;
            if (Tile((x, y)) != Empty)
                continue;

            if (x != Position.X && x != MondainPosition.X && y != Position.Y && y != MondainPosition.Y)
            {
                fieldPosition = (x, y);
                chamber[Index(fieldPosition)] = Lightning;
                fieldPhase = 0;
                fieldFrame = Lightning;
            }
            break;
        }
    }

    private void MondainTurn()
    {
        if (!MondainAwake)
        {
            if (random.Roll(1, 200) < 17)
                Say(Chant);
            return;
        }
        if (mondainForm == FallenFrame)
        {
            MondainHitPoints = unchecked((short)(MondainHitPoints + 25));
            return;
        }

        var distance = DistanceToMondain();
        if (mondainBehavior == WizardBehavior && distance == 1)
        {
            EnemyMelee();
            return;
        }
        if (distance < 7 && random.Roll(1, 255) < 128 && mondainBehavior == WizardBehavior)
        {
            EnemySpell();
            return;
        }

        var x = Math.Sign(MondainPosition.X - Position.X);
        var y = Math.Sign(MondainPosition.Y - Position.Y);
        if (mondainBehavior == BatBehavior)
        {
            if (x == 0)
                x = Math.Sign(random.Roll(1, 255) - 128);
            if (y == 0)
                y = Math.Sign(random.Roll(1, 255) - 128);
        }
        var verticalFirst = (random.Roll(1, 255) & 1) != 0;
        var moved = verticalFirst ? MoveMondain(0, y) || MoveMondain(x, 0) : MoveMondain(x, 0) || MoveMondain(0, y);
        if (!moved && mondainBehavior == BatBehavior)
            MondainHitPoints = unchecked((short)(MondainHitPoints + 5));
    }

    private bool MoveMondain(int x, int y)
    {
        // The original treats a zero step as a successful move when his own map cell is empty.
        var next = (MondainPosition.X + x, MondainPosition.Y + y);
        if (!Inside(next) || Tile(next) != Empty)
            return false;
        chamber[Index(MondainPosition)] = Empty;
        MondainPosition = next;
        return true;
    }

    private int DistanceToMondain() => Math.Abs(MondainPosition.X - Position.X) + Math.Abs(MondainPosition.Y - Position.Y);

    private void EnemyMelee()
    {
        Say(Melee);
        var roll = random.Roll(1, 255);
        var armour = 185 + 8 * Character.ArmourIndex;
        var staminaHit = roll <= 2 * (armour - (short)Character.Stamina / 2);
        var agilityHit = roll <= 2 * (armour - (short)Character.Agility / 2);
        if (staminaHit != agilityHit)
        {
            pendingDecisions.Add(Ultima1MondainDecision.MeleeEvasion); // [U] The check can differ above the ordinary attribute cap.
            return;
        }
        if (staminaHit)
            HurtPlayer((short)Character.HitPoints / 32 + random.Roll(1, 20), HitPlayer);
        else
            Say(Missed);
    }

    private void EnemySpell()
    {
        var spell = random.Roll(1, 238) % 3;
        messages.Add(Read(EnemyCast) + Read(spell switch { 0 => EnemyMissile, 1 => MindBlaster, _ => PsionicShock }));
        if (spell == 0)
        {
            if (random.Roll(1, 255) < 2 * (195 - (short)Character.Wisdom - (short)Character.Intelligence / 2))
                HurtPlayer(random.Roll(1, 100), HitPlayer);
            else
                Say(Missed);
            return;
        }
        if (random.Roll(1, 200) <= 140)
        {
            Say(Missed);
            return;
        }
        if (spell == 1)
        {
            Character = Character.WithMindBlast();
            Say(ReducedStats);
            return;
        }

        var damage = (short)Character.HitPoints / 32;
        HurtPlayer(damage > 255 ? damage - 254 : damage, HitPlayer);
    }
}
