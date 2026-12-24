namespace OpenSosaria.Core;

/// <summary>Hole up: a ship's repair, a night in camp, and who comes in it. See docs/re/ultima5/camp.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>The month of the last apparition (588d). It is only written.</summary>
    private ref byte DreamMonth => ref State.At(0x588D);

    /// <summary>Hole up and camp, or repair a ship (routine 3c9a).</summary>
    internal async Task HoleUp()
    {
        const byte onFoot = 0x1C, shipUnderSail = 0x23;
        PrintText("hole-up-and");
        var shown = State.Object(0).Shown;
        if (IsShip(shown))
        {
            PrintText("hole-up-repair");
            if (shown > shipUnderSail)
            {
                if (!await RepairShip())
                    return;
            }
            else
            {
                PrintText("sails-must-be");
                PrintText("sails-lowered");
            }
        }
        else
        {
            PrintText("hole-up-camp");
            var isAbove = State.Location < FirstDungeon;
            if (isAbove && State.Cell(State.Y, State.X) is > 0 and < 4)
                PrintText("land-or-ship");
            else if (isAbove && shown != onFoot)
                PrintText("camp-on-foot");
            else if (!await MakeCamp())
                return;
        }
        SightChanged = 1;
    }

    /// <summary>Five times five minutes pass, and the hull gains one to three points until it has ten.</summary>
    /// <returns>Whether nothing took the party off the ship meanwhile.</returns>
    private async Task<bool> RepairShip()
    {
        const int spells = 5, minutes = 5, enough = 10, sound = 99;
        const byte lowered = 0x24;
        for (var i = 0; i < spells; i++)
        {
            ShowNearShip();
            await MoveCreatures();
            if ((State.Vehicle & 0xFC) != lowered)
                return false;
            PassTime(minutes);
        }
        var ship = State.Object(0);
        do
            ship.Quality = (byte)Math.Min(ship.Quality + Random.Next(3, 1), sound);
        while (ship.Quality < enough);
        PrintText("hull-now");
        PrintNumber(ship.Quality, 2);
        PrintText("hull-end");
        PartyChanged = true;
        return true;
    }

    /// <summary>Asks for the hours and the guard, and camps. Only a member who is well can stand guard.</summary>
    /// <returns>False if the player chose no hours.</returns>
    private async Task<bool> MakeCamp()
    {
        PrintText("how-many-hours");
        int key;
        do
            key = await ReadCommandKey(Ultima5Input.Choice, " 0123456789");
        while (key is not (' ' or >= '0' and <= '9'));
        Put((byte)key);
        Put((byte)'\n');
        if (key is ' ' or '0')
            return false;
        var able = 0;
        for (var index = 0; index < State.PartyCount; index++)
            if (State.Character(index).CanAct)
                able++;
        var guard = able < 2 ? NoMember : await ChooseGuard();
        var hours = key - '0';
        if (State.Location < FirstDungeon)
            await CampOutdoors(hours, guard);
        else
        {
            FightKind = CampFight | DungeonFight;
            EndDungeonView();
            BuildCorridorField();
            await RunFight(hours, guard, FightKind);
            BeginDungeonView(false); // The program gives no argument here. What that may clear is put back at once.
            State.Aside.Slice(Ultima5Object.Length, Ultima5Object.Length).CopyTo(State.Object(1).Record);
            hasCampedInDungeon = rules.PlaysAsProgram;
        }
        return true;
    }

    private async Task<int> ChooseGuard()
    {
        PrintText("set-a-watch");
        int answer;
        do
            answer = await ReadCommandKey(Ultima5Input.YesNo);
        while (answer is not ('Y' or 'N'));
        if (answer == 'N')
        {
            PrintText("watch-no");
            return NoMember;
        }
        PrintText("watch-yes");
        PrintText("who-guards");
        var guard = await ChooseMember();
        Put((byte)'\n');
        if (guard != NoMember && State.Character(guard).Status == Ultima5Character.Good)
            return guard;
        PrintText("none-posted");
        return NoMember;
    }

    /// <summary>A camp in Britannia or the Underworld (routine 6360).</summary>
    internal async Task CampOutdoors(int hours, int guard)
    {
        const int campField = 0;
        LoadField(campField);
        await RunFight(hours, guard, CampFight);
        FindLight();
    }

    /// <summary>
    /// A night in camp (routine bf80). All but the guard lie down. A bard on guard plays first. Each turn is five minutes; once an hour, at its
    /// first turn, someone comes with a chance of 1 in 64. Six hours or more heal those who slept and restore magic, once in fourteen hours.
    /// </summary>
    /// <param name="guard">The member on guard, or <see cref="NoMember"/>.</param>
    /// <returns>Whether a fight begins.</returns>
    internal async Task<bool> Camp(int hours, int guard, int kind)
    {
        const int hoursInDay = 24, minutes = 5, danger = 63;
        var isInDungeon = (kind & DungeonFight) != 0;
        (State.AuraTurns, State.Aura) = (0, 0);
        var active = State.ActivePlayer;
        State.ActivePlayer = None;
        if (isInDungeon)
            BuildField(0, OwnDungeonCell);
        else
            PlaceParty();
        State.Acting = None;
        var songBefore = PlayMusic(Ultima5Music.Rest);
        var end = (hours + State.Hour) % hoursInDay;
        if (guard is >= Ultima5State.PartySize or < NoMember)
            guard = NoMember;
        var isPoisoned = LieDown(guard);
        PrintText("camp-asleep");
        var guardIndex = guard == NoMember ? -1 : FindActor(guard);
        var hour = State.Hour;
        while (end != State.Hour)
        {
            Redraw();
            Regenerate();
            ShowParty();
            if (hour != State.Hour && Random.Next(danger) == 0)
            {
                BeginAmbush(guard, isPoisoned, isInDungeon);
                PlayMusic(songBefore);
                return true;
            }
            hour = State.Hour;
            PassTime(minutes);
            Pause(1);
            if (State.LocationBefore < FirstDungeon)
            {
                State.Location = State.LocationBefore;
                ShowSky();
                State.Location = None;
            }
            if (guardIndex >= 0 && Random.Next(3) == 2)
                WalkGuard(guardIndex);
        }
        await WakeUp(hours, guard, isPoisoned, kind);
        State.ActivePlayer = active;
        ShowParty();
        PlayMusic(songBefore);
        return false;
    }

    /// <summary>The first record in a fight with a number, or 32. A free record has number 0, as the first member has.</summary>
    private int FindActor(int number)
    {
        var index = 0;
        while (index < Ultima5Actor.Count && Actor(index).Number != number)
            index++;
        return index;
    }

    /// <returns>Who is poisoned: they stay awake, and do not heal.</returns>
    private bool[] LieDown(int guard)
    {
        var isPoisoned = new bool[Ultima5State.PartySize];
        var bard = -1;
        for (var member = 0; member < State.PartyCount; member++)
        {
            var character = State.Character(member);
            var index = FindActor(member);
            isPoisoned[member] = character.Status == Ultima5Character.Poisoned;
            if (character.Status is not (Ultima5Character.Good or Ultima5Character.Poisoned or Ultima5Character.Asleep))
                continue;
            if (member != guard)
                PutToSleepUnlessPoisoned(index);
            else if (character.Profession == 'B' && SoundOn)
                bard = index;
        }
        Redraw();
        if (bard < 0)
            return isPoisoned;
        const byte musician = 0x5F;
        const int tune = 52;
        var thing = State.Object(Actor(bard).Thing);
        var (tile, shown) = (thing.Tile, thing.Shown);
        thing.Tile = thing.Shown = musician;
        TuneStep = 1;
        Watch(tune);
        (thing.Tile, thing.Shown) = (tile, shown);
        Redraw();
        return isPoisoned;
    }

    /// <summary>The guard takes a step now and then.</summary>
    private void WalkGuard(int index)
    {
        var actor = Actor(index);
        (State.StepX, State.StepY) = (actor.X, actor.Y);
        switch (Random.Next(3))
        {
            case 0: State.StepY--; break;
            case 1: State.StepY++; break;
            case 2: State.StepX++; break;
            case 3: State.StepX--; break;
        }
        if (!IsOnField(State.StepY, State.StepX) || !CanStandInFight(State.StepY, State.StepX, State.Object(actor.Thing).Tile))
            return;
        MoveActor(index, State.StepX, State.StepY);
        Redraw();
    }

    /// <summary>
    /// Foes come in the night. The generator starts anew from the time of day. A guard wakes all others; without one they sleep on. For the program records without
    /// a member count for the first, whom this can bring back from the dead.
    /// </summary>
    private void BeginAmbush(int guard, bool[] isPoisoned, bool isInDungeon)
    {
        Random.State = TimeSeed();
        var foe = rules.NightFoes[Random.Next(7)];
        PrintText("ambushed");
        if (guard >= 0)
            for (var index = 0; index < Ultima5State.PartySize; index++)
            {
                int member = Actor(index).Number;
                if (member >= State.PartyCount || !rules.PlaysAsProgram && (Actor(index).IsFree || State.Character(member).Status == Ultima5Character.Dead))
                    continue;
                Wake(index);
                State.Character(member).Status = isPoisoned[member] ? Ultima5Character.Poisoned : Ultima5Character.Good;
            }
        ShowParty();
        if (isInDungeon)
            BuildField(1, OwnDungeonCell);
        else
            PlaceFoes(foe, false, true);
    }

    private async Task WakeUp(int hours, int guard, bool[] isPoisoned, int kind)
    {
        const int enoughHours = 6, mostHealed = 63, dreamChance = 25;
        const byte untilNextRest = 14;
        if (State.RestHours != 0 || hours < enoughHours)
            PrintText("camp-no-effect");
        else
        {
            PrintText("party-rested");
            for (var member = 0; member < State.PartyCount; member++)
            {
                var character = State.Character(member);
                if (isPoisoned[member] || character.Status == Ultima5Character.Dead || member == guard)
                    continue;
                character.HitPoints = (short)Math.Min(character.HitPoints + Random.Next(mostHealed, 1), character.MaximumHitPoints);
                RestoreMagic(character);
            }
            if ((kind & (RoomFight | DungeonFight)) == 0 && Random.Next(99) < dreamChance)
            {
                DreamMonth = State.Month;
                await ShowApparition();
            }
            State.RestHours = untilNextRest;
        }
        for (var member = 0; member < State.PartyCount; member++)
            if (State.Character(member).Status == Ultima5Character.Asleep)
                State.Character(member).Status = Ultima5Character.Good;
    }

    /// <summary>Mages and the Avatar have as many magic points as intelligence, bards half as many. Others keep what they had.</summary>
    private static void RestoreMagic(Ultima5Character character) => character.MagicPoints = character.Profession switch
    {
        (byte)'A' or (byte)'M' => character.Intelligence,
        (byte)'B' => (byte)(character.Intelligence >> 1),
        _ => character.MagicPoints
    };

    /// <summary>
    /// Lord British comes in a dream (routine a8e8). He heals all who live, and raises those whose experience is enough for another level.
    /// </summary>
    internal async Task ShowApparition()
    {
        const int apparitionThing = 10, none = -1, textLength = 2000, fifths = 4, fifth = 20;
        const byte oldMan = 0x74;
        PrintText("apparition");
        Cue(Ultima5Cue.Apparition);
        Sweep(6, 2500, 10000, 1, 0xA3C);
        for (var note = 0; note < Ultima5Rules.ApparitionNotes; note++)
            Sweep(13, 200, 5000, 1, rules.ApparitionPitch(note));
        var visitor = State.Object(apparitionThing);
        visitor.X = visitor.Y = FieldMiddle;
        Appear(ObjectTiles | oldMan, oldMan);
        var sleeper = visitor;
        for (var member = 0; member < State.PartyCount; member++)
        {
            var character = State.Character(member);
            if (character.Status != Ultima5Character.Dead)
            {
                character.HitPoints = character.MaximumHitPoints;
                character.Status = Ultima5Character.Good;
                if (FindActor(member) is < Ultima5Actor.Count and var index)
                    sleeper = State.Object(Actor(index).Thing);
                await Bless(character, visitor, sleeper);
            }
            RestoreMagic(character);
            ShowParty();
        }
        PrintText("apparition-speaks");
        var part = State.Karma / fifth;
        var words = files.Read("KARMA.DAT").AsSpan(part < fifths ? rules.KarmaText(part) : rules.FilePlace("karma-best"));
        words = words[..Math.Min(words.Length, textLength)];
        var end = words.IndexOf((byte)0);
        Print(System.Text.Encoding.Latin1.GetString(end == none ? words : words[..end]));
        Put((byte)'"');
        await ReadCommandKey(Ultima5Input.AnyKey);
        PrintText("apparition-goes");
        Appear(State.Cell(FieldMiddle, FieldMiddle), 0);
        Watch(1);
        PassTime(0);

        void Appear(int picture, byte tile)
        {
            visitor.Tile = visitor.Shown = NothingTile;
            DissolveTile(FieldMiddle, FieldMiddle, picture);
            visitor.Tile = visitor.Shown = tile;
        }
    }

    /// <summary>A member stands up in a flash of light. The level is 1 below 100 experience, and one more each time that doubles.</summary>
    private async Task Bless(Ultima5Character character, Ultima5Object visitor, Ultima5Object sleeper)
    {
        const int hitPointsEach = 30, highest = 30, viewStart = 8, viewEnd = 0xB7, strength = 12;
        const ushort chord = 0x157C;
        var letter = text["profession-letters"].IndexOf((char)character.Profession);
        sleeper.Tile = sleeper.Shown = rules.ProfessionTiles[letter < 0 ? text["profession-letters"].Length : letter];
        visitor.Animation = 0;
        Cue(Ultima5Cue.Blessing);
        Watch(1);
        Sweep(13, 200, 5000, 1, chord);
        SetColour(White);
        TurnOver(viewStart, viewStart, viewEnd, viewEnd);
        Sweep(1, 2500, 60000, 1, chord);
        for (var i = 0; i < 3; i++)
        {
            visitor.Animation = 1;
            Watch(1);
        }
        var level = 1;
        for (var experience = (short)character.Experience / 100; experience > 0; experience >>= 1)
            level++;
        if (character.Level == level)
            return;
        character.Level = (byte)level;
        character.HitPoints = character.MaximumHitPoints = (short)(level * hitPointsEach);
        PrintText("hail");
        Print(character.Name);
        PrintText("reward");
        PrintText("now-level");
        PrintNumber(level, 1);
        PrintText("level-and");
        var ability = Random.Next(3, 1);
        PrintText($"gains-{ability}");
        Raise(ref character.Record[strength + ability - 1], 1, highest);
        PrintText("reward-end");
        await ReadCommandKey(Ultima5Input.AnyKey);
        Put((byte)'\n');
    }
}
