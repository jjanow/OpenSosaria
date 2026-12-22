namespace OpenSosaria.Core;

/// <summary>Both schools of magic. See docs/re/ultima3/magic.md.</summary>
public sealed partial class Ultima3Session
{
    /// <summary>The cue of a spell, which takes the spell's number.</summary>
    private const byte Buzz = 0xF5;
    private const int SpellsPerSchool = 16, FirstSpellName = 89;
    private const byte SpellStep = 5, EscapeCharacter = 27;
    private const byte AlcortCost = 0x35;
    private const byte ShortLight = 10, LongLight = 250;

    /// <summary>The wizard's list, then the cleric's, in the order of their letters.</summary>
    private enum Spell : byte
    {
        Repond, Mittar, Lorum, DorAcron, SurAcron, Fulgar, DagAcron, Mentar,
        DagLorum, FalDivi, Noxum, Decorp, Altair, DagMentar, Necorp, Nameless,
        Pontori, ApparUnem, Sanctu, Luminae, RecSu, RecDu, LibRec, Alcort,
        Sequitu, Sominae, SanctuMani, Vieda, Excuun, Surmandum, Zxkuqyb, AnjuSermani
    }

    /// <summary>The Cast command outside combat. The caller ends the turn.</summary>
    private async Task CastCommand()
    {
        Print(text["command-cast"]);
        var player = await ReadPlayer();
        if (player == 0)
            return;
        if (Party.Members[player - 1].IsActive)
            await CastSpell(player - 1);
        else
            Refuse("incapacitated", Unable);
    }

    private async Task CastSpell(int member)
    {
        var caster = Party.Members[member];
        bool clerical;
        switch ((char)caster.Profession)
        {
            case 'D' or 'R':
                Print(text["spell-type"]);
                while (true)
                {
                    var key = await ReadKey(Ultima3Input.Choice, "WC" + EscapeLetter);
                    var letter = (char)(byte)UpperCase(key);
                    if (letter is 'W' or 'C')
                    {
                        clerical = letter == 'C';
                        Write(((char)(byte)key).ToString());
                        break;
                    }
                    if ((byte)key == EscapeCharacter)
                    {
                        Write("\n");
                        ReportStatus();
                        return;
                    }
                    Sound(Unable);
                }
                break;
            case 'C' or 'P' or 'I': clerical = true; break;
            case 'W' or 'L' or 'A': clerical = false; break;
            default:
                Decline("spell-no-mage", Unable);
                ReportStatus();
                return;
        }
        if (await ChooseSpell(caster, clerical) is { } spell && !await PerformSpell(member, spell))
            Decline("spell-failed", Escaped, Ultima3Occasion.SpellFailed);
        ReportStatus();
    }

    /// <summary>Asks for a spell letter and takes its magic points, which are gone even if the spell then fails.</summary>
    private async Task<Spell?> ChooseSpell(Ultima3Character caster, bool clerical)
    {
        Print(text[clerical ? "spell-cleric" : "spell-wizard"]);
        while (true)
        {
            var key = await ReadKey(Ultima3Input.Choice, "ABCDEFGHIJKLMNOP" + EscapeLetter);
            if ((byte)key == EscapeCharacter)
            {
                Write("\n");
                return null;
            }
            var letter = (byte)UpperCase(key);
            if (letter is < (byte)'A' or > (byte)'P')
            {
                Sound(Unable);
                continue;
            }
            Write(((char)(byte)key).ToString());
            Write("\n");
            var index = letter - 'A';
            var cost = PackDecimal((byte)(index * SpellStep));
            if (cost > caster.MagicPoints)
            {
                Decline("spell-too-weak", Unable);
                return null;
            }
            caster.MagicPoints = Decrease(caster.MagicPoints, cost);
            Write("\n");
            var spell = index + (clerical ? SpellsPerSchool : 0);
            PrintItem(FirstSpellName + spell);
            Write("\n");
            Write("\n");
            return (Spell)spell;
        }
    }

