namespace OpenSosaria.Core;

/// <summary>Ready, and choosing from a list (overlay ZSTATS). See docs/re/ultima5/statistics.md.</summary>
public sealed partial class Ultima5Session
{
    private const int FirstArmour = 9, LastArmour = 15, Bow = 0x1A, Arrows = 0x1B, Crossbow = 0x1C, Bolts = 0x1D, MagicBow = 0x24,
        RegenerationRing = 0x2C;
    // Where arms are worn, as the table has it (1a7e).
    private const byte OnFinger = 2, AroundNeck = 4, InOneHand = 0x20, InBothHands = 0x30, OnBody = 0x40, OnHead = 0x80;
    // The places in a character's record.
    private const int HeadSlot = 0, BodySlot = 1, WeaponSlot = 2, ShieldSlot = 3, RingSlot = 4, NeckSlot = 5;

    /// <summary>
    /// Chooses from a list (routine f10e). For items it returns the chosen one. For arms Enter puts them on or off a member, and
    /// the list stays until Escape.
    /// </summary>
    /// <param name="first">The first thing to show, from <see cref="FindOwned"/>.</param>
    /// <returns>A place in the list, or -1 for none.</returns>
    internal async Task<int> ChooseFromList(Ultima5ThingList list, int member, int first)
    {
        const int middle = 4, lastRow = 7;
        int marked = 1, chosen = 0;
        while (true)
        {
            SelectWindow(PartyWindow);
            MoveCursor(1, 1);
            var shown = 0;
            var last = first;
            for (; last != -1; last = Next(last))
            {
                shown++;
                if (Current.Row == marked)
                {
                    Put(Invert);
                    chosen = last;
                }
                var mark = list == Ultima5ThingList.Arms && IsWorn(last, member) ? rules.ArmsMarks[last] : (byte)' ';
                PrintThing(mark, list, last);
                MoveCursor(Current.Row, 1);
                if (Current.Row - 1 == marked)
                    Put(Invert);
                if (Current.Row == ListRows)
                    break;
            }
            ShowMore(Previous(first) != -1, last != -1 && Next(last) != -1);
            SelectWindow(MessageWindow);
            var key = await ReadCommandKey(Ultima5Input.List);
            switch (key)
            {
                case Ultima5Keys.Enter or ' ':
                    if (list != Ultima5ThingList.Arms || ChangeArms(chosen, member))
                        return chosen;
                    break;
                case Ultima5Keys.Escape:
                    PrintText(list == Ultima5ThingList.Arms ? "list-done" : "list-none");
                    return -1;
                case HomeKey:
                    (first, marked) = (Next(-1), 1);
                    break;
                case EndKey:
                    (first, marked) = (Previous(State.Counts(list).Length), 1);
                    // A name of two lines can leave the marked row without a thing. Then the last one looked at here is chosen.
                    while (marked < lastRow && (chosen = Previous(first)) != -1)
                        (first, marked) = (chosen, marked + 1);
                    break;
                // The mark stays in the middle row while the list can move.
                case West or North or PageUpKey:
                    for (var step = key == PageUpKey ? PageStep : 1; step > 0; step--)
                        if (marked is not (middle or 1))
                            marked--;
                        else if (Previous(first) is not -1 and var previous)
                            first = previous;
                        else if (marked == middle)
                            marked--;
                    break;
                case East or South or PageDownKey:
                    for (var step = key == PageDownKey ? PageStep : 1; step > 0; step--)
                        if (marked is not (middle or lastRow) && marked < shown)
                            marked++;
                        else if (last != -1 && Next(last) != -1)
                            (first, last) = (Next(first), Next(last));
                        else if (marked == middle && shown > middle)
                            marked++;
                    break;
            }
        }

        int Next(int thing) => FindOwned(member, list, thing);
        int Previous(int thing) => FindOwnedBefore(member, list, thing);
    }

    private void RefuseToWear(string message)
    {
        PrintText("wear-line");
        PrintText(message);
        PrintText("wear-item");
    }

