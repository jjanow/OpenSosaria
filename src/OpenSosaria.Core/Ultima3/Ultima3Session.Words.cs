namespace OpenSosaria.Core;

/// <summary>Yell, Other command and the shrines. See docs/re/ultima3/shrines-and-quests.md.</summary>
public sealed partial class Ultima3Session
{
    private enum MagicWord { Evocare, Insert, Dig, Search, Bribe, Pray }
    private const int WordLength = 9;
    private const byte PanelCell = 0x7C;
    /// <summary>The four cards put into Exodus's panels so far. Entering a castle starts again.</summary>
    private int cardsInserted;

    /// <summary>A magic word matches when nothing but spaces stands around it. Letters may be small.</summary>
    private bool IsWord(string typed, MagicWord word)
    {
        var letters = System.Text.Encoding.Latin1.GetString(rules.MagicWord((int)word)).TrimEnd(' ');
        return typed.Trim(' ').ToUpperInvariant() == letters;
    }

    private async Task YellCommand()
    {
        const byte snakeX = 0x0A, snakeNorth = 0x38, snakeSouth = 0x3B;
        const byte pitch = 0xC0, length = 0x40;
        Print(text["command-yell"]);
        if (await ReadMember() is not { } member)
            return;
        if (!member.IsActive)
        {
            Refuse("incapacitated", Unable);
            return;
        }
        Print(text["yell-word"]);
        var typed = await ReadLine(WordLength);
        Write("\n");
        if (!IsWord(typed, MagicWord.Evocare) || (member.MarksAndCards & SnakeMark) == 0 ||
            Place != Ultima3Place.Sosaria || X != snakeX || Y is not (snakeNorth or snakeSouth))
        {
            Print(text["no-effect"]);
            return;
        }
        // The Great Earth Snake lets the party through to its other side.
        Y ^= snakeNorth ^ snakeSouth;
        Report(new Ultima3ClearViewEvent());
        Sound(Transition, Tone(pitch, length), Ultima3Occasion.Snake);
        DrawView();
    }

    private async Task OtherCommand()
    {
        Print(text["command-other"]);
        if (await ReadMember() is not { } member)
            return;
        if (!member.IsActive)
        {
            Refuse("incapacitated", Unable);
            return;
        }
        Print(text["command-word"]);
        var typed = await ReadLine(WordLength + 1);
        Write("\n");
        if (IsWord(typed, MagicWord.Insert))
            await InsertCard(member);
        else if (IsWord(typed, MagicWord.Dig))
            Dig(member);
        else if (IsWord(typed, MagicWord.Search))
            Search(member);
        else if (IsWord(typed, MagicWord.Bribe))
            await Bribe(member);
        else if (IsWord(typed, MagicWord.Pray))
            Pray();
        else
            Print(text["no-effect"]);
    }

    /// <summary>
    /// The panels take Love, Sol, Moons and Death from west to east, each from someone who holds that card. The
    /// wrong panel or the wrong letter kills.
    /// </summary>
    private async Task InsertCard(Ultima3Character member)
    {
        const byte firstPanelX = 0x1E, magicCell = 0xF0, certainDeath = 0xFF;
        const int cards = 4, flashes = 5;
        Print(text["word-direction"]);
        var (directionX, directionY) = await ReadDirection();
        if ((directionX, directionY) == (0, 0))
            return;
        var (x, y) = (Stride(X, directionX), Stride(Y, directionY));
        if (map[x, y] != PanelCell)
        {
            Print(text["no-effect"]);
            return;
        }
        Print(text["insert-which"]);
        var letter = await ReadChoice(WithQuit(new('M', text["choice-card-moons"]), new('D', text["choice-card-death"]),
            new('L', text["choice-card-love"]), new('S', text["choice-card-sol"])));
        Write("\n");
        if (IsQuit(letter))
            return;
        if ((member.MarksAndCards & 1 << cardsInserted) == 0)
        {
            Print(text["no-effect"]);
            return;
        }
        if (x != firstPanelX + cardsInserted || letter != rules.PanelCard(cardsInserted))
        {
            FlashHit(IndexOf(member));
            member.HitPoints = 0;
            Damage(member, certainDeath);
            return;
        }
        cardsInserted++;
        for (var i = 0; i < flashes; i++)
        {
            map[x, y] = magicCell;
            DrawView();
            Sound(Blast);
            map[x, y] = PanelCell;
            DrawView();
            Sound(Blast);
        }
        map[x, y] = Floor;
        DrawView();
        if (cardsInserted == cards)
            await RunExodusEnding();
    }

