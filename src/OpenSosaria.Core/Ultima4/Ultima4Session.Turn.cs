namespace OpenSosaria.Core;

/// <summary>The main loop and the end of a turn. See docs/re/ultima4/program-map.md, "The main loop".</summary>
public sealed partial class Ultima4Session
{
    private const char PromptMark = '\u0010';
    private const byte UnknownCue = 2;
    private const int MaximumHull = 50, PoisonHarm = 2, StarvingHarm = 2, MaximumMagic = 99;
    // Alt with Z, then Ctrl with S.
    private const ushort BeforeShowKarma = 0x2C00, ShowKarma = 0x1F13;
    // The arrows of the IBM's number pad with Shift, by other codes.
    private const ushort ShiftUp = 0x487E, ShiftDown = 0x5060, ShiftRight = 0xF400, ShiftLeft = 0x4B7C;
    private bool takesTurn = true;

    /// <summary>Good or poisoned: able to act (routine 0e82).</summary>
    private bool CanAct(int member) =>
        member < Party.Size && Party.Members[member].Status is Ultima4Character.Good or Ultima4Character.Poisoned;

    /// <summary>Whether anyone can act. When all are dead, the party is revived first (routine 10fd).</summary>
    private async Task<bool> AnyoneActs()
    {
        for (var i = 0; i < Party.Size; i++)
            if (Party.Members[i].IsAlive)
                return Enumerable.Range(0, Party.Size).Any(CanAct);
        await Die();
        return false;
    }

    /// <summary>
    /// Plays Britannia, its townes and its dungeons from the saved place (routine 191e). Inside a towne or castle nobody
    /// can save, so a party that is not in a dungeon is outdoors.
    /// </summary>
    internal async Task RunWorld()
    {
        HasLineOfSight = Party.Lit == 0;
        PrepareMoonGate();
        NewLine();
        ShowParty();
        LoadSurroundings();
        if (Party.Location is < Ultima4Places.FirstDungeon or > Ultima4Places.LastDungeon)
        {
            Party.Location = 0;
            Play(Ultima4Music.Place);
        }
        else
            try
            {
                await HandOver("saved dungeon", 0, ResumeDungeon);
            }
            catch (TurnsRestart)
            {
                // The party died there and goes on in Lord British's castle.
            }
        Drain();
        await PlayTurns();
    }

    /// <summary>The main loop (from 1993), which has no end.</summary>
    internal async Task PlayTurns()
    {
        ushort lastKey = 0;
        while (true)
            try
            {
                Redraw();
                await HandOver("hazard", 0, MeetHazard);
                if (!await AnyoneActs())
                    await Print(text["asleep"]);
                else
                {
                    Put(PromptMark);
                    var key = await ReadKey(Ultima4Input.Command, "ABCDEFGHIJKLMNOPQRSTUVWXYZ", Ultima4Wait.Command);
                    var before = lastKey;
                    lastKey = key;
                    await RunCommand(key, before);
                }
                if (takesTurn)
                    await EndTurn();
                else
                    Redraw();
                takesTurn = true;
            }
            catch (TurnsRestart)
            {
            }
    }

    /// <summary>
    /// Everybody is dead. Lord British calls the party back to his castle, without weapons and armour and with little gold
    /// (routine 0eb1). The turns then start over.
    /// </summary>
    private async Task Die()
    {
        const int pause = 5, middle = 25, nameWidth = 12, food = 20099, gold = 200;
        for (var i = Party.Size - 1; i >= 0; i--)
            (Party.Members[i].Status, Party.Members[i].HitPoints) = (Ultima4Character.Dead, 0);
        Play(Ultima4Music.Silence);
        ClearParty();
        ShowParty();
        await Delay(pause);
        Report(new Ultima4ClearViewEvent());
        Scene = Ultima4Scene.Picture;
        for (var i = 0; i < 5; i++)
        {
            await Print(text["death", i]);
            await Delay(pause);
        }
        await Say("death-voice");
        var name = Party.Members[0].Name;
        Column = middle + (nameWidth - name.Length >> 1);
        await Print(name);
        NewLine();
        await Delay(pause);
        await Say("death-motion");
        await Delay(pause);
        Party.Transport = Ultima4Places.OnFoot;
        (Party.X, Party.Y) = (19, 8);
        (Party.OtherX, Party.OtherY) = (0x56, 0x6C);
        if (Party.Location == 0)
            files.Write(OutdoorObjectsFile, Objects.ToFile());
        LoadPlaceFile(text["castle-upstairs"]);
        Scene = Ultima4Scene.Building;
        (Party.Location, Party.Lit) = (Ultima4Places.Castle, 0);
        Play(Ultima4Music.Audience);
        (Aura, AuraTurns, Effect) = (NoAura, 0, 0);
        HasLineOfSight = true;
        gallops = false;
        SceneBefore = Ultima4Scene.Outdoors;
        Redraw();
        MoveMoons();
        await Say("death-revived");
        for (var i = Party.Size - 1; i >= 0; i--)
        {
            var member = Party.Members[i];
            (member.Status, member.HitPoints) = (Ultima4Character.Good, member.MaximumHitPoints);
        }
        Clear(Party.Weapons);
        Clear(Party.Armours);
        (Party.Food, Party.Gold) = (food, gold);
        ShowParty();
        Drain();
        throw new TurnsRestart();

        static void Clear(Ultima4Words stock)
        {
            for (var i = 0; i < stock.Count; i++)
                stock[i] = 0;
        }
    }

