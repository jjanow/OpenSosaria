namespace OpenSosaria.Core;

/// <summary>The command loop and the end of a turn outside dungeons and combat. See docs/re/ultima3/world-turns.md.</summary>
public sealed partial class Ultima3Session
{
    private const string SosariaFile = "SOSARIA.ULT", AmbrosiaFile = "AMBROSIA.ULT", PartyFile = "PARTY.ULT";
    private const string Prompt = "\u0010";
    // Raw cells: the tile number times four.
    private const byte Water = 0x00, Grass = 0x04, Brush = 0x08, Forest = 0x0C, TowneCell = 0x18, Floor = 0x20, ChestCell = 0x24,
        ShipCell = 0x2C, WhirlpoolCell = 0x30, MoonGateCell = 0x88;
    private const byte TrammelTurns = 11, FeluccaTurns = 3, LastPhase = 7;
    // The towne that stands only while both moons are new.
    private const byte DawnX = 0x25, DawnY = 0x35;
    private const int ExodusCastle = 1;
    private const byte StoppedByNegateTime = 10, WindTicks = 25;

    private Ultima3Map map = new(new byte[Ultima3Map.Length]);
    private ushort lastCommand;
    private bool creaturesWait;
    private byte negatedTurns;
    private byte whirlpoolCount = 1;
    private byte windCount = WindTicks;

    /// <summary>Where the party is. A shrine and combat replace the place for a while.</summary>
    public Ultima3Place Place => Party.Place;
    public byte X { get; private set; }
    public byte Y { get; private set; }
    /// <summary>The dungeon level, from 0. It is 0 everywhere else.</summary>
    public byte Level { get; private set; }
    public Ultima3Map Map => map;
    /// <summary>The first digit in the moon display: where the moon gate stands.</summary>
    public byte Trammel => map.Trammel;
    /// <summary>The second digit in the moon display: where the moon gate leads.</summary>
    public byte Felucca => map.Felucca;
    public Ultima3Wind Wind { get; private set; }
    public bool SoundOn { get; private set; } = true;
    /// <summary>Nobody can act any more. The original stops here until the machine is restarted.</summary>
    public bool Ended { get; private set; }

    /// <summary>The player has saved with Quit and stopped. <see cref="Ended"/> is set too.</summary>
    public bool HasQuit { get; private set; }

    /// <summary>Loads the party and Sosaria and runs until the first command is needed.</summary>
    public void StartWorld()
    {
        map = new(files.Read(SosariaFile));
        AdvanceMoons();
        (X, Y) = (Party.SosariaX, Party.SosariaY);
        Start(RunWorld);
    }

    /// <summary>The command loop. It ends when everyone is out, the quest is won or the player quits.</summary>
    internal async Task RunWorld()
    {
        DrawView();
        while (!StopWhenAllAreOut())
        {
            Write(Prompt);
            var key = UpperCase(await ReadKey(Ultima3Wait.Command));
            if (key == AttackKey)
            {
                lastCommand = key;
                if (await AttackCommand())
                    continue;
            }
            else if (IsCommand(key))
            {
                lastCommand = key;
                await RunCommand(key);
            }
            else
                Refuse("what", Refused);
            await PlaceTurn();
        }
    }

    private static ushort UpperCase(ushort key) => (byte)key is >= (byte)'a' and <= (byte)'z' ? (ushort)(key - 0x20) : key;

    /// <summary>
    /// The end of a turn. Dungeons and combat have their own, which their loops run. When a creature reaches the
    /// party, the combat takes the place of the rest of this turn and ends with a turn of its own.
    /// </summary>
    private async Task PlaceTurn()
    {
        if (Ended || Place is Ultima3Place.Combat or Ultima3Place.Dungeon)
            return;
        CountMoves(Party.Size);
        if (Place >= Ultima3Place.Towne && (X == 0 || Y == 0))
            await LeaveToSosaria();
        Upkeep();
        if (map[X, Y] == MoonGateCell)
        {
            EnterMoonGate();
            AdvanceMoons();
        }
        else
        {
            AdvanceMoons();
            var cell = map[X, Y];
            if (cell == MoonGateCell)
                EnterMoonGate();
            else if (cell == WhirlpoolCell)
                SinkInWhirlpool();
        }
        if (InExodusCastle)
            BurnInExodusCastle();
        if (await MoveCreatures())
            return;
        DrawView();
    }

    private async Task<bool> MoveCreatures()
    {
        if (Party.Transport != Ultima3Transport.Foot)
        {
            // Riding or sailing leaves the creatures out of every other step.
            creaturesWait = !creaturesWait && lastCommand is (Up or Down or Right or Left);
            if (creaturesWait)
                return false;
        }
        if (negatedTurns != 0)
        {
            negatedTurns--;
            return false;
        }
        if (await CreaturePass())
            return true;
        SpawnCreature();
        return false;
    }

