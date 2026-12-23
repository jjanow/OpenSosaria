namespace OpenSosaria.Core;

/// <summary>Inns and healers. See docs/re/ultima4/shops.md.</summary>
public sealed partial class Ultima4Session
{
    private const byte SleepingParty = 0x38;

    // Routine d8dd
    private async Task VisitInn(int shop)
    {
        const int innOfThreeRooms = 3;
        if (Party.Transport != Ultima4Places.OnFoot)
        {
            await Say("inn-no-horses");
            return;
        }
        await Say("inn-welcome");
        await Print(text["inn-name", shop]);
        await Say("inn-i-am");
        await Print(text["inn-owner", shop]);
        await Say("inn-need");
        if (await ReadYesNo() != 'Y')
        {
            NewLine();
            await Print(text["inn-owner", shop]);
            await Say("inn-wrong-place");
            return;
        }
        NewLine();
        await Print(text["inn-room", shop]);
        NewLine();
        (byte X, byte Y, byte Price) room;
        if (shop == innOfThreeRooms)
        {
            var beds = await ReadChoice(text["inn-beds"], '1', '3') - '1';
            if (beds < 0)
                return;
            room = rules.RoomOfThree(beds);
        }
        else
        {
            await Say("inn-take-it");
            var answer = await ReadYesNo();
            if (answer != 'Y')
            {
                if (answer == 'N')
                    await Say("inn-no-better");
                return;
            }
            room = rules.Room(shop);
        }
        if (Party.Gold < room.Price)
        {
            await Say("inn-cannot-pay");
            return;
        }
        Party.Gold -= room.Price;
        ShowGold();
        await Say("inn-good-night");
        if ((Random.Next() & 3) == 0)
            await Say("inn-rats");
        await SpendNight(shop, room.X, room.Y);
    }

    /// <summary>
    /// The night in the inn heals whoever is alive, the poisoned too. It may bring a fight, and one inn has a ghost
    /// (routine d7d6).
    /// </summary>
    private async Task SpendNight(int shop, byte bedX, byte bedY)
    {
        const int hauntedInn = 5, night = 5, leastRest = 100, restSpread = 50;
        const byte ghostRecord = 0x10;
        await Delay(1);
        (Party.X, Party.Y) = (bedX, bedY);
        await Delay(1);
        for (var i = Party.Size - 1; i >= 0; i--)
            if (Party.Members[i].IsAlive)
                Party.Members[i].Status = Ultima4Character.Asleep;
        ShowParty();
        Party.Transport = SleepingParty;
        await Delay(night);
        Party.Transport = Ultima4Places.OnFoot;
        for (var i = Party.Size - 1; i >= 0; i--)
            if (Party.Members[i].Status == Ultima4Character.Asleep)
            {
                Party.Members[i].Status = Ultima4Character.Good;
                Heal(i, Random.Next() % restSpread * 2 + leastRest);
            }
        RegainMagic();
        ShowParty();
        if (Party.Members[0].IsAlive && (Random.Next() & 7) == 0)
            await HandOver("inn", 0, FightAtInn);
        else if (shop == hauntedInn && (Random.Next() & 3) == 0)
        {
            Objects.Shown[0] = Objects.Tile[0] = Ultima4WorldTiles.Ghost;
            (Objects.X[0], Objects.Y[0]) = ((byte)(Party.X - 1), Party.Y);
            (Objects.Behaviour[0], Objects.Talk[0]) = (1, ghostRecord);
        }
        await Say("inn-morning");
    }