    private Task RunCommand(ushort key, ushort lastKey) => key switch
    {
        Up or ShiftUp => GoNorth(),
        Down or ShiftDown => GoSouth(),
        Right or ShiftRight => GoEast(),
        Left or ShiftLeft => GoWest(),
        Space => Print(text["pass"]),
        ShowKarma when lastKey == BeforeShowKarma => ShowKarmaNumbers(),
        _ => UpperCase(key) switch
        {
            'A' => Attack(), 'B' => Board(), 'C' => HandOver("cast", 0, Cast), 'D' => Descend(), 'E' => EnterPlace(), 'F' => Fire(), 'G' => GetChest(),
            'H' => HandOver("camp", 0, HoleUp), 'I' => Ignite(), 'J' => Jimmy(), 'K' => Klimb(), 'L' => Locate(), 'M' => HandOver("mix", 0, Mix), 'N' => NewOrder(),
            'O' => Open(), 'P' => Peer(), 'Q' => Quit(), 'R' => ReadyWeapon(), 'S' => Search(), 'T' => Talk(), 'U' => Use(),
            'V' => ToggleVolume(), 'W' => WearArmour(), 'X' => Xit(), 'Y' => Yell(), 'Z' => ShowStats(),
            _ => RefuseCommand()
        }
    };

    private Task ShowKarmaNumbers()
    {
        PrintKarma();
        return Task.CompletedTask;
    }

    private async Task RefuseCommand()
    {
        await Print(text["bad-command"]);
        Sound(UnknownCue);
        takesTurn = false;
    }

    /// <summary>The end of a turn anywhere but in a fight (routine 1c53).</summary>
    private async Task EndTurn()
    {
        await AnyoneActs();
        if (Party.Hull < MaximumHull && (Random.Next() & 3) == 0)
            Party.Hull++;
        for (var i = 0; i < Party.Size; i++)
        {
            var member = Party.Members[i];
            if (member.Status == Ultima4Character.Asleep && (Random.Next() & 7) == 0)
                member.Status = Ultima4Character.Good;
            if (member.Status == Ultima4Character.Poisoned)
            {
                Harm(i, PoisonHarm);
                FlashMember(i);
            }
        }
        if (Eat(Party.Size))
        {
            await Print(text["starving"]);
            for (var i = 0; i < Party.Size; i++)
                if (Party.Members[i].IsAlive)
                    Harm(i, StarvingHarm);
            FlashParty();
        }
        RegainMagic();
        if (Party.Lit == 0)
        {
            await SweepWhirlpools();
            await MoveCreatures();
            SpawnCreatures();
            await SweepWhirlpools();
        }
        Party.Moves++;
        if (AuraTurns != 0 && --AuraTurns == 0)
            Aura = NoAura;
        ShowParty();
        CloseDoor();
    }

    private void FlashMember(int member)
    {
        InvertMember(member);
        Sound(HarmCue);
        InvertMember(member);
    }

    private void FlashParty()
    {
        for (var i = Party.Size - 1; i >= 0; i--)
            InvertMember(i);
        Sound(HarmCue);
        for (var i = Party.Size - 1; i >= 0; i--)
            InvertMember(i);
    }

    /// <summary>Gives everyone alive a magic point, up to what profession and intelligence allow (routine 13b6).</summary>
    private void RegainMagic()
    {
        for (var i = Party.Size - 1; i >= 0; i--)
        {
            var member = Party.Members[i];
            if (!member.IsAlive)
                continue;
            var intelligence = member.Intelligence;
            var limit = Math.Min(MaximumMagic, member.Profession switch
            {
                Ultima4Profession.Mage => intelligence * 2,
                Ultima4Profession.Druid => intelligence / 2 + intelligence,
                Ultima4Profession.Bard or Ultima4Profession.Paladin or Ultima4Profession.Ranger => intelligence,
                Ultima4Profession.Tinker => intelligence / 2,
                _ => 0
            });
            member.MagicPoints = (ushort)Math.Min(member.MagicPoints + 1, limit);
        }
    }

    /// <summary>Runs one shared routine by the name the replay script gives it.</summary>
    internal async Task RunShared(string routine, int[] arguments)
    {
        switch (routine)
        {
            case "redraw": Redraw(); break;
            case "party": ShowParty(); break;
            case "drain": Drain(); break;
            case "magic": RegainMagic(); break;
            case "wait-key": await ReadKey(Ultima4Input.AnyKey, wait: Ultima4Wait.AnyKey); break;
            case "delay": await Delay(arguments[0], arguments[1] != 0); break;
            case "direction": await ReadDirection(text["member-one"]); break;
            case "choice": await ReadChoice(text["member-one"], (char)arguments[1], (char)arguments[0]); break;
            case "yes-no": await ReadYesNo(); break;
            default: throw new ArgumentException($"Unknown routine '{routine}'.", nameof(routine));
        }
    }
}
