namespace OpenSosaria.Core;

/// <summary>Inns (overlay SHOPPES3): rest, and companions who stay. See docs/re/ultima5/shops.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>The visit goes on as if nothing had been asked.</summary>
    private const int NoAnswer = -2;
    private const int MonthsRate = 10;

    /// <summary>A visit (routine ea94). Any spell at work ends.</summary>
    private async Task VisitInn(int member)
    {
        var (intelligence, isLady) = (State.Character(member).Intelligence, State.Character(member).Sex == FemaleSign);
        (State.AuraTurns, State.Aura) = (0, 0);
        ShowParty();
        GreetCustomer();
        var result = NothingBought;
        while (await AskYesNo("inn-yes", "inn-no", allowsSpace: true))
        {
            PrintFilledText("inn-asks");
            PrintText("inn-asks-end");
            int key;
            do
                key = await ReadCommandKey(Ultima5Input.Choice, "PLR ");
            while (key is not (' ' or 'L' or 'P' or 'R'));
            if (key == ' ')
                break;
            var answer = key switch
            {
                'L' => await LeaveCompanion(result, isLady, intelligence),
                'P' => await FetchCompanion(result, intelligence),
                _ => await RestAtInn(result, isLady, intelligence)
            };
            if (answer != NoAnswer)
                result = answer;
            if (result == Angry && key != 'R' || answer != NoAnswer && key == 'R')
                break;
            PrintText("inn-more");
        }
        PartFromCustomer(result);
    }

    /// <summary>The price for a member, here with a sign (as <see cref="PriceFor"/>).</summary>
    private short InnPrice(int intelligence, int basePrice) => (short)(basePrice + (100 - intelligence * 3) * basePrice / 100);

    private bool IsGuest(int index) => State.Character(index).Whereabouts == State.Location;

    private int CountGuests()
    {
        var guests = 0;
        for (var index = 0; index < Ultima5State.Members; index++)
            if (IsGuest(index))
                guests++;
        return guests;
    }

    /// <summary>Whether there is a room (routine e20c). The members who stay fill them.</summary>
    private bool HasRoom(bool isLady)
    {
        PrintText("inn-line");
        if (CountGuests() < rules.InnRooms[shopNumber])
            return true;
        PrintText("inn-full");
        PrintText(isLady ? "inn-full-lady" : "inn-full-sir");
        PrintText("inn-full-end");
        return false;
    }

    /// <summary>A night at the inn, until six (routine e252). Whoever is poisoned does not wake.</summary>
    private async Task<int> RestAtInn(int result, bool isLady, int intelligence)
    {
        const byte wakes = 6, gatesClose = 20, gatesOpen = 5;
        Put((byte)'R');
        if (!HasRoom(isLady))
            return NoAnswer;
        Put(Quote);
        price = InnPrice(intelligence, rules.InnPrices[shopNumber] * State.PartyCount);
        PrintShopText(rules.InnText(shopNumber));
        PrintText("inn-take");
        var takes = await AskYesNo("shop-yes", "shop-no");
        PrintText("inn-taken");
        if (!takes)
            return result;
        if (State.Gold < price)
        {
            PrintText("inn-poor");
            PrintFilledText("inn-poor-end");
            return result;
        }
        Pay();
        ShowParty();
        PrintText("inn-night");
        PrintText(isLady ? "inn-night-lady" : "inn-night-sir");
        PrintFilledText("inn-night-end");
        Watch(10);
        SetPlaceCell(State.DoorY, State.DoorX, State.DoorTile);
        (State.X, State.Y) = (rules.InnBedX[shopNumber], rules.InnBedY[shopNumber]);
        SightChanged = 1;
        var active = State.ActivePlayer;
        for (var member = 0; member < State.PartyCount; member++)
            if (State.Character(member).Status == Ultima5Character.Good)
                State.Character(member).Status = Ultima5Character.Asleep;
        ShowParty();
        Redraw();
        var songBefore = PlayMusic(Ultima5Music.Rest);
        PrintText("inn-sleep");
        for (var i = 0; i < 12; i++)
            PassTime(5);
        while (State.Hour != wakes)
        {
            Watch(1);
            Regenerate();
            ShowParty();
            PassTime(9);
            if (State.Hour is gatesClose or gatesOpen)
                SwitchGates();
        }
        PrintText("inn-wakes");
        PlacePeople();
        for (var member = 0; member < State.PartyCount; member++)
        {
            var character = State.Character(member);
            if (character.Status == Ultima5Character.Dead)
                continue;
            character.HitPoints = character.MaximumHitPoints;
            RestoreMagic(character);
            if (character.Status == Ultima5Character.Poisoned)
            {
                (character.Status, character.HitPoints) = (Ultima5Character.Dead, 0);
                Put(NewLine);
                Print(character.Name);
                PrintText("inn-dies");
            }
            else if (character.Status == Ultima5Character.Asleep)
                character.Status = Ultima5Character.Good;
        }
        State.ActivePlayer = active;
        State.X++;
        SightChanged = 1;
        ShowParty();
        PlayMusic(songBefore);
        return Angry;
    }

    /// <summary>A companion stays at the inn (routine e48e), at the end of the list of all members.</summary>
    private async Task<int> LeaveCompanion(int result, bool isLady, int intelligence)
    {
        Put((byte)'L');
        if (!HasRoom(isLady))
            return result;
        if (State.PartyCount == 1)
        {
            PrintShopText("inn-alone");
            return Angry;
        }
        int member;
        while (true)
        {
            PrintFilledText("inn-who");
            member = await ChooseMember();
            if (member == NoMember)
            {
                PrintText("inn-nobody");
                return NoAnswer;
            }
            PrintText("inn-chosen");
            if (member != 0)
                break;
            PrintText("inn-friend");
            if (State.PartyCount > 2)
                Put((byte)'s');
            PrintText("inn-friend-stays");
        }
        if (State.Character(member).Status == Ultima5Character.Dead)
        {
            PrintShopText("inn-dead");
            return Angry;
        }
        price = InnPrice(intelligence, rules.InnPrices[shopNumber] * MonthsRate);
        PrintText("inn-rate");
        PrintFilledText("inn-rate-end");
        PrintText("inn-leave");
        var leaves = await AskYesNo("shop-yes", "shop-no");
        PrintText("inn-leave-end");
        if (!leaves)
            return result;
        if (member == State.ActivePlayer)
            State.ActivePlayer = None;
        else if (member < State.ActivePlayer && State.ActivePlayer != None)
            State.ActivePlayer--;
        (State.Character(member).Whereabouts, State.Character(member).Months) = (State.Location, 0);
        MoveCharacter(member, Ultima5State.Members - 1);
        State.PartyCount--;
        ShowParty();
        PrintFilledText("inn-thanks");
        return Bought;
    }

    /// <summary>Moves a record in the list of all members. Those between go up or down by one.</summary>
    private void MoveCharacter(int from, int to)
    {
        var moved = State.Character(from).Record.ToArray();
        for (var step = Math.Sign(to - from); from != to; from += step)
            State.Character(from + step).Record.CopyTo(State.Character(from).Record);
        moved.CopyTo(State.Character(to).Record);
    }

    private int NextGuest(int index)
    {
        do
            index++;
        while (index < Ultima5State.Members && !IsGuest(index));
        return index == Ultima5State.Members ? 0 : index;
    }

    private int GuestBefore(int index)
    {
        do
            index--;
        while (index > 0 && !IsGuest(index));
        return index;
    }

    /// <summary>A companion comes along again (routine e6c6). Each month begun is paid, or the guards come.</summary>
    private async Task<int> FetchCompanion(int result, int intelligence)
    {
        var guests = CountGuests();
        if (State.PartyCount == Ultima5State.PartySize)
        {
            PrintText("inn-party-full");
            return result;
        }
        if (guests == 0)
        {
            PrintFilledText("inn-no-guest");
            return result;
        }
        var guest = guests == 1 ? NextGuest(0) : await ChooseGuest();
        if (guest == 0)
            return result;
        price = (short)(InnPrice(intelligence, rules.InnPrices[shopNumber] * MonthsRate) * Math.Max(State.Character(guest).Months, (byte)1));
        PrintFilledText("inn-bill");
        if (State.Gold < price)
        {
            PrintShopText("inn-poor");
            CallGuards();
            return Angry;
        }
        Pay();
        ShowParty();
        MoveCharacter(guest, State.PartyCount);
        var character = State.Character(State.PartyCount++);
        character.Whereabouts = 0;
        if (character.Status == Ultima5Character.Poisoned)
        {
            (character.Status, character.HitPoints) = (Ultima5Character.Dead, 0);
            PrintText("inn-died");
        }
        else
        {
            character.HitPoints = character.MaximumHitPoints;
            RestoreMagic(character);
            PrintText("inn-enjoyed");
        }
        PrintFilledText("inn-says");
        ShowParty();
        return Bought;
    }

    /// <summary>The inn's register, to choose from. 0 for no one.</summary>
    private async Task<int> ChooseGuest()
    {
        const int left = 198, right = 305, firstRow = 40;
        PrintText("inn-check-out");
        SelectWindow(PartyWindow);
        OpenMiddleEdge();
        ShowItemWindow(ListRows);
        MoveCursor(1, 1);
        PrintText("inn-guest");
        MoveCursor(2, 1);
        PrintText("inn-register");
        for (var index = 1; index < Ultima5State.Members; index++)
        {
            if (!IsGuest(index))
                continue;
            MoveCursor(Current.Row, 4);
            Print(State.Character(index).Name);
            Put(NewLine);
        }
        SelectWindow(MessageWindow);
        var guest = NextGuest(0);
        var y = firstRow;
        SetColour(White);
        TurnLine();
        while (true)
        {
            var key = await ReadCommandKey(Ultima5Input.List);
            switch (key)
            {
                case North or West when GuestBefore(guest) is not 0 and var before:
                    MoveMark(before, -CellSize);
                    continue;
                case South or East when NextGuest(guest) is not 0 and var next:
                    MoveMark(next, CellSize);
                    continue;
                case Ultima5Keys.Escape:
                    PrintText("inn-no-one");
                    guest = 0;
                    break;
                case Ultima5Keys.Enter or ' ':
                    break;
                default:
                    continue;
            }
            break;
        }
        DrawMiddleEdge();
        ShowParty();
        return guest;

        void TurnLine() => TurnOver(left, y, right, y + CellSize - 1);
        void MoveMark(int to, int rows)
        {
            TurnLine();
            (guest, y) = (to, y + rows);
            TurnLine();
        }
    }
}
