namespace OpenSosaria.Core;

/// <summary>Chests, their traps, and stealing. See docs/re/ultima3/commands.md.</summary>
public sealed partial class Ultima3Session
{
    private async Task GetChestCommand()
    {
        const byte dungeonChest = 0x40, chestKinds = 3;
        Print(text["command-get-chest"]);
        if (await ReadMember() is not { } member)
            return;
        if (!member.IsActive)
        {
            Refuse("incapacitated", Unable);
            return;
        }
        if (Place == Ultima3Place.Dungeon)
        {
            if (DungeonCell != dungeonChest)
            {
                Refuse("not-here", Unable);
                return;
            }
            DungeonCell = 0;
        }
        else
        {
            var cell = map[X, Y];
            if (cell is < ChestCell or > ChestCell + chestKinds)
            {
                Refuse("not-here", Unable);
                return;
            }
            // The two low bits of a chest are the ground it stands on; none means a floor.
            var ground = (byte)((cell & chestKinds) << 2);
            map[X, Y] = ground == 0 ? Floor : ground;
        }
        if (Random.Next(Anything) < HalfByte)
        {
            TakeLoot(member);
            return;
        }
        if (!SpringTrap(member))
            TakeLoot(member);
        ReportStatus();
    }

    /// <summary>
    /// The low bits that two random numbers share pick the trap: none is acid, then poison, gas and a bomb. The
    /// program picks by the whole first number after the acid, so poison and gas hardly ever come. Returns true when a
    /// bomb has destroyed what the chest held, which the manual describes and the program leaves out.
    /// </summary>
    private bool SpringTrap(Ultima3Character member)
    {
        const byte kindBits = 3, poison = 1, gas = 2, acidBits = 0x37;
        var first = Random.Next(Anything);
        var shared = first & Random.Next(Anything) & kindBits;
        var kind = PlaysAsProgram ? first : shared;
        var index = IndexOf(member);
        if (shared == 0)
        {
            Print(text["trap-acid"]);
            if (EvadesTrap(member))
                return false;
            FlashHit(index);
            Damage(member, (byte)(Random.Next(Anything) & acidBits));
            ReportStatus();
        }
        else if (kind == poison)
        {
            Print(text["trap-poison"]);
            if (EvadesTrap(member))
                return false;
            FlashHit(index);
            member.Status = Ultima3Character.Poisoned;
        }
        else if (kind == gas)
        {
            Print(text["trap-gas"]);
            if (EvadesTrap(member))
                return false;
            for (var i = 0; i < Party.Size; i++)
                if (Party.Members[i].IsActive)
                {
                    FlashHit(i);
                    Party.Members[i].Status = Ultima3Character.Poisoned;
                }
        }
        else
        {
            Print(text["trap-bomb"]);
            if (EvadesTrap(member))
                return false;
            BlastParty();
            return !PlaysAsProgram;
        }
        return false;
    }

    private bool EvadesTrap(Ultima3Character member)
    {
        if (!IsDeft(member))
            return false;
        Print(text["trap-evaded"]);
        Sound(Escaped, occasion: Ultima3Occasion.TrapEvaded);
        return true;
    }

    /// <summary>
    /// Dexterity in 255, with 128 more for a thief and 64 more for a barbarian, illusionist or ranger. The manual gives the
    /// alchemist the same skill as those three; the program forgets it.
    /// </summary>
    private bool IsDeft(Ultima3Character member)
    {
        const byte thief = 128, someSkill = 64;
        var chance = Ultima3Bcd.ToInt(member.Dexterity) + (char)member.Profession switch
        {
            'T' => thief,
            'B' or 'I' or 'R' => someSkill,
            'A' when !PlaysAsProgram => someSkill,
            _ => 0
        };
        return Random.Next(Anything) < (byte)chance;
    }

    /// <summary>Gold, and sometimes one weapon or else one armour. Also the reward for stealing.</summary>
    private void TakeLoot(Ultima3Character member)
    {
        const byte goldRange = 100, goldBits = 0x30, itemChance = 0x40, weaponBits = 7, armourBits = 3;
        const ushort mostGold = 0x9999;
        Print(text["loot-gold"]);
        var gold = Random.Next(goldRange) | goldBits;
        var found = Ultima3Bcd.ToByte(gold < goldRange ? gold : gold - goldRange);
        Write(Digits(found));
        Write("\n");
        member.Gold = Ultima3Bcd.Add(member.Gold, found, out var tooMuch);
        if (tooMuch)
            member.Gold = mostGold;
        if (Random.Next(Anything) >= itemChance)
            return;
        TakeItem(member.Weapons, "loot-weapon", WeaponNames, weaponBits);
        // An armour is looked for only when no weapon was found.
        void TakeItem(Span<byte> owned, string heading, int names, byte bits)
        {
            var first = Random.Next(Anything);
            var kind = first < HalfByte ? first & Random.Next(Anything) & bits : 0;
            if (kind != 0)
            {
                Print(text[heading]);
                Print(ItemName(names + kind));
                Write("\n");
                owned[kind] = Ultima3Bcd.Increment(owned[kind]);
            }
            else if (names == WeaponNames)
                TakeItem(member.Armour, "loot-armour", ArmourNames, armourBits);
        }
    }

    /// <summary>Takes the chest three cells away, behind a counter with a sign and the shopkeeper.</summary>
    private async Task StealCommand()
    {
        const byte caughtBits = 3;
        Print(text["command-steal"]);
        if (await ReadMember() is not { } member)
            return;
        if (!member.IsActive)
        {
            Refuse("incapacitated", Unable);
            return;
        }
        Print(text["steal-direction"]);
        var (directionX, directionY) = await ReadDirection();
        if ((directionX, directionY) == (0, 0))
            return;
        if (IsDeft(member))
        {
            var (x, y) = (Stride(X, directionX), Stride(Y, directionY));
            if (IsCounter(map[x, y]))
            {
                var chest = Ultima3Map.CellBeyondEdge((byte)(x + 2 * directionX), (byte)(y + 2 * directionY));
                if (chest >= 0 && map.Raw[chest] == ChestCell)
                {
                    map.Raw[chest] = Floor;
                    TakeLoot(member);
                    return;
                }
            }
        }
        if ((Random.Next(Anything) & caughtBits) != 0)
        {
            Print(text["steal-failed"]);
            return;
        }
        for (var slot = 0; slot < Ultima3Map.CreatureCount; slot++)
            if (map.CreatureTiles[slot] == Guard)
                map.CreatureFlags[slot] = Ultima3Map.Hostile;
        Print(text["watch-out"]);
        Sound(Escaped, occasion: Ultima3Occasion.Alarm);
    }

    /// <summary>The letters of a shop's sign, which are also its counter.</summary>
    private static bool IsCounter(byte cell) => cell is >= 0x94 and <= 0xE4;
}