    /// <summary>Two cells of Sosaria hold the exotic arms, as often as one digs.</summary>
    private void Dig(Ultima3Character member)
    {
        const byte weaponX = 0x21, weaponY = 0x03, armourX = 0x13, armourY = 0x2C;
        if (Place == Ultima3Place.Sosaria && (X, Y) == (weaponX, weaponY))
        {
            member.Weapons[ExoticWeapon] = Ultima3Bcd.Increment(member.Weapons[ExoticWeapon]);
            Party.ExoticWeaponFound = Party.DawnWeaponsSeen = true;
        }
        else if (Place == Ultima3Place.Sosaria && (X, Y) == (armourX, armourY))
        {
            member.Armour[ExoticArmour] = Ultima3Bcd.Increment(member.Armour[ExoticArmour]);
            Party.ExoticArmourFound = Party.DawnArmourSeen = true;
        }
        else
        {
            Print(text["no-effect"]);
            return;
        }
        Print(text["exotics-found"]);
    }

    /// <summary>Each shrine hides one card, chosen like the shrine by the column.</summary>
    private void Search(Ultima3Character member)
    {
        if (tileHere != ShrineTile)
        {
            Print(text["no-effect"]);
            return;
        }
        member.MarksAndCards |= (byte)(1 << (X & ShrineBits));
        Print(text["card-found"]);
    }

    /// <summary>A guard goes away for a hundred gold.</summary>
    private async Task Bribe(Ultima3Character member)
    {
        const ushort price = 0x0100;
        Print(text["word-direction"]);
        var (directionX, directionY) = await ReadDirection();
        if ((directionX, directionY) == (0, 0))
            return;
        var slot = map.FindCreature(Stride(X, directionX), Stride(Y, directionY));
        if (slot < 0 || map.CreatureTiles[slot] != Guard)
        {
            Print(text["no-effect"]);
            return;
        }
        var left = Ultima3Bcd.Subtract(member.Gold, price, out var tooLittle);
        if (tooLittle)
        {
            Print(text["no-gold"]);
            Sound(Unable);
            return;
        }
        member.Gold = left;
        map.CreatureTiles[slot] = 0;
        map[map.CreatureX[slot], map.CreatureY[slot]] = map.CreatureGrounds[slot];
    }

    /// <summary>The circle in Yew answers with the word to yell.</summary>
    private void Pray()
    {
        const byte yewX = 0x22, circleX = 0x30, circleY = 0x30;
        Print(text[Place == Ultima3Place.Towne && Party.SosariaX == yewX && (X, Y) == (circleX, circleY)
            ? "pray-answer" : "no-effect"]);
    }

    private const byte ShrineBits = 3;

    /// <summary>
    /// A hundred gold buys one point of the shrine's attribute, up to the race's limit. What goes over is lost, and
    /// an attribute already above the limit falls to it.
    /// </summary>
    private async Task VisitShrine()
    {
        const byte pitch = 0xD8, length = 0x30;
        Print(text["shrine-enter"]);
        if (await ReadMember() is not { } member)
            return;
        if (!member.IsActive)
        {
            Print(text["incapacitated"]);
            Sound(Unable);
            return;
        }
        Report(new Ultima3PictureEvent("SHRINE.IMG"));
        Party.Place = Ultima3Place.Shrine;
        Print(text["shrine-welcome"]);
        var shrine = X & ShrineBits;
        Print(text[$"shrine-name-{shrine}"]);
        var limit = rules.ShrineLimit(member.Race, shrine);
        Print(text["shrine-offering"]);
        var offering = (byte)(await ReadNumber(2)).Packed;
        if (offering == 0)
            Print(text["shrine-be-off"]);
        else if (offering > member.Gold >> 8)
        {
            Print(text["shrine-cheat"]);
            Sound(Unable);
        }
        else
        {
            var carry = false;
            var left = Ultima3Bcd.Subtract((byte)(member.Gold >> 8), offering, ref carry);
            member.Gold = (ushort)(left << 8 | member.Gold & 0xFF);
            carry = false;
            ref var attribute = ref member.Record[Ultima3Character.AttributesOffset + shrine];
            var sum = Ultima3Bcd.Add(attribute, offering, ref carry);
            attribute = carry || sum > limit ? limit : sum;
            Print(text["shrine-granted"]);
            var index = IndexOf(member);
            Report(new Ultima3FlashMemberEvent(index));
            Report(new Ultima3InvertViewEvent());
            Sound(Transition, Tone(pitch, length), Ultima3Occasion.Blessed);
            Report(new Ultima3InvertViewEvent());
            Report(new Ultima3FlashMemberEvent(index));
        }
        Party.Place = Ultima3Place.Ambrosia;
    }
}
