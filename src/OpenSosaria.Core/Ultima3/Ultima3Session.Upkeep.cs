namespace OpenSosaria.Core;

/// <summary>Magic, food, poison and healing at the end of a turn. See world-turns.md.</summary>
public sealed partial class Ultima3Session
{
    private const byte UpkeepTurns = 4, HealingTurns = 9;
    private byte upkeepCount = UpkeepTurns, healingCount = HealingTurns;

    /// <summary>Runs every turn in Sosaria and every fourth turn anywhere else, from the last character to the first.</summary>
    private void Upkeep()
    {
        const byte rations = 0x10;
        if (Place != Ultima3Place.Sosaria)
        {
            if (--upkeepCount != 0)
                return;
            upkeepCount = UpkeepTurns;
        }
        if ((sbyte)--healingCount < 0)
            healingCount = HealingTurns;
        for (var i = Party.Members.Count - 1; i >= 0; i--)
        {
            var member = Party.Members[i];
            if (!member.IsActive)
                continue;
            RestoreMagic(member);
            Eat(member, i, rations);
            if (member.Status == Ultima3Character.Poisoned)
            {
                Damage(member, 1);
                Report(new Ultima3FlashMemberEvent(i));
                Print(text["poisoned"]);
                Report(new Ultima3FlashMemberEvent(i));
            }
            if (healingCount == 0 && member.HitPoints < member.MaximumHitPoints)
                member.HitPoints = Ultima3Bcd.Add(member.HitPoints, 1, out _);
        }
        ReportStatus();
    }

    /// <summary>
    /// Each profession's limits are tried in turn. A druid has two, so he gains two points until he passes half of
    /// his lower attribute.
    /// </summary>
    private static void RestoreMagic(Ultima3Character member)
    {
        var profession = (char)member.Profession;
        if (profession == 'W' && member.MagicPoints < member.Intelligence)
            GainMagic(member);
        if (profession == 'C' && member.MagicPoints < member.Wisdom)
            GainMagic(member);
        if (profession is 'L' or 'D' or 'A' && Half(member.Intelligence) > member.MagicPoints)
            GainMagic(member);
        if (profession is 'P' or 'I' or 'D' && Half(member.Wisdom) > member.MagicPoints)
            GainMagic(member);
        if (profession == 'R' && Half(member.Wisdom) > member.MagicPoints && Half(member.Intelligence) > member.MagicPoints)
            GainMagic(member);
    }

    private static void GainMagic(Ultima3Character member)
    {
        var carry = false;
        member.MagicPoints = Ultima3Bcd.Add(member.MagicPoints, 1, ref carry);
    }

    private static byte Half(byte value) => Ultima3Bcd.ToByte((byte)Ultima3Bcd.ToInt(value) / 2);

    private void Eat(Ultima3Character member, int index, byte rations)
    {
        const byte hungerDamage = 5;
        var borrow = false;
        member.FoodFraction = Ultima3Bcd.Subtract(member.FoodFraction, rations, ref borrow);
        var low = Ultima3Bcd.Subtract((byte)member.Food, 0, ref borrow);
        var high = Ultima3Bcd.Subtract((byte)(member.Food >> 8), 0, ref borrow);
        member.Food = (ushort)(high << 8 | low);
        if (!borrow)
            return;
        member.Food = 0;
        Print(text["starving"]);
        FlashHit(index);
        Damage(member, hungerDamage);
    }
}
