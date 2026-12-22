namespace OpenSosaria.Core;

/// <summary>What a status box shows for one party member. See docs/re/ultima3/game-screen.md.</summary>
public sealed record Ultima3StatusBox(string Name, char Status, string Magic, string Health)
{
    private const byte HighestLevel = 0x99;

    /// <summary>The box of a member, or null for an empty place, whose box is left as it is.</summary>
    public static Ultima3StatusBox? For(Ultima3Character member, Ultima3Text text)
    {
        if (member.Record[0] == 0)
            return null;
        // The level is one more than the hundreds of experience.
        var carry = false;
        var level = Ultima3Bcd.Add((byte)(member.Experience >> 8), 1, ref carry);
        if (carry)
            level = HighestLevel;
        return new(member.Name, (char)member.Status,
            $"{(char)member.Sex}{(char)member.Race}{(char)member.Profession}{text["status-magic"]}{member.MagicPoints:X2}" +
            $"{text["status-level"]}{level:X2}",
            $"{text["status-hit-points"]}{member.HitPoints:X4}{text["status-food"]}{member.Food:X4}");
    }
}