    /// <summary>Returns to the place in Sosaria where the party entered.</summary>
    private Task LeaveToSosaria()
    {
        (X, Y) = (Party.SosariaX, Party.SosariaY);
        edgeless = true;
        Print(text["leave-place"]);
        Party.Place = Ultima3Place.Sosaria;
        map = new(files.Read(SosariaFile));
        SaveParty();
        Level = 0;
        ForgetKeys();
        return Task.CompletedTask;
    }

    private void CountMoves(byte amount)
    {
        var digits = Party.MoveDigits;
        var carry = false;
        digits[0] = Ultima3Bcd.Add(digits[0], amount, ref carry);
        for (var i = 1; carry && i < digits.Length; i++)
        {
            carry = false;
            digits[i] = Ultima3Bcd.Add(digits[i], 1, ref carry);
        }
    }

    /// <summary>
    /// Moves the moons in Sosaria. When Felucca changes, the gate moves to Trammel's new place; Dawn appears as both
    /// moons leave their last phase together and vanishes as both leave their first.
    /// </summary>
    private void AdvanceMoons()
    {
        if (Place == Ultima3Place.Sosaria)
            MoveMoons();
        Report(new Ultima3MoonsEvent(map.Trammel, map.Felucca));
    }

    private void MoveMoons()
    {
        var (trammel, felucca) = (map.Trammel, map.Felucca);
        if ((sbyte)--map.TrammelCount < 0)
        {
            map.TrammelCount = TrammelTurns;
            map.Trammel = (byte)(map.Trammel + 1 & LastPhase);
        }
        if ((sbyte)--map.FeluccaCount < 0)
        {
            map.FeluccaCount = FeluccaTurns;
            map.Felucca = (byte)(map.Felucca + 1 & LastPhase);
        }
        if (felucca == map.Felucca)
            return;
        var gate = rules.MoonGate(trammel);
        map[gate.X, gate.Y] = Grass;
        gate = rules.MoonGate(map.Trammel);
        map[gate.X, gate.Y] = MoonGateCell;
        if ((trammel & felucca) == LastPhase)
            map[DawnX, DawnY] = TowneCell;
        else if ((trammel | felucca) == 0)
            map[DawnX, DawnY] = Forest;
    }

    private void EnterMoonGate()
    {
        const ushort gateTone = 0x20C0;
        DrawView();
        Report(new Ultima3InvertViewEvent());
        (X, Y) = rules.MoonGate(map.Felucca);
        Sound(Transition, gateTone, Ultima3Occasion.MoonGate);
        Report(new Ultima3InvertViewEvent());
        DrawView();
        Report(new Ultima3InvertViewEvent());
        Sound(Transition, gateTone, Ultima3Occasion.MoonGate);
        Report(new Ultima3InvertViewEvent());
    }

    /// <summary>The whirlpool takes the party to Ambrosia, or back from there, always into a ship on return.</summary>
    private void SinkInWhirlpool()
    {
        const byte whirlpoolHomeX = 3, whirlpoolRows = 0x37, whirlpoolFirstRow = 7, ambrosiaX = 0x20, ambrosiaY = 0x36;
        Party.Transport = Ultima3Transport.Whirlpool;
        DrawView();
        Party.Transport = Ultima3Transport.Ship;
        Print(text["whirlpool"]);
        Sound(Sinking);
        if (Place != Ultima3Place.Ambrosia)
        {
            (Party.SosariaX, Party.SosariaY) = (X, Y);
            map[X, Y] = Water;
            map.WhirlpoolX = whirlpoolHomeX;
            map.WhirlpoolY = (byte)(Random.Next(whirlpoolRows) + whirlpoolFirstRow);
            SaveSosaria();
            Report(new Ultima3ClearViewEvent());
            Print(text["into-darkness"]);
            LoadPlace(AmbrosiaFile);
            Party.Transport = Ultima3Transport.Foot;
            (X, Y) = (ambrosiaX, ambrosiaY);
            Party.Place = Ultima3Place.Ambrosia;
            Print(text["awaken-ambrosia"]);
            DrawView();
        }
        else
        {
            Print(text["all-is-dark"]);
            Report(new Ultima3ClearViewEvent());
            map = new(files.Read(SosariaFile));
            Print(text["made-it"]);
            (X, Y) = (Party.SosariaX, Party.SosariaY);
            Party.Place = Ultima3Place.Sosaria;
            Party.Transport = Ultima3Transport.Ship;
            SaveParty();
        }
        ForgetKeys();
    }