    /// <summary>Carries out a spell. Returns false if it fails.</summary>
    private async Task<bool> PerformSpell(int member, Spell spell)
    {
        var caster = Party.Members[member];
        var number = (byte)((byte)spell % SpellsPerSchool);
        switch (spell)
        {
            case Spell.Repond: return TurnFoes(OrcTile, number, caster);
            case Spell.Pontori: return TurnFoes(SkeletonTile, number, caster);
            case Spell.Mittar:
                return await CastBolt(member, (byte)(Random.Next(40) | 16));
            case Spell.Fulgar: return await CastBolt(member, 75);
            case Spell.Mentar: return await CastBolt(member, TwiceIntelligence(caster));
            case Spell.Decorp or Spell.Excuun: return await CastBolt(member, byte.MaxValue);
            // The wizards' book says that Noxum strikes each foe. The program spares some.
            case Spell.Noxum: return CastOnAll(number, caster, 75, sparesSome: PlaysAsProgram);
            case Spell.DagMentar: return CastOnAll(number, caster, TwiceIntelligence(caster));
            // The wizards' book promises all foes, the clerics' only most of them. The program spares some from both.
            case Spell.Nameless: return CastOnAll(number, caster, byte.MaxValue, sparesSome: PlaysAsProgram);
            case Spell.Zxkuqyb: return CastOnAll(number, caster, byte.MaxValue);
            case Spell.Necorp: return Wither(number);
            case Spell.Lorum or Spell.Luminae:
                torchTurns = ShortLight;
                ShowSpell(number);
                return true;
            case Spell.DagLorum or Spell.Sominae:
                torchTurns = LongLight;
                ShowSpell(number);
                return true;
            case Spell.Altair:
                negatedTurns = StoppedByNegateTime;
                ShowSpell(number);
                return true;
            case Spell.DorAcron or Spell.RecDu:
                if (Place != Ultima3Place.Dungeon)
                    return false;
                ShowSpell(number);
                if (Level >= Ultima3Dungeon.Levels - 1)
                    return false;
                Level++;
                Teleport();
                return true;
            case Spell.SurAcron or Spell.RecSu:
                if (Place != Ultima3Place.Dungeon)
                    return false;
                ShowSpell(number);
                if (Level == 0)
                {
                    await LeaveToSosaria();
                    return true;
                }
                Level--;
                Teleport();
                return true;
            case Spell.LibRec:
                if (Place != Ultima3Place.Dungeon)
                    return false;
                ShowSpell(number);
                Teleport();
                return true;
            case Spell.Sequitu:
                if (Place != Ultima3Place.Dungeon)
                    return false;
                ShowSpell(number);
                await LeaveToSosaria();
                return true;
            case Spell.DagAcron:
                if (Place != Ultima3Place.Sosaria)
                    return false;
                ShowSpell(number);
                TeleportOverland();
                return true;
            case Spell.FalDivi:
                ShowSpell(number);
                // The manual says that it often fails. The program never lets it.
                if (!PlaysAsProgram && (Random.Next(ByteRange) & 3) == 0)
                    return false;
                // The cleric's spell is paid for as well.
                return await ChooseSpell(caster, clerical: true) is not { } prayer || await PerformSpell(member, prayer);
            case Spell.ApparUnem: return OpenChestSafely(number, caster);
            case Spell.Sanctu:
                await Heal(number, PackDecimal((byte)(Random.Next(20) + 10)));
                return true;
            case Spell.SanctuMani:
                await Heal(number, PackDecimal((byte)(Random.Next(80) + 20)));
                return true;
            case Spell.Alcort: return await CurePoison(number, caster);
            case Spell.Vieda:
                if (Place == Ultima3Place.Combat)
                    return false;
                ShowSpell(number);
                await ShowPlan();
                return true;
            case Spell.Surmandum: return await Resurrect(number);
            case Spell.AnjuSermani: return await Recall(number, caster);
            default: throw new InvalidOperationException($"Unknown spell {spell}.");
        }
    }

    private void ShowSpell(byte number)
    {
        Sound(Buzz, number, Ultima3Occasion.Spell);
        Report(new Ultima3InvertViewEvent());
        Sound(Transition, Tone((byte)(number & 15 | 0x60), 0x30), Ultima3Occasion.Spell);
        Report(new Ultima3InvertViewEvent());
    }

    private static byte TwiceIntelligence(Ultima3Character caster) => (byte)(Ultima3Bcd.ToInt(caster.Intelligence) * 2);

