namespace OpenSosaria.Core;

/// <summary>Routines used by more than one command. See docs/re/ultima4/program-map.md.</summary>
public sealed partial class Ultima4Session
{
    private const byte HarmCue = 6;
    private const ushort MaximumExperience = 9999;
    private const int MaximumKarma = 99;

    /// <summary>The party window and the line of food and gold below it (routine 0cf7).</summary>
    private void ShowParty()
    {
        var (row, column) = (Row, Column);
        ReportAnkh();
        for (var i = 0; i < Party.Size; i++)
        {
            var member = Party.Members[i];
            (Row, Column) = (i + 1, 24);
            Put((char)('1' + i));
            Put('-');
            foreach (var letter in member.Name.Take(8))
                Put(letter);
            Column = 35;
            PutNumber(member.HitPoints, 3, ' ');
            Put((char)member.Status);
        }
        (Row, Column) = (10, 24);
        Put('F');
        Put(':');
        PutNumber(Party.Food / 100, 4);
        Put(' ');
        Put((char)Aura);
        // These two are short enough never to wrap or pause.
        foreach (var letter in text[IsSailing ? "status-ship" : "status-gold"])
            Put(letter);
        PutNumber(IsSailing ? Party.Hull : Party.Gold, IsSailing ? 2 : 4);
        (Row, Column) = (row, column);
    }

    /// <summary>The ankh in the status line has a part for each eighth won (driver call 26).</summary>
    private void ReportAnkh() => Report(new Ultima4AnkhEvent(
        (byte)Enumerable.Range(0, Ultima4Party.Virtues).Where(i => Party.Karma[i] == 0).Sum(i => 1 << i)));

    /// <summary>Whether the party is a ship: its tiles come before the horses' (compared with 0x14).</summary>
    private bool IsRiding => Party.Transport is Ultima4WorldTiles.HorseWest or Ultima4WorldTiles.HorseEast;
    private bool IsSailing => Party.Transport < 0x14;

    /// <summary>Takes hit points and shows them (routine 1135). True when the character dies.</summary>
    private bool Harm(int member, int amount)
    {
        var character = Party.Members[member];
        var dies = character.HitPoints < amount;
        character.HitPoints = dies ? (ushort)0 : (ushort)(character.HitPoints - amount);
        if (dies)
        {
            character.Status = Ultima4Character.Dead;
            if (Scene >= Ultima4Scene.Combat)
                MemberFell(member);
        }
        ShowParty();
        return dies;
    }

    /// <summary>Lays a dead character down on the battlefield.</summary>
    partial void MemberFell(int member);

    private void InvertMember(int member, bool isTurn = false) =>
        Report(new Ultima4InvertMemberEvent(member) { IsTurn = isTurn });

    /// <summary>Gives hit points, up to the maximum (routine 09b1).</summary>
    private void Heal(int member, int amount)
    {
        var character = Party.Members[member];
        character.HitPoints = Math.Min(unchecked((ushort)(character.HitPoints + amount)), character.MaximumHitPoints);
    }

    private void AddExperience(int member, int amount)
    {
        var character = Party.Members[member];
        character.Experience = Math.Min(unchecked((ushort)(character.Experience + amount)), MaximumExperience);
    }

    /// <summary>Raises a virtue, which a won eighth ignores (routine 09f8).</summary>
    private void RaiseKarma(Ultima4Virtue virtue, int amount)
    {
        var karma = Party.Karma;
        if (karma[(int)virtue] != 0)
            karma[(int)virtue] = (ushort)Math.Min(karma[(int)virtue] + amount, MaximumKarma);
    }

    /// <summary>Lowers a virtue, never below one. A won eighth is lost (routine 0a17).</summary>
    private async Task LowerKarma(Ultima4Virtue virtue, int amount)
    {
        var karma = Party.Karma;
        if (karma[(int)virtue] == 0)
        {
            karma[(int)virtue] = MaximumKarma;
            ReportAnkh();
            (Row, Column) = (10, 31);
            Put((char)Aura);
            await Print(text["lost-eighth"]);
        }
        karma[(int)virtue] = (ushort)Math.Max(karma[(int)virtue] - amount, 1);
    }

    /// <summary>The remainder, or zero for no divisor (routine 0ab1).</summary>
    private static int Remainder(int value, int divisor) => divisor == 0 ? 0 : value % divisor;

    /// <summary>Uses up food in hundredths (routine 138b). True when there was too little.</summary>
    private bool Eat(int amount)
    {
        var starves = Party.Food < amount;
        Party.Food = starves ? 0 : Party.Food - (uint)amount;
        return starves;
    }

    /// <summary>The object at a place, or -1. Outdoors only the creatures are looked at (routine 0a8b).</summary>
    private int FindObject(byte x, byte y)
    {
        for (var i = Party.Location == 0 ? Ultima4Objects.Creatures - 1 : Ultima4Objects.Count - 1; i >= 0; i--)
            if (Objects.Tile[i] != 0 && Objects.X[i] == x && Objects.Y[i] == y)
                return i;
        return -1;
    }
}
