namespace OpenSosaria.Core;

/// <summary>What lies hidden in the world and what it is used for. See docs/re/ultima4/items.md.</summary>
public sealed partial class Ultima4Session
{
    private const int WordLength = 10;

    // The order of the program's list of search places (2920).
    private enum Find
    {
        MandrakeNorth, MandrakeSouth, NightshadeNorth, NightshadeSouth, Bell, Horn, Wheel, Skull, BlackStone, WhiteStone, Book, Candle,
        Telescope, Armour, Weapons, FirstRune
    }

    /// <summary>Searches the party's cell (routine 913a).</summary>
    private async Task Search()
    {
        await Say("search");
        if (IsAloft)
        {
            await RefuseDriftOnly();
            return;
        }
        var newMoons = Party.Trammel == 0 && Party.Felucca == 0;
        switch ((Find)rules.SearchPlace(Party.Location, Party.X, Party.Y))
        {
            case (Find)(-1): await Say("search-nothing"); break;
            case Find.MandrakeNorth or Find.MandrakeSouth: await PickHerb(7, "find-mandrake"); break;
            case Find.NightshadeNorth or Find.NightshadeSouth: await PickHerb(6, "find-nightshade"); break;
            case Find.Bell: await TakeItem(Ultima4Items.Bell, "find-bell"); break;
            case Find.Horn: await TakeItem(Ultima4Items.Horn, "find-horn"); break;
            case Find.Wheel: await TakeItem(Ultima4Items.Wheel, "find-wheel"); break;
            case Find.Skull when !newMoons || Has(Ultima4Items.SkullDestroyed): await Say("search-nothing"); break;
            case Find.Skull: await TakeItem(Ultima4Items.Skull, "find-skull"); break;
            case Find.BlackStone when !newMoons: await Say("search-nothing"); break;
            case Find.BlackStone: await TakeStone(0x80, "find-black-stone"); break;
            case Find.WhiteStone: await TakeStone(0x40, "find-white-stone"); break;
            case Find.Book: await TakeItem(Ultima4Items.Book, "find-book"); break;
            case Find.Candle: await TakeItem(Ultima4Items.Candle, "find-candle"); break;
            case Find.Telescope: await LookThroughTelescope(); break;
            case Find.Armour: await TakeMysticGear(Party.Armours, 7, "find-armour"); break;
            case Find.Weapons: await TakeMysticGear(Party.Weapons, 15, "find-weapons"); break;
            default: await TakeRune(); break;
        }
    }

    /// <summary>A find is an honor, and the time of the last one is kept (routine 8d4b).</summary>
    private async Task AnnounceFind()
    {
        const int reward = 5;
        await Say("find");
        RaiseKarma(Ultima4Virtue.Honor, reward);
        Party.LastReagent = FindTime;
    }

    private ushort FindTime => (ushort)(Party.Moves & 0xF0);

    /// <summary>
    /// Mandrake and nightshade grow when both moons are new, once in a stretch of 16 turns (routines 8daa, 8de0, 8d6d).
    /// </summary>
    private async Task PickHerb(int herb, string name)
    {
        if (Party.Trammel != 0 || Party.Felucca != 0 || FindTime == Party.LastReagent)
        {
            await Say("search-nothing");
            return;
        }
        await AnnounceFind();
        await Say(name);
        var reagents = Party.Reagents;
        reagents[herb] += (ushort)((Random.Next() & 7) + 2);
        if (reagents[herb] <= MaximumStock)
            return;
        reagents[herb] = MaximumStock;
        await Say("find-dropped");
        Sound(Refused);
    }

    // Routines 8e16 to 8ea8, 8f51 and 8f81
    private async Task TakeItem(ushort item, string name)
    {
        if (Has(item))
        {
            await Say("search-nothing");
            return;
        }
        Party.Items |= item;
        await RewardFind(name, 400);
    }

    // Routines 8ee8 and 8f21
    private async Task TakeStone(byte stone, string name)
    {
        if ((Party.Stones & stone) != 0)
        {
            await Say("search-nothing");
            return;
        }
        Party.Stones |= stone;
        await RewardFind(name, 200);
    }

    private async Task RewardFind(string name, int experience)
    {
        await AnnounceFind();
        await Say(name);
        AddExperience(0, experience);
    }

    /// <summary>Mystic armour and weapons show themselves to an Avatar who has none in store (routines 9027, 9076).</summary>
    private async Task TakeMysticGear(Ultima4Words stock, int kind, string name)
    {
        const int found = 8;
        if (stock[kind] != 0 || !IsAvatar)
        {
            await Say("search-nothing");
            return;
        }
        stock[kind] = found;
        await RewardFind(name, 400);
    }

    /// <summary>Whether all eighths are won.</summary>
    private bool IsAvatar => Enumerable.Range(0, Ultima4Party.Virtues).All(i => Party.Karma[i] == 0);

    // Routine 90c5
    private async Task TakeRune()
    {
        var (virtue, bit) = rules.RuneOf(Party.Location);
        if ((Party.Runes & bit) != 0)
        {
            await Say("search-nothing");
            return;
        }
        Party.Runes |= bit;
        await AnnounceFind();
        await Say("find-rune");
        await Print(text["virtue-name", virtue]);
        await Say("find-rune-end");
        AddExperience(0, 100);
    }

    /// <summary>The telescope of the Lycaeum shows any towne from above (routine 8fb1).</summary>
    private async Task LookThroughTelescope()
    {
        await Say("telescope");
        var letter = await ReadChoice(text["telescope-choice"], 'A', 'P');
        if (letter < 0)
            return;
        // Only the cells change for the while, not the people.
        LoadPlaceCells(letter - 'A');
        await ShowMap(false);
        LoadPlaceCells(Party.Location - 1);
    }