    // Routine dc4d
    private async Task VisitHealer(int shop)
    {
        const int bloodNeeded = 400;
        await Say("healer-welcome");
        await Print(text["healer-name", shop]);
        NewLine();
        await PrintHealer();
        await Say("healer-need");
        while (await ReadYesNo() == 'Y')
        {
            NewLine();
            await PrintHealer();
            await Say("healer-services");
            var service = await ReadChoice(text["healer-choice"], 'A', 'C');
            if (service < 0)
                break;
            NewLine();
            await PrintHealer();
            await Say("healer-asks");
            var member = await ReadMember(text["healer-who"]);
            if (member < 0)
                await Say("healer-no-one");
            if (member != -1)
                await (service switch { 'A' => Cure(member), 'B' => CloseWounds(member), _ => Resurrect(member) });
            NewLine();
            await PrintHealer();
            await Say("healer-more");
        }
        if (Party.Members[0].HitPoints >= bloodNeeded)
            await GiveBlood();
        ShowParty();
        NewLine();
        await PrintHealer();
        await Say("healer-farewell");

        Task PrintHealer() => Print(text["healer-owner", shop]);

        // Routine da3e
        async Task<bool> Pay(int price)
        {
            await Say("healer-pay");
            var answer = await ReadYesNo();
            if (answer == 'Y')
            {
                Party.Gold -= (ushort)price;
                ShowGold();
                return true;
            }
            if (answer == 'N')
                await Say("healer-cannot-aid");
            return false;
        }

        // Routine da79
        void ShowHealing(int member)
        {
            const int healingSound = 0xC0;
            InvertView();
            InvertMember(member);
            Sound(Cue.Magic, healingSound);
            InvertMember(member);
            InvertView();
            ShowParty();
        }

        // The answer 0 names nobody, but these three go on. The program then looks at bytes in front of the party's, which
        // are never a sick person's.

        async Task HelpThePoor()
        {
            const int thought = 5;
            await Say("healer-cure-poor");
            await PauseForKey(thought);
            await Say("healer-cure-free");
        }

        // Routine daa2. In the program only this is done for nothing for the poor; the other two are refused.
        async Task Cure(int member)
        {
            const int price = 100;
            if (member < 0 || Party.Members[member].Status != Ultima4Character.Poisoned)
            {
                await Say("healer-not-poisoned");
                return;
            }
            await Say("healer-cure-price");
            if (Party.Gold < price)
                await HelpThePoor();
            else if (!await Pay(price))
                return;
            Party.Members[member].Status = Ultima4Character.Good;
            ShowHealing(member);
        }

        // Routine db29
        async Task CloseWounds(int member)
        {
            const int price = 200;
            if (member < 0 || Party.Members[member].HitPoints == Party.Members[member].MaximumHitPoints)
            {
                await Say("healer-healthy");
                return;
            }
            await Say("healer-heal-price");
            if (Party.Gold < price)
            {
                if (PlaysAsProgram)
                {
                    await Say("healer-heal-poor");
                    return;
                }
                await HelpThePoor();
            }
            else if (!await Pay(price))
                return;
            Party.Members[member].HitPoints = Party.Members[member].MaximumHitPoints;
            ShowHealing(member);
        }

        // Routine db93
        async Task Resurrect(int member)
        {
            const int price = 300;
            if (member < 0 || Party.Members[member].Status != Ultima4Character.Dead)
            {
                await Say("healer-not-dead");
                return;
            }
            await Say("healer-resurrect-price");
            if (Party.Gold < price)
            {
                if (PlaysAsProgram)
                {
                    await Say("healer-resurrect-poor");
                    return;
                }
                await HelpThePoor();
            }
            else if (!await Pay(price))
                return;
            Party.Members[member].Status = Ultima4Character.Good;
            ShowHealing(member);
        }

        // Routine dbf5
        async Task GiveBlood()
        {
            const int blood = 100, sacrifice = 5;
            await Say("healer-blood");
            var answer = await ReadYesNo();
            if (answer == 'Y')
            {
                RaiseKarma(Ultima4Virtue.Sacrifice, sacrifice);
                await Say("healer-blood-thanks");
                Party.Members[0].HitPoints -= blood;
                ShowParty();
                await Delay(1);
            }
            else if (answer == 'N')
            {
                await LowerKarma(Ultima4Virtue.Sacrifice, sacrifice);
                ShowParty();
            }
        }
    }
}

public sealed partial class Ultima4Rules
{
    internal (byte X, byte Y, byte Price) Room(int inn) => (Table("inn-x")[inn], Table("inn-y")[inn], Table("inn-price")[inn]);

    /// <summary>The rooms with one to three beds of the inn that has them.</summary>
    internal (byte X, byte Y, byte Price) RoomOfThree(int room) =>
        (Table("inn-rooms-x")[room], Table("inn-rooms-y")[room], Table("inn-rooms-price")[room]);
}