    /// <summary>The free hand for a one-handed thing (routine edea): 0 the weapon's, 1 the shield's, 2 both are free, -1 none.</summary>
    private int FindFreeHand(int member)
    {
        var worn = State.Character(member).Worn;
        if (worn[WeaponSlot] == Ultima5Character.Empty)
            return worn[ShieldSlot] == Ultima5Character.Empty ? 2 : 0;
        return worn[ShieldSlot] == Ultima5Character.Empty && rules.ArmsPlaces[worn[WeaponSlot]] != InBothHands ? 1 : -1;
    }

    /// <summary>Puts a piece of arms on a member, or takes it off (routine ee3c).</summary>
    /// <returns>Whether the list must close, as a ring has vanished.</returns>
    private bool ChangeArms(int arms, int member)
    {
        const byte unseen = 0x1D;
        var character = State.Character(member);
        if (arms is Arrows or Bolts)
            return false;
        // Only once the fight is won.
        if (arms is >= FirstArmour and <= LastArmour && State.IsInFight && IsWon == 0)
        {
            RefuseToWear("wear-in-fight");
            return false;
        }
        ref var owned = ref State.Arms(arms);
        if (IsWorn(arms, member))
        {
            TakeOff(arms, member);
            if (owned < Ultima5State.MostOfAThing)
                owned++;
            if (State.IsInFight && arms == InvisibilityRing)
                ShowActingAs(rules.ProfessionTiles[IndexOf("profession-letters", character.Profession)]);
            return false;
        }
        if (arms is Bow or MagicBow && State.Arms(Arrows) == 0 || arms == Crossbow && State.Arms(Bolts) == 0)
        {
            RefuseToWear("wear-ammunition");
            return false;
        }
        var weight = (int)rules.ArmsWeights[arms];
        foreach (var worn in character.Worn)
            if (worn != Ultima5Character.Empty)
                weight += rules.ArmsWeights[worn];
        var (slot, refusal) = rules.ArmsPlaces[arms] switch
        {
            OnFinger => (RingSlot, "wear-ring"),
            AroundNeck => (NeckSlot, "wear-amulet"),
            InOneHand => (FindFreeHand(member) switch { -1 => -1, 1 => ShieldSlot, _ => WeaponSlot }, "wear-hand"),
            InBothHands => (FindFreeHand(member) == 2 ? WeaponSlot : -1, "wear-hands"),
            OnBody => (BodySlot, "wear-armour"),
            _ => (HeadSlot, "wear-helm")
        };
        if (slot < 0 || character.Worn[slot] != Ultima5Character.Empty)
        {
            RefuseToWear(refusal);
            return false;
        }
        if (weight > character.Strength)
        {
            RefuseToWear("wear-weak");
            return false;
        }
        character.Worn[slot] = (byte)arms;
        owned--;
        if (arms is InvisibilityRing or RegenerationRing && Random.Next(15) == 0)
        {
            PrintText("wear-vanishes");
            character.Worn[RingSlot] = Ultima5Character.Empty;
            Slide(1200, 2000, 1, 40);
            return true;
        }
        if (arms == InvisibilityRing && State.IsInFight)
            ShowActingAs(unseen);
        return false;

        void ShowActingAs(byte tile)
        {
            var thing = State.Object(Actor(State.Acting).Thing);
            (thing.Tile, thing.Shown) = (tile, tile);
        }
    }

    /// <summary>Ready (routine f476).</summary>
    internal async Task Ready()
    {
        var member = await ChoosePlayer(allowsNobody: false);
        if (member < 0)
            return;
        var first = FindOwned(member, Ultima5ThingList.Arms, -1);
        if (first == -1)
        {
            PrintText("ready-nothing");
            return;
        }
        PrintText("ready-item");
        OpenMiddleEdge();
        SelectWindow(PartyWindow);
        ShowTitle(State.Character(member).Name);
        ShowItemWindow(ListRows);
        await ChooseFromList(Ultima5ThingList.Arms, member, first);
        LeaveList();
    }
}
