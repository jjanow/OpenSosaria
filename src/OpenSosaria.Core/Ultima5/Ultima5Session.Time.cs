namespace OpenSosaria.Core;

/// <summary>The passing of time and what the end of a turn brings.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>The light of day as the square of a sight's length (58a5). More than it is a view of the whole.</summary>
    internal const byte Daylight = 50;
    private const byte Quickness = (byte)'Q', Shadowlords = 3;

    /// <summary>The town each Shadowlord is in, 1 to 8, or 80 and more for one that is no more (58c8).</summary>
    internal ref byte ShadowlordPlace(int index) => ref State.At(0x58C8 + index);

    /// <summary>
    /// A number of minutes pass (routine 4f7c). At midnight the Shadowlords move, and with a new month what was taken and
    /// done once grows back. None still sets the light and the clocks.
    /// </summary>
    internal void PassTime(int minutes)
    {
        if (minutes != 0)
        {
            if (State.Aura == Quickness)
                minutes = Math.Max(minutes >> 1, 1);
            State.HourSeen = State.Hour;
            if (State.Aura != TimeStop)
            {
                State.Minute += (byte)minutes;
                Lower(ref State.TorchLight, minutes);
                Lower(ref State.SpellLight, minutes);
            }
            if (State.Minute >= 60)
            {
                State.Minute -= 60;
                Lower(ref State.RestHours, 1);
                if (++State.Hour >= 24)
                    BeginDay();
            }
        }
        if (State.Light <= Daylight)
            SetLight();
        if (State.Hour != State.HourSeen)
        {
            if (State.Location < FirstDungeon && !State.IsUnderground)
                ShowSky();
            State.Strokes = State.Hour switch
            {
                0 => 12,
                < 13 => State.Hour,
                _ => (byte)(State.Hour - 12)
            };
        }
        if (State.IsInPlace)
            Draw(Ultima5Drawing.Effect, 2, State.Hour, State.Minute);
    }

    private void BeginDay()
    {
        const int lastDay = 28, lastMonth = 13, monthsAtInn = 25, towns = 8;
        State.Hour = 0;
        for (var index = 0; index < Shadowlords; index++)
        {
            if (ShadowlordPlace(index) >= 0x80)
                continue;
            int place;
            do
                place = Random.Next(towns, 1);
            while (place == State.Location || IsTaken(place));
            ShadowlordPlace(index) = (byte)place;
        }
        if (++State.Day > lastDay)
        {
            State.HerbDay(0) = State.HerbDay(1) = State.HerbDay(2) = 0;
            State.SkullKeyDay = 0;
            State.Day = 1;
            AreFoesFewer = 0;
            for (var index = 0; index < Ultima5State.Members; index++)
                if (State.Character(index).Months < monthsAtInn)
                    State.Character(index).Months++;
            if (++State.Month > lastMonth)
            {
                State.Month = 1;
                State.Year++;
            }
        }
        ShowParty();

        bool IsTaken(int place)
        {
            for (var index = 0; index < Shadowlords; index++)
                if (ShadowlordPlace(index) == place)
                    return true;
            return false;
        }
    }

    private void SetLight()
    {
        const byte dark = 2, torch = 0x12, spell = 10;
        var before = State.Light;
        State.Light = State.Location == SunlessPlace || State.IsUnderground ? dark : State.Hour switch
        {
            < 5 or > 19 => dark,
            5 => rules.TwilightRanges[State.Minute / 10],
            19 => rules.TwilightRanges[(59 - State.Minute) / 10],
            _ => Daylight
        };
        if (State.SpellLight != 0)
            State.Light = Math.Max(State.Light, torch);
        if (State.TorchLight != 0)
            State.Light = Math.Max(State.Light, spell);
        if (State.Light != before)
            SightChanged = 1;
    }

    /// <summary>Less by an amount, but not less than none (routine 3f36).</summary>
    internal static void Lower(ref byte value, int amount) => value = (byte)(amount < value ? value - amount : 0);
    /// <summary>More by an amount up to a limit (routine 3ef0).</summary>
    internal static void Raise(ref byte value, int amount, int limit) => value = (byte)(value + amount < limit ? value + amount : limit);

    /// <summary>What a turn costs the party: poison, hunger, and turns of the spell at work (routine 2ae8).</summary>
    internal void EndTurn()
    {
        var awake = 0;
        for (var index = 0; index < State.PartyCount; index++)
        {
            var status = State.Character(index).Status;
            if (status == Ultima5Character.Dead && index == State.ActivePlayer)
                State.ActivePlayer = None;
            if (status is Ultima5Character.Dead or Ultima5Character.Asleep)
                continue;
            if (status == Ultima5Character.Poisoned)
                Hurt(index, 1);
            awake++;
        }
        if (State.Hour != State.HourSeen)
        {
            if (State.Food == 0)
            {
                PrintText("starving");
                HurtAll();
            }
            else if (State.Hour is 6 or 12 or 18)
                State.Food = (short)(awake < State.Food ? State.Food - awake : 0);
            State.HourSeen = State.Hour;
        }
        Raise(ref State.TurnsSinceAlms, 1, 0xFF);
        if (State.AuraTurns is not (0 or None) && --State.AuraTurns == 0)
        {
            State.Aura = 0;
            ShowParty();
        }
        Regenerate();
    }

    /// <summary>Whether the party's window must be drawn again (a9fa).</summary>
    internal bool PartyChanged { get; set; }

    /// <summary>Rings of regeneration heal a point now and then (routine 400c).</summary>
    private void Regenerate()
    {
        const int ring = 4, regeneration = 0x2C, chance = 7;
        for (var index = 0; index < State.PartyCount; index++)
        {
            var character = State.Character(index);
            if (character.Status == Ultima5Character.Dead || character.Worn[ring] != regeneration || Random.Next(chance) != chance)
                continue;
            character.HitPoints = Math.Min((short)(character.HitPoints + 1), character.MaximumHitPoints);
            PartyChanged = true;
        }
    }

    /// <summary>A member loses hit points and may die (routine 2a52).</summary>
    internal void Hurt(int member, int points)
    {
        TurnMemberOver(member);
        Noise(2000, 1600, 10);
        TurnMemberOver(member);
        var character = State.Character(member);
        character.HitPoints -= (short)points;
        if (character.HitPoints < 1)
        {
            character.HitPoints = 0;
            character.Status = Ultima5Character.Dead;
            if (member == State.ActivePlayer)
                State.ActivePlayer = None;
        }
        ShowParty();
    }

    /// <summary>All who live lose one to eight points (routine 2aa8).</summary>
    internal void HurtAll()
    {
        for (var index = 0; index < State.PartyCount && index < Ultima5State.PartySize; index++)
            if (State.Character(index).Status != Ultima5Character.Dead)
                Hurt(index, Random.Next(8, 1));
    }

    /// <summary>Routine 2fa6.</summary>
    internal void Poison(int member)
    {
        if (member >= State.PartyCount || State.Character(member).Status == Ultima5Character.Dead)
            return;
        State.Character(member).Status = Ultima5Character.Poisoned;
        ShowParty();
    }

    /// <summary>One to thirty points (routine 3abe): half of a number up to 60, and 1 for none.</summary>
    private int TrapDamage() => Math.Max(Random.Next(60) / 2, 1);

    /// <summary>A trap goes off (routine 2fd0). In a fight there are only acid and poison.</summary>
    internal void SpringTrap(int member)
    {
        const int acid = 0, poison = 1, bomb = 2, gas = 3;
        Noise(500, 3000, 40);
        switch (State.IsInFight ? Random.Next(1) : rules.TrapKinds[Random.Next(7)])
        {
            case acid:
                PrintText("trap-acid");
                Hurt(member, TrapDamage());
                break;
            case poison:
                PrintText("trap-poison");
                Poison(member);
                break;
            case bomb:
                PrintText("trap-bomb");
                HurtAll();
                break;
            case gas:
                PrintText("trap-gas");
                for (var index = 0; index < Ultima5State.PartySize; index++)
                    Poison(index);
                break;
        }
    }
}