    private bool InExodusCastle => Place == Ultima3Place.Castle && Party.SosariaX == rules.PlaceX(ExodusCastle);

    /// <summary>In Exodus's castle time cannot be stopped, and one cell in the view bursts into flame each turn.</summary>
    private void BurnInExodusCastle()
    {
        negatedTurns = 0;
        var cell = Random.Next(ViewSize);
        cell += (byte)(Random.Next(ViewSize) * ViewSize);
        if (cell == ViewCentre)
        {
            DrawView();
            view[cell] = Explosion;
            ShowView();
            BlastParty();
        }
        else if (view[cell] == FloorTile)
        {
            ShowView();
            view[cell] = Explosion;
            ShowView();
            Sound(Blast);
        }
    }

    /// <summary>
    /// The whirlpool's part in the loop that waits for a command. It may take the party. The host calls it before it
    /// looks for a key.
    /// </summary>
    public void Drift()
    {
        if (Waiting == Ultima3Wait.Command && Place == Ultima3Place.Sosaria)
            DriftWhirlpool();
    }

    /// <summary>
    /// The wind's part in a pass. The original makes a pass each time it looks for a key, also when one is there. Not
    /// in dungeons, fights and shrines, nor while a plan is up.
    /// </summary>
    public void TurnWind()
    {
        const byte windRange = 9, windChanges = 5;
        if (Waiting == Ultima3Wait.None || showingPlan
            || Place is Ultima3Place.Dungeon or Ultima3Place.Combat or Ultima3Place.Shrine || --windCount != 0)
            return;
        windCount = WindTicks;
        byte wind;
        do
        {
            wind = Random.Next(windRange);
            if (wind < windChanges)
                break;
            wind -= windChanges - 1;
        }
        while (wind == (byte)Wind);
        Wind = (Ultima3Wind)wind;
    }

    private void DriftWhirlpool()
    {
        const byte driftTicks = 4;
        if (--whirlpoolCount != 0)
            return;
        whirlpoolCount = driftTicks;
        if (Random.Next(rules.DriftDirections) == 0)
            TurnWhirlpool();
        else
        {
            var x = (byte)(map.WhirlpoolX + map.WhirlpoolDriftX & Ultima3Map.Width - 1);
            var y = (byte)(map.WhirlpoolY + map.WhirlpoolDriftY & Ultima3Map.Width - 1);
            var cell = map[x, y];
            if (cell is Water or ShipCell)
            {
                map[x, y] = WhirlpoolCell;
                map[map.WhirlpoolX, map.WhirlpoolY] = Water;
                (map.WhirlpoolX, map.WhirlpoolY) = (x, y);
                if (cell == Water || (x, y) != (X, Y))
                    DrawView();
                if (cell == ShipCell && (x, y) != (X, Y))
                {
                    Sound(Sinking);
                    Print(text["ship-destroyed"]);
                    return;
                }
            }
            else
                TurnWhirlpool();
        }
        if (map.WhirlpoolX != X || map.WhirlpoolY != Y)
            return;
        SinkInWhirlpool();
        Write(Prompt);
    }

    private void TurnWhirlpool() =>
        (map.WhirlpoolDriftX, map.WhirlpoolDriftY) = rules.Drift(Random.Next(rules.DriftDirections));

    /// <summary>Loads another place's map. The moons go on from where they were.</summary>
    private void LoadPlace(string file)
    {
        var (trammel, felucca) = (map.Trammel, map.Felucca);
        map = new(files.Read(file));
        (map.Trammel, map.Felucca) = (trammel, felucca);
    }

    private void SaveParty()
    {
        files.Write(PartyFile, Party.ToFile());
        SaveAutomap();
    }

    private void SaveSosaria()
    {
        files.Write(SosariaFile, map.ToFile());
        SaveParty();
    }

    /// <summary>
    /// Saves when a character dies. Sosaria itself is saved only from there; elsewhere the party is saved as if it
    /// stood where it entered.
    /// </summary>
    private void SaveAfterLoss()
    {
        var place = Place;
        Party.Place = Ultima3Place.Sosaria;
        if (place == Ultima3Place.Sosaria || place == Ultima3Place.Combat && combatPlace == Ultima3Place.Sosaria)
            SaveSosaria();
        else
            SaveParty();
        Party.Place = place;
    }

    private bool StopWhenAllAreOut()
    {
        if (!Ended && !AnyoneActive)
        {
            ReportStatus();
            Print(text["all-out"]);
            SaveAfterLoss();
            Ended = true;
        }
        return Ended;
    }

    private void ForgetKeys() => Report(new Ultima3ForgetKeysEvent());

    private void Refuse(string message, byte cue)
    {
        Print(text[message]);
        Sound(cue);
        ForgetKeys();
    }
}
