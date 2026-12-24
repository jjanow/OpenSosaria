using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Cast, and what spells, scrolls and potions share (overlays CAST and CAST2). See docs/re/ultima5/magic.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>How a spell or a thing ended. The two last ones are told to the player.</summary>
    internal enum MagicResult { Told = -1, Failed = 0, Succeeded = 1 }

    private const int NoSpell = -1, UnknownSpell = -2, SpellsInCircle = 6;
    private const byte Doom = 0x28;

    /// <summary>
    /// Cast (CAST_cd3a). The mixture is used up in any case, the magic points if they suffice. Only then the caster's level is looked at.
    /// </summary>
    /// <returns>What it means for the turn. A gate that was opened takes none.</returns>
    internal async Task<int> Cast()
    {
        (SpellPower, IsMagicAttack) = (1, 1);
        var caster = await ChooseActor();
        if (caster < 0)
            return caster;
        PrintText("cast-name");
        var spell = await ChooseSpell();
        if (spell < 0)
        {
            PrintText(spell == NoSpell ? "cast-none" : "cast-unknown");
            return Refused;
        }
        var circle = spell / SpellsInCircle + 1;
        SpellPower = (byte)circle;
        // In a fight the location is another; the fight's own command looks after the palace.
        if (State.Location == Stonegate || State.Location == BlackthornsPalace && State.Crown == 0)
        {
            PrintText("cast-absorbed");
            SoundAbsorbed();
            return TurnWithoutPeople;
        }
        var here = State.IsOutdoors ? Ultima5SpellPlaces.Outdoors : State.IsInFight ? Ultima5SpellPlaces.Fight :
            State.IsInDungeon ? Ultima5SpellPlaces.Dungeon : Ultima5SpellPlaces.Place;
        if ((rules.SpellPlaces(spell) & here) == 0)
        {
            PrintText("cast-not-here");
            SoundFailure();
            return TurnWithoutPeople;
        }
        if (State.Spells(spell) == 0)
        {
            PrintText("cast-none-mixed");
            return Refused;
        }
        State.Spells(spell)--;
        var character = State.Character(caster);
        var result = MagicResult.Failed;
        if (character.MagicPoints < circle)
            PrintText("cast-too-weak");
        else
        {
            character.MagicPoints -= (byte)circle;
            if (character.Level >= circle)
                result = await TakeEffect((Ultima5Spell)spell);
        }
        if (result == MagicResult.Succeeded)
            PrintText("cast-success");
        else if (result == MagicResult.Failed)
        {
            PrintText("cast-failed");
            SoundFailure();
        }
        return (Ultima5Spell)spell == Ultima5Spell.GateTravel && result == MagicResult.Told ? NoTurn : TurnTaken;
    }

    private async Task<MagicResult> TakeEffect(Ultima5Spell spell)
    {
        int caster = State.Acting;
        switch (spell)
        {
            case Ultima5Spell.Light:
                LightView(100);
                SoundSpell(1);
                return MagicResult.Told;
            case Ultima5Spell.GreatLight:
                LightView(255);
                SoundSpell(3);
                return MagicResult.Told;
            case Ultima5Spell.MagicMissile: return await CastAt(Ultima5Attack.MagicMissile);
            case Ultima5Spell.Fireball: return await CastAt(Ultima5Attack.Fireball);
            case Ultima5Spell.Kill: return await CastAt(Ultima5Attack.Death);
            case Ultima5Spell.Awaken: return await Awaken();
            case Ultima5Spell.Cure: return await CurePoison();
            case Ultima5Spell.Heal: return await CastHeal();
            case Ultima5Spell.GreatHeal: return await CastGreatHeal();
            case Ultima5Spell.Vanish: return await MakeVanish();
            case Ultima5Spell.Open: return await OpenByMagic();
            case Ultima5Spell.RepelUndead: return Frighten(undeadOnly: true);
            case Ultima5Spell.Fear: return Frighten(undeadOnly: false);
            case Ultima5Spell.ChangeWind:
                CallWind(isScroll: false, await ChooseSpellCell());
                return MagicResult.Told;
            case Ultima5Spell.Locate:
                SoundSpell(2);
                ShowPosition();
                return MagicResult.Told;
            case Ultima5Spell.SummonAnimal: return SummonAnimal();
            case Ultima5Spell.CreateFood: return CreateFood();
            case Ultima5Spell.FireField: return await CastField(Ultima5Attack.FireField);
            case Ultima5Spell.PoisonField: return await CastField(Ultima5Attack.PoisonField);
            case Ultima5Spell.SleepField: return await CastField(Ultima5Attack.SleepField);
            case Ultima5Spell.EnergyField: return await CastField(Ultima5Attack.EnergyField);
            case Ultima5Spell.Blink: return State.IsInFight ? BlinkInFight() : await Blink();
            case Ultima5Spell.DispelField: return await DispelField(isSpell: true);
            case Ultima5Spell.Protection: return Enchant(ProtectionAura, turns: 20, sound: 4);
            case Ultima5Spell.Quickness: return Enchant(Quickness, turns: 30, sound: 5);
            case Ultima5Spell.Confusion: return Enchant(ConfusionAura, turns: 20, sound: 6);
            case Ultima5Spell.NegateMagic: return Enchant(NegationAura, turns: 10, sound: 6);
            case Ultima5Spell.Up: return PassThroughFloor(-1);
            case Ultima5Spell.Down: return PassThroughFloor(1);
            case Ultima5Spell.Reveal: return Reveal();
            case Ultima5Spell.Swarm: return SummonSwarm();
            // The manual allows both everywhere, but dungeons have no doors with locks.
            case Ultima5Spell.MagicLock or Ultima5Spell.MagicUnlock when State.IsInDungeon:
                SoundSpell(5);
                return MagicResult.Failed;
            case Ultima5Spell.MagicLock: return await LockByMagic();
            case Ultima5Spell.MagicUnlock:
                var unlocked = await UnlockByMagic();
                if (unlocked != MagicResult.Told)
                    SoundSpell(5);
                return unlocked;
            case Ultima5Spell.Sleep: return await CastCloud(CloudKind.Sleep, caster);
            case Ultima5Spell.PoisonWind: return await CastCloud(CloudKind.Poison, caster);
            case Ultima5Spell.FlameWind: return await CastCloud(CloudKind.Fire, caster);
            case Ultima5Spell.DeathWind: return await CastCloud(CloudKind.Death, caster);
            case Ultima5Spell.Tremor: return ShakeFoes();
            case Ultima5Spell.XRay:
                SoundSpell(6);
                ShowThroughWalls();
                return MagicResult.Told;
            case Ultima5Spell.Charm: return await Charm();
            case Ultima5Spell.Polymorph: return await Polymorph();
            case Ultima5Spell.Invisibility: return Disappear();
            case Ultima5Spell.Clone: return await Clone();
            case Ultima5Spell.View:
                SoundSpell(7);
                await ViewAround();
                return MagicResult.Told;
            case Ultima5Spell.Resurrect:
                var revived = Revive(Reviver.Spell, await ChooseSpellMember());
                ShowParty();
                return revived;
            case Ultima5Spell.SummonDaemon: return SummonDaemon(isScroll: false);
            case Ultima5Spell.GateTravel: return await TravelByGate();
            default: return StopTime();
        }
    }

    /// <summary>
    /// A spell by the first letters of its syllables (CAST2_e2be), four at most, in any order. A letter typed twice counts once. Enter and Space end,
    /// Backspace takes a syllable back.
    /// </summary>
    /// <returns>Its number, <see cref="NoSpell"/> after Escape or without a syllable, or <see cref="UnknownSpell"/>.</returns>
    internal async Task<int> ChooseSpell()
    {
        const int most = 4, lastColumn = 13;
        var typed = new List<(char Letter, int Column)>();
        for (var isDone = false; !isDone;)
        {
            var key = await ReadCommandKey(Ultima5Input.Text);
            switch (key & 0xFF)
            {
                case Ultima5Keys.Escape:
                    return NoSpell;
                case Ultima5Keys.Enter or Ultima5Keys.Space:
                    isDone = true;
                    break;
                case Ultima5Keys.Backspace when typed.Count > 0:
                    var (last, column) = typed[^1];
                    MoveCursor(Current.Column == 0 ? Current.Row - 1 : Current.Row, column);
                    foreach (var _ in Syllable(last))
                        Put((byte)' ');
                    MoveCursor(Current.Row, column);
                    typed.RemoveAt(typed.Count - 1);
                    break;
                case >= 'A' and <= 'Z' and not ('J' or 'O') and var letter when typed.Count < most:
                    if (Current.Column + Syllable((char)letter).Length > lastColumn)
                        Put((byte)'\n');
                    typed.Add(((char)letter, Current.Column));
                    Print(Syllable((char)letter));
                    Put((byte)' ');
                    break;
            }
        }
        if (typed.Count == 0)
            return NoSpell;
        Put((byte)'\n');
        var letters = string.Concat(typed.Select(syllable => syllable.Letter).Distinct().Order());
        for (var spell = 0; spell < Ultima5State.SpellKinds; spell++)
            if (text["spell-letters", spell] == letters)
                return spell;
        return UnknownSpell;

        string Syllable(char letter) => text["syllable", letter - 'A'];
    }

    /// <summary>A member for a spell, a scroll or a potion (CAST2_e27e), or less than 0.</summary>
    private async Task<int> ChooseSpellMember()
    {
        PrintText("cast-who");
        var member = await ChooseMember();
        Print(member < 0 ? text["cast-nobody"] : State.Character(member).Name);
        if (Current.Column != 0)
            Put((byte)'\n');
        return member;
    }

    /// <summary>
    /// The cell next to the party, or to the one who acts in a fight (CAST2_e4e6), left in StepX and StepY.
    /// </summary>
    /// <returns>The arrow, or 0 for Space.</returns>
    internal async Task<int> ChooseSpellCell()
    {
        var actor = Actor(State.Acting & Ultima5Actor.Count - 1);
        (State.StepX, State.StepY) = State.IsInFight ? (actor.X, actor.Y) : (State.X, State.Y);
        PrintText("cast-direction");
        while (true)
            switch (await ReadCommandKey(Ultima5Input.Direction))
            {
                case West:
                    PrintText("cast-west");
                    State.StepX--;
                    return West;
                case East:
                    PrintText("cast-east");
                    State.StepX++;
                    return East;
                case North:
                    PrintText("cast-north");
                    State.StepY--;
                    return North;
                case South:
                    PrintText("cast-south");
                    State.StepY++;
                    return South;
                case ' ':
                    PrintText("cast-pass");
                    return 0;
            }
    }

    /// <summary>The view flashes and a tone rises and falls, higher and longer with the circle (CAST2_e1e0). The regalia have a sound of their own.</summary>
    private void SoundSpell(int circle)
    {
        const int circles = 8;
        if (circle > circles)
        {
            Sweep(1, 300, 65000, 1, 0x1180);
            return;
        }
        Noise(700, circle * 1600 + 8000, 800);
        SetColour(White);
        TurnOver(ViewLeft, ViewTop, ViewRight, ViewBottom);
        var (step, start, fall, added) = rules.SpellSound(circle);
        var length = circle * 4000 + 10000;
        Sweep(step, start, length, 1, added);
        Sweep(-step, fall, length, 1, added);
        TurnOver(ViewLeft, ViewTop, ViewRight, ViewBottom);
    }

    /// <summary>Magic that is negated, and the falling tone of what fails.</summary>
    private void SoundAbsorbed() => Sweep(2, 1000, 28000, 1, 0x2648);
    private void SoundFailure() => SoundCrack();

    /// <summary>A spell is in force from now on, instead of the one before (CAST2_ead8).</summary>
    private MagicResult Enchant(byte aura, byte turns, int sound)
    {
        (State.Aura, State.AuraTurns) = (aura, turns);
        SoundSpell(sound);
        ShowParty();
        return MagicResult.Told;
    }

    /// <summary>Sets the turns that a spell's light lasts (CAST2_eaca).</summary>
    internal void LightView(byte turns) => State.SpellLight = turns;

    /// <summary>
    /// The wind comes from the chosen side from now on (CAST2_e5ea). Passing leaves it with a spell, and calms it with a scroll.
    /// </summary>
    private void CallWind(bool isScroll, int direction)
    {
        const int calm = 0, north = 1, south = 2, east = 3, west = 4;
        if (direction == 0 && !isScroll)
            return;
        SoundSpell(isScroll ? 1 : 2);
        SetWind(direction switch { West => west, East => east, North => north, South => south, _ => calm });
    }

    /// <summary>The party's place by letters, in runes (CAST2_e8cc). In a town or a dungeon, where only the manual allows it, that is where its entrance lies.</summary>
    private void ShowPosition()
    {
        var (x, y) = State.IsOutdoors ? (State.X, State.Y) : (rules.PlaceColumns[State.Location - 1], rules.PlaceRows[State.Location - 1]);
        Font = Runes;
        Put((byte)'\n');
        PutPair(y);
        PrintText("position-between");
        PutPair(x);
        Put((byte)'"');
        Font = Letters;
        Put((byte)'\n');

        void PutPair(byte place)
        {
            Put((byte)('A' + (place >> 4)));
            Put((byte)'\'');
            Put((byte)('A' + (place & 15)));
        }
    }

    /// <summary>What a gem shows, by a spell or a scroll.</summary>
    private Task ViewAround() => State.IsInDungeon ? ViewGemInDungeon() : ViewGem(State.Y, State.X);

    /// <summary>
    /// For twenty ticks everything in the view is seen, through walls and in the dark (CAST2_e64c). In dungeons, where only the manual allows it, the
    /// corridor is drawn as if it had no walls.
    /// </summary>
    private void ShowThroughWalls()
    {
        const int ticks = 20;
        if (State.IsInDungeon)
        {
            seesThroughWalls = true;
            for (var tick = 0; tick < ticks; tick++)
            {
                DrawCorridor(true);
                CopyArea(1, CorridorLeft, CorridorTop, CorridorRight, CorridorBottom);
                Pause(1);
            }
            seesThroughWalls = false;
            ShowCorridor();
            return;
        }
        FindSight(State.X - State.CornerX, State.Y - State.CornerY, -1);
        for (var tick = 0; tick < ticks; tick++)
        {
            if (State.Aura != TimeStop)
                Animate();
            PlaceObjects();
            ReportView();
            Pause(1);
        }
        Redraw();
    }

    /// <summary>What brings the dead back.</summary>
    internal enum Reviver { Spell = 0, Scroll = 1, Other = 0xFF }

    /// <summary>
    /// A dead member lives again with one hit point (CAST2_e7c0). Below a karma of 98 it keeps only as many hundredths of its experience, and its level
    /// and the most hit points are worked out again.
    /// </summary>
    internal MagicResult Revive(Reviver reviver, int member)
    {
        const byte pure = 98;
        const int pointsPerLevel = 30;
        if (member < 0)
            return MagicResult.Told;
        var character = State.Character(member);
        if (character.Status != Ultima5Character.Dead)
        {
            if (reviver != Reviver.Spell)
                PrintText("spell-not-dead");
            return MagicResult.Failed;
        }
        (character.Status, character.HitPoints) = (Ultima5Character.Good, 1);
        character.MagicPoints = character.Profession switch
        {
            (byte)'A' or (byte)'M' => character.Intelligence,
            (byte)'B' => (byte)(character.Intelligence >> 1),
            _ => character.MagicPoints
        };
        if (State.Karma < pure)
            character.Experience = (ushort)((short)character.Experience * State.Karma / 100);
        var level = 1;
        for (var hundreds = (short)character.Experience / 100; hundreds > 0; hundreds >>= 1)
            level++;
        (character.Level, character.MaximumHitPoints) = ((byte)level, (short)(level * pointsPerLevel));
        if (reviver != Reviver.Other)
            SoundSpell(reviver == Reviver.Spell ? 8 : 6);
        PartyChanged = true;
        return MagicResult.Succeeded;
    }
}
