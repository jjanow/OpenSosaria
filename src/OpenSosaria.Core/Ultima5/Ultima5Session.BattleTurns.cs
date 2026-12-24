namespace OpenSosaria.Core;

/// <summary>The rounds of a fight and what the player can do in them. See docs/re/ultima5/battle.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Letters of <see cref="Ultima5State.Aura"/> that matter in fights. The crown negates magic for the party's foes only.</summary>
    private const byte NegationAura = (byte)'N', ConfusionAura = (byte)'C', ProtectionAura = (byte)'P', CrownAura = 0x1C;
    private const int WeaponHand = 2, ShieldHand = 3, Helmet = 0;

    /// <summary>The circle of the spell that is being cast, 0 for a weapon (588f). Its hits depend on intelligence.</summary>
    internal ref byte SpellPower => ref State.At(0x588F);
    /// <summary>Whether a spell or an enchanted weapon hits, which the dead do not resist (5890).</summary>
    internal ref byte IsMagicAttack => ref State.At(0x5890);
    /// <summary>The weapon or spell in use, by its number in <see cref="Ultima5Rules.Attack"/> (589d).</summary>
    internal ref byte AttackInUse => ref State.At(0x589D);
    /// <summary>The foe that last struck at one from beside, or FF (58a8). It can interfere with bows and spells.</summary>
    internal ref byte EngagedBy(int index) => ref State.At(0x58A8 + index);
    /// <summary>Turns until the next minute (5882).</summary>
    private ref byte TurnsOfMinute => ref State.At(0x5882);

    /// <summary>
    /// A fight from the first turn to the last (routine ae24). Each round every one waits a step less, and has a turn after 36 less its
    /// dexterity.
    /// </summary>
    /// <returns>Whether it ended otherwise than by all leaving a won field.</returns>
    internal async Task<bool> Fight()
    {
        ExitUsed = 0;
        var songBefore = PlayMusic(Ultima5Music.Fight);
        try
        {
            return await FightOut();
        }
        finally
        {
            PlayMusic(songBefore);
            Cue(Ultima5Cue.FightEnds);
        }
    }

    private async Task<bool> FightOut()
    {
        const int turnsInMinute = 10;
        Redraw();
        ShowParty();
        CountSides();
        IsWon = (byte)(State.StepX == 0 ? 1 : 0);
        while (IsAnyoneLeft())
            for (State.Acting = 0; State.Acting < Ultima5Actor.Count; State.Acting++)
            {
                const byte bound = 0x84;
                State.DoorTile = 0; // No door closes by itself.
                int index = State.Acting;
                var actor = Actor(index);
                if (!actor.Is(Ultima5ActorFlags.Member | Ultima5ActorFlags.Foe) || actor.Is(Ultima5ActorFlags.Gone))
                    continue;
                if (actor.IsMember && State.Character(actor.Number).Status == Ultima5Character.Dead)
                {
                    actor.Set(Ultima5ActorFlags.Gone);
                    FlashObject(index);
                    Damage(Ultima5Attack.Kills, index);
                    continue;
                }
                if ((State.Cell(actor.Y, actor.X) & 0xFE) == bound || --actor.Wait != 0)
                    continue;
                actor.StartWait();
                (State.Aims, Outcome, SpellPower, IsMagicAttack, AttackInUse) = (0, 0, 0, 0, 0);
                if (++TurnsOfMinute == turnsInMinute)
                {
                    TurnsOfMinute = 0;
                    PassTime(1);
                }
                State.FrameBlinks = 1;
                if (IsHostile(index))
                    TakeFoeTurn();
                else
                    await TakeFightTurn();
                EngagedBy(index) = None;
                SufferField(index);
                CountSides();
                var isLost = true;
                if (State.StepY == 0)
                {
                    if (State.StepX == 0)
                        isLost = false;
                    else if (FreeCharmed() != -1)
                        continue;
                    else
                    {
                        Redraw();
                        if (IsWon == 0)
                            PrintText("battle-lost");
                    }
                    State.BeamStep = None;
                    return isLost;
                }
                if (State.StepX == 0 && IsWon == 0)
                {
                    PrintText("victory");
                    IsWon = 1;
                    // The song stands for the speaker's fanfare, whose time passes all the same.
                    PlayMusic(Ultima5Music.Victory);
                    SoundFanfare();
                }
            }
        State.BeamStep = None;
        return true;

        // The program goes round for ever when the last one dies by other than a foe, as by a trap after the victory. Ours ends the fight.
        bool IsAnyoneLeft()
        {
            for (var index = 0; index < Ultima5Actor.Count; index++)
                if (Actor(index).Is(Ultima5ActorFlags.Member | Ultima5ActorFlags.Foe) && !Actor(index).Is(Ultima5ActorFlags.Gone))
                    return true;
            return false;
        }
    }

    /// <summary>How many there are of the program's side, in StepX, and of the player's, in StepY (routine daec).</summary>
    internal void CountSides()
    {
        (State.StepX, State.StepY) = (0, 0);
        for (var index = 0; index < Ultima5Actor.Count; index++)
        {
            if (Actor(index).IsFree || Actor(index).Is(Ultima5ActorFlags.Gone))
                continue;
            if (IsHostile(index))
                State.StepX++;
            else
                State.StepY++;
        }
    }

    /// <summary>What a key in a fight led to.</summary>
    private enum TurnStep { NextKey, Repeat, Done }

    /// <summary>
    /// The turn of one whom the player commands, a member or a charmed foe (routine a8ce). While there is an active player the others pass.
    /// </summary>
    internal async Task TakeFightTurn()
    {
        int index = State.Acting;
        var actor = Actor(index);
        (State.X, State.Y) = (actor.X, actor.Y);
        int member = actor.Number;
        if (State.ActivePlayer != None && (!actor.IsMember || member != State.ActivePlayer))
        {
            EndFightTurn();
            return;
        }
        var lastKey = 0;
        if (actor.IsMember && State.Character(member).Worn[WeaponHand..(ShieldHand + 1)].Contains(Ultima5Attack.SwordOfChaos))
        {
            actor.Set(Ultima5ActorFlags.Charmed);
            State.ActivePlayer = None;
            PartyChanged = true;
            TakeFoeTurn();
        }
        else
        {
            if (actor.IsMember)
                TurnMemberOver(member);
            if (PartyChanged)
            {
                ShowParty();
                PartyChanged = false;
            }
            var step = TurnStep.Repeat;
            var weapons = 0;
            while (step != TurnStep.Done)
            {
                if (step == TurnStep.Repeat)
                    weapons = ShowWeapons(index);
                Put((byte)'\n');
                OpenTitle();
                if (actor.Is(Ultima5ActorFlags.Swallowed))
                {
                    PrintText("argh");
                    Noise(500, 3000, 40);
                    Regurgitate(index);
                    break;
                }
                if (actor.Is(Ultima5ActorFlags.Asleep))
                {
                    if (Random.Next(0xFF) < 0x10)
                        Wake(index);
                    PrintText("fight-asleep");
                    break;
                }
                lastKey = await ReadCommandKey(Ultima5Input.Command);
                step = await RunFightCommand(lastKey, index, weapons);
            }
            if (actor.IsMember)
                TurnMemberOver(actor.Number);
        }
        // Choosing the active player costs the turn, but no time.
        if (lastKey is >= '0' and <= '6')
            return;
        EndFightTurn();
        Redraw();
        EnterMirror();
    }

    /// <summary>Who has the turn and with what weapons (from routine a8ce, with a846).</summary>
    /// <returns>How many weapons a member has in hands and on the head.</returns>
    private int ShowWeapons(int index)
    {
        Put((byte)'\n');
        ShowActor(index);
        var actor = Actor(index);
        var names = new List<string>();
        if (actor.IsMember)
        {
            PrintText("armed-with");
            foreach (var place in (ReadOnlySpan<int>)[Helmet, WeaponHand, ShieldHand])
                if (IsWeapon(State.Character(actor.Number).Worn[place]))
                    names.Add(text["weapon", State.Character(actor.Number).Worn[place]]);
        }
        var list = string.Join(text["weapon-separator"], names);
        if (actor.IsMember && names.Count == 0)
            list = text["bare-hands"];
        Print(list + text["weapons-end"]);
        return names.Count;
    }

    private bool IsWeapon(byte thing) => thing != None && rules.Attack(thing).Damage != 0;

    private async Task<TurnStep> RunFightCommand(int key, int index, int weapons)
    {
        const int soundKey = 0x13, bufferKey = 0xFC;
        switch (key)
        {
            case >= West and <= South:
                return MoveInFight(key, index) ? TurnStep.Done : TurnStep.NextKey;
            case Ultima5Keys.Escape:
                return EscapeFight() ? TurnStep.Done : TurnStep.Repeat;
            case soundKey:
                PrintText("fight-sound");
                PrintText(SoundOn ? "fight-sound-off" : "fight-sound-on");
                SwitchSound();
                return TurnStep.NextKey;
            case ' ':
                PrintText("fight-pass");
                return TurnStep.Done;
            case '0':
                State.ActivePlayer = None;
                PrintText("fight-active-none");
                ShowParty();
                return TurnStep.Done;
            case >= '1' and <= '6':
                return SetActiveInFight(key - '1') ? TurnStep.Done : TurnStep.Repeat;
            case 'A':
                await AttackInTurn(weapons, index);
                return TurnStep.Done;
            case 'B':
                return Refuse("fight-board", "fight-what");
            case 'C':
                PrintText("fight-cast");
                if (!Actor(index).IsMember)
                {
                    PrintText("fight-cannot-cast");
                    return TurnStep.Repeat;
                }
                if (IsInterferedWith(index))
                    return TurnStep.Repeat;
                (IsMagicAttack, SpellPower) = (1, 1);
                // Without the crown nobody casts in Blackthorn's palace.
                if (State.Aura == NegationAura || State.Crown == 0 && State.LocationBefore == BlackthornsPalace)
                {
                    PrintText("fight-absorbed");
                    SoundAbsorbed();
                }
                else
                    await Cast();
                return TurnStep.Done;
            case 'D':
                PrintText("fight-d-what");
                return TurnStep.Repeat;
            case 'E':
                return Refuse("fight-enter", "fight-not-here");
            case 'F':
                return Refuse("fight-fire", "fight-not-here");
            case 'G':
                return await UseHands("fight-get", Get);
            case 'H':
                return Refuse("fight-hole-up", "fight-not-here");
            case 'I':
                return Refuse("fight-ignite", "fight-not-here");
            case 'J':
                return await UseHands("fight-jimmy", Jimmy);
            case 'K':
                return await KlimbInFight() ? TurnStep.Done : TurnStep.NextKey;
            case 'L':
                return Refuse("fight-look", "fight-not-here");
            case 'M':
                return Refuse("fight-mix", "fight-not-here");
            case 'N':
                return Refuse("fight-new-order", "fight-not-here");
            case 'O':
                return await UseHands("fight-open", Open);
            case 'P':
                PrintText("fight-push");
                await Push();
                return TurnStep.Done;
            case 'Q':
                return Refuse("fight-quit", "fight-not-here");
            case 'R':
                return await UseHands("fight-ready", Ready);
            case 'S':
                return await UseHands("fight-search", Search);
            case 'T':
                return Refuse("fight-talk", "fight-no-response");
            case 'U':
                return await UseHands("fight-use", UseItem);
            case 'V':
                return Refuse("fight-view", "fight-not-here");
            case 'W':
                PrintText("fight-w-what");
                return TurnStep.Repeat;
            case 'X':
                return Refuse("fight-x-it", "fight-what");
            case 'Y':
                PrintText("fight-yell");
                await Yell();
                return TurnStep.Done;
            case 'Z':
                PrintText("fight-z-stats");
                await ShowStatistics();
                return TurnStep.Done;
            case bufferKey:
                PrintText("fight-buffer");
                KeepsKeys = !KeepsKeys;
                PrintText(KeepsKeys ? "fight-buffer-on" : "fight-buffer-off");
                return TurnStep.NextKey;
            default:
                PrintText("fight-unknown");
                return TurnStep.NextKey;
        }

        // A command that has no place in a fight (routine dea6).
        TurnStep Refuse(string command, string answer)
        {
            PrintText(command);
            PrintText(answer);
            Put((byte)'\n');
            Tone(150, 220);
            Tone(150, 150);
            return TurnStep.Repeat;
        }

        // A command that a charmed foe has no hands for (routine a7d4).
        async Task<TurnStep> UseHands(string command, Func<Task> run)
        {
            PrintText(command);
            if (!Actor(index).IsMember)
            {
                PrintText("fight-no-hands");
                return TurnStep.Repeat;
            }
            await run();
            return TurnStep.Done;
        }
    }

    /// <summary>What each turn on the player's side brings: rings work, poison clears, a spell wears off (routine df92).</summary>
    private void EndFightTurn()
    {
        UseRing(State.Acting);
        ClearPoisonFields();
        if (State.AuraTurns is not (0 or None) && --State.AuraTurns == 0)
        {
            State.Aura = 0;
            PartyChanged = true;
        }
    }

    /// <summary>One in sixteen of the poison fields disappears (routine e236).</summary>
    private void ClearPoisonFields()
    {
        for (var index = 0; index < Ultima5Object.Count; index++)
            if ((State.Object(index).Tile & 0xFC) == PoisonFieldTile && Random.Next(0xFF) < 0x10)
                RemoveThing(index);
    }
}