    /// <summary>Destroys most orcs or skeletons. It has one chance in two, once in a fight.</summary>
    private bool TurnFoes(byte foe, byte number, Ultima3Character caster)
    {
        if (Place != Ultima3Place.Combat || Foe != foe || turningTried)
            return false;
        turningTried = true;
        if (Random.Next(ByteRange) >= HalfRange)
            return false;
        return CastOnAll(number, caster, byte.MaxValue);
    }

    /// <summary>A bolt flies as an arrow does, and always hits. It fails when it leaves the field.</summary>
    private async Task<bool> CastBolt(int member, byte damage)
    {
        if (Place != Ultima3Place.Combat)
            return false;
        Print(text["spell-direction"]);
        var (dx, dy) = await ReadDirection();
        if (dx == 0 && dy == 0)
            return true;
        // The direction has replaced the spell's number here, so the sound tells the way it was cast.
        ShowSpell((byte)dx);
        var target = Shoot(Field.Members[member], dx, dy, SpellMark);
        if (target < 0)
            return false;
        Sound(Blast, occasion: Ultima3Occasion.SpellHit);
        WoundCreature(target, Party.Members[member], damage);
        return true;
    }

    /// <summary>Each creature has three chances in four of being hit, or is certain to be.</summary>
    private bool CastOnAll(byte number, Ultima3Character caster, byte damage, bool sparesSome = true)
    {
        if (Place != Ultima3Place.Combat)
            return false;
        ShowSpell(number);
        for (var i = 0; i < Ultima3Battlefield.CreatureCount; i++)
        {
            if (sparesSome && (Random.Next(ByteRange) & 3) == 0 || Field.Creatures[i].HitPoints == 0)
                continue;
            ShowMark(Field.Creatures[i].X, Field.Creatures[i].Y, SpellMark);
            Sound(Blast, occasion: Ultima3Occasion.SpellHit);
            DrawField();
            WoundCreature(i, caster, damage);
        }
        return true;
    }

    /// <summary>Leaves every creature with five hit points, even one that had fewer.</summary>
    private bool Wither(byte number)
    {
        if (Place != Ultima3Place.Combat)
            return false;
        ShowSpell(number);
        foreach (var creature in Field.Creatures)
        {
            if (creature.HitPoints == 0)
                continue;
            creature.HitPoints = 5;
            ShowMark(creature.X, creature.Y, SpellMark);
            Sound(Blast, occasion: Ultima3Occasion.SpellHit);
            DrawField();
        }
        return true;
    }

    /// <summary>Moves the party to an empty cell of its level.</summary>
    private void Teleport()
    {
        byte x, y;
        do
        {
            x = Random.Next(Ultima3Dungeon.Size);
            y = Random.Next(Ultima3Dungeon.Size);
        }
        while (Dungeon[Level, x, y] != 0);
        (X, Y) = (x, y);
    }

    private void TeleportOverland()
    {
        const byte whirlpool = 0x30, snakeTail = 0x80, snakeHead = 0x84;
        byte x, y;
        do
        {
            x = Random.Next(Ultima3Map.Width);
            y = Random.Next(Ultima3Map.Width);
        }
        // The entry test expects a tile number but is given the map's byte, four times as large. What passes is brush,
        // or water and forest for a party in a ship.
        while (map[x, y] is whirlpool or snakeTail or snakeHead || !CanEnter(map[x, y]));
        (X, Y) = (x, y);
    }

    /// <summary>Opens a chest without a trap. In the program the spell fails one time in four.</summary>
    private bool OpenChestSafely(byte number, Ultima3Character caster)
    {
        ShowSpell(number);
        if (PlaysAsProgram && (Random.Next(ByteRange) & 3) == 0)
            return false;
        // A fight in a dungeon has no surface map under it. The original looks into the drawing routine there.
        if (!TakeChest())
        {
            Decline("not-here", Unable);
            return false;
        }
        TakeLoot(caster);
        return true;
    }

    /// <summary>Removes the chest under the party, leaving the terrain it remembers.</summary>
    private bool TakeChest()
    {
        const byte dungeonChest = 0x40;
        if (Place == Ultima3Place.Dungeon)
        {
            if (Dungeon[Level, X, Y] != dungeonChest)
                return false;
            Dungeon[Level, X, Y] = 0;
            return true;
        }
        if (Place == Ultima3Place.Combat && combatPlace == Ultima3Place.Dungeon)
            return false;
        var cell = map[X, Y];
        if (cell >> 2 != ChestTile)
            return false;
        map[X, Y] = (byte)((cell & 3) == 0 ? FloorTile << 2 : (cell & 3) << 2);
        return true;
    }

