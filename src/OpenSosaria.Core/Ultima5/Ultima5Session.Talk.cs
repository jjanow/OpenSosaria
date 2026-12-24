namespace OpenSosaria.Core;

/// <summary>Talk: who answers, guards and merchants (overlay TALK). See docs/re/ultima5/talk.md.</summary>
public sealed partial class Ultima5Session
{
    private const byte Quote = (byte)'"', NewLine = (byte)'\n';
    private const byte LookingGlassTile = 0x9D, BedTile = 0xAB;

    /// <summary>Prints between quotation marks.</summary>
    private void Say(string name)
    {
        Put(Quote);
        PrintText(name);
        Put(Quote);
    }

    /// <summary>Counters, tables, fences, doors with windows and the like, over which one can talk (routine bfd4).</summary>
    private bool IsTalkedOver(int row, int column) =>
        State.Cell(row, column) is 0x29 or >= 0x94 and <= 0x9C or 0xA5 or 0xAE or 0xBA or 0xBB or 0xBE or 0xCA or 0xCB;

    /// <summary>Talk (routine c39c).</summary>
    /// <returns>1 if a guard takes offence.</returns>
    internal async Task<int> Talk()
    {
        if (!await ChooseDirection())
            return 0;
        int stepX = State.StepX, stepY = State.StepY, x = State.X + stepX, y = State.Y + stepY;
        if (FindObject(x, y, State.Floor) == 0 && IsTalkedOver(y, x))
            (x, y) = (x + stepX, y + stepY);
        if (FindObject(x, y, State.Floor) == 0)
        {
            PrintText("talk-nobody");
            return 0;
        }
        var person = PersonAt(State.StepX);
        switch (State.Cell(y, x))
        {
            case LookingGlassTile:
                PrintText("talk-no-answer");
                return 0;
            case BedTile:
                PrintText("talk-asleep");
                return 0;
            default:
                return await TalkTo(person);
        }
    }

    /// <summary>A person answers, or speaks first (routine c29e).</summary>
    /// <returns>1 if a guard takes offence.</returns>
    internal async Task<int> TalkTo(int person)
    {
        const byte guard = 0x70;
        const int firstShop = 0x80, guardWords = 0xFF;
        Put(NewLine);
        speaker = person;
        var self = State.Person(person);
        ref var behaviour = ref State.At(0x5D5E + person * 16 + self.Entry);
        if (behaviour == Ultima5Person.StrollsOrGreets)
            behaviour = Ultima5Person.StrollsNear;
        else if (State.Object(self.Object).Tile == guard && ((self.Entry & 1) == 0 || self.Conversation == 0))
        {
            PrintText("talk-guard-silent");
            return 0;
        }
        switch (self.Conversation)
        {
            case 0:
                PrintText("talk-silent");
                return 0;
            case < firstShop:
                await Converse(self.Conversation);
                return 0;
            case Ultima5Person.Frightened:
                Say("talk-afraid");
                Put(NewLine);
                return 0;
            case Ultima5Person.Hateful:
                SendAway(person);
                return 0;
            case guardWords:
                return await AnswerGuard();
        }
        // Merchants work in every second entry of their day.
        if ((self.Entry & 1) != 0 && (ScheduleEntry(State.Hour, person) & 1) != 0)
            await EnterShop(self.Conversation);
        else
        {
            PrintText("talk-merchant");
            PrintText("talk-merchant-when");
        }
        return 0;
    }

    /// <summary>Whether the party refuses to pay a guard (routine c02c).</summary>
    private async Task<bool> RefusesToPay()
    {
        PrintText("talk-pay");
        while (true)
            switch (await ReadCommandKey(Ultima5Input.YesNo))
            {
                case 'Y':
                    PrintText("talk-pays");
                    return false;
                case 'N':
                    PrintText("talk-refuses");
                    return true;
            }
    }

    /// <summary>
    /// A guard stops the party (routine c162). In Blackthorn's castle it wants the password of whoever wears the badge, in one town
    /// half the gold, elsewhere ten gold for each living member.
    /// </summary>
    /// <returns>1 if the guard is not content.</returns>
    private async Task<int> AnswerGuard()
    {
        const byte blackthornsCastle = 0x12, minoc = 5, badge = 0x1D;
        const int tribute = 10;
        if (State.Location == blackthornsCastle)
        {
            if (State.Aura != badge)
                return 1;
            Say("guard-password");
            PrintText("guard-respond");
            var answer = await ReadLine(14);
            Put(NewLine);
            // The program looks at the first four letters only. The whole word is one that the people of the keeps answer to.
            if (!(rules.PlaysAsProgram ? IsSameText(answer.Length > 4 ? answer[..4] : answer, text["password"]) :
                IsSameText(answer, TextAt(files.Read("KEEP.TLK"), rules.FilePlace("password")))))
                return 1;
            Put(NewLine);
            Say("guard-friend");
            Put(NewLine);
            return 0;
        }
        if (State.Location == minoc)
        {
            Say("guard-half");
            if (await RefusesToPay())
                return 1;
            State.Gold /= 2;
        }
        else
        {
            var wanted = 0;
            for (var member = 0; member < State.PartyCount; member++)
                if (State.Character(member).Status != Ultima5Character.Dead)
                    wanted += tribute;
            PrintText("guard-demands");
            PrintNumber(wanted, 2);
            PrintText("guard-tribute");
            if (await RefusesToPay() || (ushort)State.Gold < wanted)
                return 1;
            State.Gold -= (short)wanted;
        }
        ShowParty();
        return 0;
    }

    /// <summary>Whether two words are the same but for capitals (routine bf80). The files set the highest bit of letters.</summary>
    private bool IsSameText(string one, string other) => one.Length == other.Length && FindText(one, other) == 0;

    /// <summary>The kind of shop the party is in (b116), the shop's number of its kind (b114), and the names of both (aafc, aafe).</summary>
    private int shopKind, shopNumber;
    private string shopName = "", keeperName = "";
    private const int ShopsOfAKind = 16;

    /// <summary>A merchant at work (routine c066), by the number of the conversation.</summary>
    private async Task EnterShop(int conversation)
    {
        const int arms = 0, tavern = 1, horses = 2, ships = 3, reagents = 4, guild = 5, healer = 6;
        const int firstKind = 0x81;
        const byte riddenHorse = 0x12;
        if ((State.Vehicle & 0xFE) == riddenHorse && conversation != firstKind + horses)
        {
            PrintText("talk-horse");
            return;
        }
        int member = State.ActivePlayer;
        if (member == None)
        {
            FindFirstAble();
            member = State.StepX;
        }
        shopKind = conversation - firstKind;
        shopNumber = 0;
        while (shopNumber < ShopsOfAKind && rules.ShopLocations[shopKind * ShopsOfAKind + shopNumber] != State.Location)
            shopNumber++;
        shopName = text["shop-name", shopKind * ShopsOfAKind + shopNumber];
        keeperName = text["shop-keeper", shopKind * ShopsOfAKind + shopNumber];
        await (shopKind switch
        {
            arms => VisitArmourer(member),
            tavern => VisitTavern(member),
            horses => VisitStables(member),
            ships => VisitShipwright(member),
            reagents => VisitHerbalist(member),
            guild => VisitGuild(member),
            healer => VisitHealer(member),
            _ => VisitInn(member)
        });
    }
}