    private void LoadPlaceCells(int place) => files.Read(text["place-file", place]).AsSpan(0, Cells.Length).CopyTo(Cells);

    /// <summary>Uses an item, which is typed by its name (routine 07ae).</summary>
    private async Task Use()
    {
        await Say("use");
        Play(Ultima4Music.Silence);
        var word = await ReadLine(WordLength);
        NewLine();
        var item = 0;
        while (item < 10 && !SameWord(text["use-word", item], word, WordLength + 2))
            item++;
        switch (item)
        {
            case 0 or 1: await HandOver("stones", 0, UseStones); break;
            case 2: await UseInAbyssRite(Ultima4Items.Bell, 0, Ultima4Items.BellUsed, "use-bell"); break;
            case 3: await UseInAbyssRite(Ultima4Items.Book, Ultima4Items.BellUsed, Ultima4Items.BookUsed, "use-book"); break;
            case 4:
                if (await UseInAbyssRite(Ultima4Items.Candle, Ultima4Items.BookUsed, Ultima4Items.CandleUsed, "use-candle"))
                    Quake();
                break;
            // The key works by itself, in the Abyss.
            case 5 or 6: await Say(Has(Ultima4Items.AllKeys) ? "use-no-place" : "use-none"); break;
            case 7: await SoundHorn(); break;
            case 8: await MountWheel(); break;
            case 9: await UseSkull(); break;
            default: await Say("use-unknown"); break;
        }
        Play(Scene is Ultima4Scene.Combat or Ultima4Scene.Camp or Ultima4Scene.DungeonRoom ? Ultima4Music.Fight : Ultima4Music.Resume);
    }

    private void Quake()
    {
        Sound(HarmCue);
        Shake();
    }

    /// <summary>Bell, book and candle, in this order, open the Abyss (routines 0487, 04c0, 0501).</summary>
    private async Task<bool> UseInAbyssRite(ushort item, ushort before, ushort done, string name)
    {
        if (!Has(item))
            await Say("use-none");
        else if (!IsAtAbyss || before != 0 && !Has(before))
            await Say("use-no-effect");
        else
        {
            Party.Items |= done;
            await Say(name);
            return true;
        }
        return false;
    }

    /// <summary>The silver horn keeps the daemons of Humility's shrine away for ten turns (routine 0553).</summary>
    private async Task SoundHorn()
    {
        const int turns = 10;
        if (!Has(Ultima4Items.Horn))
            await Say("use-none");
        else if (Party.Location != 0)
            await Say("use-no-effect");
        else
        {
            await Say("use-horn");
            (Aura, AuraTurns) = (HornAura, turns);
            ShowParty();
        }
    }

    /// <summary>The wheel of H.M.S. Cape strengthens a ship whose hull is whole (routine 058c).</summary>
    private async Task MountWheel()
    {
        const int strongHull = 99;
        if (!Has(Ultima4Items.Wheel))
            await Say("use-none");
        else if (Party.Location != 0 || !IsSailing || Party.Hull != MaximumHull)
            await Say("use-no-effect");
        else
        {
            await Say("use-wheel");
            Party.Hull = strongHull;
            ShowParty();
        }
    }

    /// <summary>
    /// Mondain's skull kills everybody near, at the cost of all virtues. Thrown into the Abyss it raises them (routine
    /// 05ce). Either way it is gone.
    /// </summary>
    private async Task UseSkull()
    {
        const int reward = 10, sin = 5;
        if (!Has(Ultima4Items.Skull))
        {
            await Say("use-none");
            return;
        }
        if (IsAtAbyss)
        {
            await Say("use-skull-destroy");
            Party.Items |= Ultima4Items.SkullDestroyed;
            for (var i = 0; i < Ultima4Party.Virtues; i++)
                RaiseKarma((Ultima4Virtue)i, reward);
            QuakeThrice();
        }
        else
        {
            await Say("use-skull");
            QuakeThrice();
            for (var i = Party.Location == 0 && Scene < Ultima4Scene.Combat ? Ultima4Objects.Creatures - 1 : LastObject; i >= 0; i--)
                if (Objects.Tile[i] != Ultima4WorldTiles.LordBritish)
                    PutOffObject(i);
            if (Scene >= Ultima4Scene.Combat)
                DestroyFoes();
            Redraw();
            for (var i = 0; i < Ultima4Party.Virtues; i++)
                await LowerKarma((Ultima4Virtue)i, sin);
            ShowParty();
        }
        Party.Items = (ushort)(Party.Items & ~Ultima4Items.Skull);
    }

    private void QuakeThrice()
    {
        Quake();
        InvertView();
        Quake();
        InvertView();
        Quake();
    }
}

public sealed partial class Ultima4Rules
{
    /// <summary>The number of the hidden thing at a place, or -1. An entry has five bytes (2920).</summary>
    internal int SearchPlace(int location, byte x, byte y)
    {
        const int length = 5;
        var places = Table("search-places");
        for (var i = 0; (i + 1) * length <= places.Length; i++)
            if (places[i * length] == location && places[i * length + 1] == x && places[i * length + 2] == y)
                return i;
        return -1;
    }

    /// <summary>The rune hidden in a towne and its bit (2904).</summary>
    internal (int Virtue, byte Bit) RuneOf(int location)
    {
        var runes = Table("rune-places");
        var virtue = Ultima4Party.Virtues - 1;
        while (virtue > 0 && runes[virtue * 2] != location)
            virtue--;
        return (virtue, runes[virtue * 2 + 1]);
    }
}
