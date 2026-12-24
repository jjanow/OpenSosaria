namespace OpenSosaria.Core;

/// <summary>Small routines about those in a fight and about what members wear, which several overlays call.</summary>
public sealed partial class Ultima5Session
{
    private const byte SleepingPicture = 0x1E, UnseenPicture = 0x1D, InvisibilityRing = 0x2A;

    /// <summary>What kind of fight goes on (58a1), and what the last blow or spell did (58a2).</summary>
    internal ref byte FightKind => ref State.At(0x58A1);
    internal ref byte Outcome => ref State.At(0x58A2);

    /// <summary>Whether a cell is on the battlefield (routine 6d82).</summary>
    internal static bool IsOnField(int row, int column) => row is >= 0 and <= 10 && column is >= 0 and <= 10;

    /// <summary>Whether what flies can pass the tile in a cell of the view (routine 3f6e).</summary>
    internal bool LetsFly(int row, int column)
    {
        var tile = State.View[row * ViewStride + column];
        return (rules.FlyOverTiles[tile >> 3] & 0x80 >> (tile & 7)) != 0;
    }

    /// <summary>One in a fight falls asleep (routine 68ae).</summary>
    internal void PutToSleep(int index)
    {
        var actor = Actor(index);
        var thing = State.Object(actor.Thing);
        if (!actor.IsMember)
        {
            actor.Set(Ultima5ActorFlags.Asleep);
            Outcome = OutcomeSlept;
            thing.Animation = 0xFF;
        }
        else
        {
            var character = State.Character(actor.Number);
            if (character.Status == Ultima5Character.Dead)
                return;
            character.Status = Ultima5Character.Asleep;
            actor.Set(Ultima5ActorFlags.Asleep);
            thing.Shown = SleepingPicture;
            if (index == State.ActivePlayer)
                State.ActivePlayer = None;
            Outcome = OutcomeSlept;
            ShowParty();
            if ((FightKind & CampFight) != 0)
                return;
        }
        Redraw();
    }

    /// <summary>As <see cref="PutToSleep"/>, but not a member who is poisoned (routine 6880).</summary>
    internal void PutToSleepUnlessPoisoned(int index)
    {
        var actor = Actor(index);
        if (!actor.IsMember || State.Character(actor.Number).Status != Ultima5Character.Poisoned)
            PutToSleep(index);
    }

    /// <summary>One in a fight wakes (routine 6800).</summary>
    internal void Wake(int index)
    {
        var actor = Actor(index);
        if (actor.Is(Ultima5ActorFlags.Asleep))
        {
            var thing = State.Object(actor.Thing);
            if (!actor.IsMember)
                thing.Animation = 0;
            else
            {
                State.Character(actor.Number).Status = Ultima5Character.Good;
                thing.Shown = actor.Is(Ultima5ActorFlags.Unseen) ? UnseenPicture : thing.Tile;
            }
            actor.Clear(Ultima5ActorFlags.Asleep);
        }
        ShowParty();
    }

    /// <summary>A member's ring works (routine 6794).</summary>
    internal void UseRing(int index)
    {
        const int ring = 4, regeneration = 0x2C;
        var actor = Actor(index);
        if (!actor.IsMember || actor.Is(Ultima5ActorFlags.Gone | Ultima5ActorFlags.Asleep))
            return;
        var worn = State.Character(actor.Number).Worn[ring];
        if (worn == InvisibilityRing)
        {
            State.Object(actor.Thing).Shown = UnseenPicture;
            actor.Set(Ultima5ActorFlags.Unseen);
        }
        else if (worn == regeneration)
            Regenerate();
    }

    /// <summary>Takes a thing off a member (routine 6e60).</summary>
    /// <returns>Whether the member wore it.</returns>
    internal bool TakeOff(int thing, int member)
    {
        const int ring = 4;
        var worn = State.Character(member).Worn;
        var place = worn.IndexOf((byte)thing);
        if (place < 0)
            return false;
        worn[place] = None;
        if (place == ring && thing == InvisibilityRing && State.IsInFight && State.Acting < Ultima5Object.Count)
            Actor(State.Acting).Clear(Ultima5ActorFlags.Unseen);
        return true;
    }

    /// <summary>
    /// Where a text stands in another, or -1 (routine 6f1e). Capitals and small letters are alike. After a part that did not
    /// match to its end the program looks on behind it, so it does not find "NAME" in "NNAME".
    /// </summary>
    internal int FindText(string text, string part)
    {
        for (int start = 0, i; part != "" && start <= text.Length - part.Length; start += rules.PlaysAsProgram ? i + 1 : 1)
        {
            i = 0;
            while (i < part.Length && Alike(text[start + i], part[i]))
                i++;
            if (i == part.Length)
                return start;
        }
        return -1;

        static bool Alike(char one, char other) => Fold(one) == Fold(other);
        static int Fold(char letter) => (letter & 0x7F) > 0x60 ? letter & 0x5F : letter & 0x7F;
    }

    /// <summary>Loads a battlefield with the places where the party and its foes come in (routine 60ec).</summary>
    internal void LoadField(int number)
    {
        const int length = 0x160, partyColumns = 0x6B, partyRows = 0x71, foeColumns = 0xCB, foeRows = 0xEB;
        files.Read("BRIT.CBT").AsSpan(number * length, length).CopyTo(State.Field);
        State.Field.Slice(partyColumns, Ultima5State.PartySize).CopyTo(State.PartyEntryX);
        State.Field.Slice(partyRows, Ultima5State.PartySize).CopyTo(State.PartyEntryY);
        State.Field.Slice(foeColumns, Ultima5State.FoeEntries).CopyTo(State.FoeEntryX);
        State.Field.Slice(foeRows, Ultima5State.FoeEntries).CopyTo(State.FoeEntryY);
    }
}