    /// <summary>Healing asks for no particular condition: it also gives hit points to the dead.</summary>
    private async Task Heal(byte number, byte amount)
    {
        Print(text["spell-heal"]);
        var player = await ReadPlayer();
        if (player == 0)
            return;
        var member = Party.Members[player - 1];
        var carry = false;
        var low = Ultima3Bcd.Add((byte)member.HitPoints, amount, ref carry);
        var high = Ultima3Bcd.Add((byte)(member.HitPoints >> 8), 0, ref carry);
        member.HitPoints = Math.Min((ushort)(high << 8 | low), member.MaximumHitPoints);
        FlashWithSpell(player - 1, number);
    }

    private void FlashWithSpell(int member, byte number)
    {
        Report(new Ultima3FlashMemberEvent(member));
        ShowSpell(number);
        Report(new Ultima3FlashMemberEvent(member));
    }

    private async Task<bool> CurePoison(byte number, Ultima3Character caster)
    {
        Print(text["spell-cure"]);
        var (player, slot) = await ReadPlayerSlot();
        if (player == 0)
        {
            // The points come back, unless an empty slot was named: then that slot gets them.
            var payee = slot == 0 ? caster : Party.Members[slot - 1];
            var carry = false;
            payee.MagicPoints = Ultima3Bcd.Add(payee.MagicPoints, AlcortCost, ref carry);
            return true;
        }
        var member = Party.Members[player - 1];
        if (member.Status != Ultima3Character.Poisoned)
            return false;
        Report(new Ultima3FlashMemberEvent(player - 1));
        ShowSpell(number);
        member.Status = Ultima3Character.Good;
        Report(new Ultima3FlashMemberEvent(player - 1));
        return true;
    }

    /// <summary>Three times in four a dead member lives again, without hit points. Otherwise only ashes are left.</summary>
    private async Task<bool> Resurrect(byte number)
    {
        if (await ChooseLost("spell-resurrect", Ultima3Character.Dead) is not { } member)
            return false;
        FlashWithSpell(member, number);
        var lives = (Random.Next(ByteRange) & 3) != 0;
        Party.Members[member].Status = lives ? Ultima3Character.Good : Ultima3Character.Ashes;
        return lives;
    }

    /// <summary>Ashes become a living member, at the cost of five points of the caster's wisdom.</summary>
    private async Task<bool> Recall(byte number, Ultima3Character caster)
    {
        if (await ChooseLost("spell-recall", Ultima3Character.Ashes) is not { } member)
            return false;
        FlashWithSpell(member, number);
        Party.Members[member].Status = Ultima3Character.Good;
        caster.Wisdom = Decrease(caster.Wisdom, SpellStep);
        return true;
    }

    private async Task<int?> ChooseLost(string prompt, byte status)
    {
        if (Place == Ultima3Place.Combat)
            return null;
        Print(text[prompt]);
        var player = await ReadPlayer();
        return player == 0 || Party.Members[player - 1].Status != status ? null : player - 1;
    }

    /// <summary>Packs a value into decimal digits as the processor does: from 160 on, the tens lose their high bits.</summary>
    private static byte PackDecimal(byte value) => (byte)(value / 10 << 4 | value % 10);

    private static byte Decrease(byte packed, byte amount)
    {
        var borrow = false;
        return Ultima3Bcd.Subtract(packed, amount, ref borrow);
    }

    /// <summary>Adds packed decimal to a four-digit total, which stops at 9999.</summary>
    private static ushort Increase(ushort total, byte amount)
    {
        var carry = false;
        var low = Ultima3Bcd.Add((byte)total, amount, ref carry);
        var high = Ultima3Bcd.Add((byte)(total >> 8), 0, ref carry);
        return carry ? (ushort)0x9999 : (ushort)(high << 8 | low);
    }

    /// <summary>Unlike <see cref="Refuse"/>, this keeps the keys typed ahead.</summary>
    private void Decline(string message, byte cue, Ultima3Occasion occasion = Ultima3Occasion.AsCue)
    {
        Print(text[message]);
        Sound(cue, occasion: occasion);
    }
}
