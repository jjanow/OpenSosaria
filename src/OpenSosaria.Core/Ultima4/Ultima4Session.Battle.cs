namespace OpenSosaria.Core;

/// <summary>The characters' turns in a fight and how a fight ends. See docs/re/ultima4/battle.md.</summary>
public sealed partial class Ultima4Session
{
    private const int Dagger = 2, FlamingOil = 9, Halberd = 10, MagicAxe = 11, MagicWand = 14, Hands = 0;
    private const byte StepCue = 0, HeavyCue = 3, ThrowCue = 4, SwingCue = 5, StruckCue = 7, FleeCue = 8;
    private const byte FleesBelow = 0x18;

    /// <summary>The row, or else the column, by which a dungeon room was left first (96f4, 96ee). Zero for not yet.</summary>
    internal byte ExitRow { get; set; }
    internal byte ExitColumn { get; set; }

    /// <summary>Takes turns until one side has gone (routine 5a6b).</summary>
    private async Task RunFight()
    {
        Drain();
        (ExitRow, ExitColumn) = (0, 0);
        ushort key = 0, lastKey = 0;
        do
        {
            for (Active = 0; Active < Party.Size && !IsFightOver(); Active++)
            {
                if (Battlefield.MemberTile[Active] != 0 && CanAct(Active))
                {
                    key = await StartMemberTurn();
                    if (!await RunFightCommand(key, lastKey))
                    {
                        // An unknown key: the same character is asked again, without the end of a turn.
                        await Print(text["battle-bad-command"]);
                        Sound(UnknownCue);
                        InvertMember(Active--, isTurn: true);
                        continue;
                    }
                    InvertMember(Active, isTurn: true);
                    activeMark = null;
                    ShowParty();
                }
                if (takesTurn)
                    await EndMemberTurn();
                else
                {
                    takesTurn = true;
                    Active--;
                }
            }
            await RunCreatures();
            lastKey = key;
        }
        while (!IsFightOver());
        if (Enumerable.Range(0, Party.Size).Any(i => Party.Members[i].IsAlive))
            await EndFight();
        takesTurn = true;
    }

    private async Task<ushort> StartMemberTurn()
    {
        markPhase = MarkShown;
        InvertMember(Active, isTurn: true);
        activeMark = (Battlefield.MemberY[Active], Battlefield.MemberX[Active]);
        await Print(Party.Members[Active].Name);
        await Print(text["battle-with"]);
        await Print(text["weapon", Party.Members[Active].Weapon]);
        NewLine();
        Put(PromptMark);
        markPhase = MarkShown / 2;
        RedrawBattle();
        return await ReadKey(Ultima4Input.Command, "ACGRUVZ", Ultima4Wait.Command);
    }

    /// <summary>Whether all characters or all creatures are gone. A dungeon room ends only when it is left (routine 5a28).</summary>
    private bool IsFightOver() => Battlefield.MemberTile.All(tile => tile == 0) ||
        Scene != Ultima4Scene.DungeonRoom && Battlefield.Tile.All(tile => tile == 0);

    // False for a key that is no command.
    private async Task<bool> RunFightCommand(ushort key, ushort lastKey)
    {
        switch (key)
        {
            case Up or ShiftUp: await StepInFight("battle-north", 0, -1); return true;
            case Down or ShiftDown: await StepInFight("battle-south", 0, 1); return true;
            case Right or ShiftRight: await StepInFight("battle-east", 1, 0); return true;
            case Left or ShiftLeft: await StepInFight("battle-west", -1, 0); return true;
            case Space: await Print(text["pass"]); return true;
            // Two keys with Alt show the virtues, left in from the making of the game (routine 1c21).
            case ShowKarma when lastKey == BeforeShowKarma: PrintKarma(); return true;
        }
        switch (UpperCase(key))
        {
            case 'A': await AttackInFight(); break;
            case 'C': await Cast(); break;
            case 'G': await GetChestInFight(); break;
            case 'R': await ReadyWeapon(); break;
            case 'U': await Use(); break;
            case 'V': await ToggleVolume(); break;
            case 'Z': await ShowStats(); break;
            case >= 'A' and <= 'Y': await Decline("not-here"); break;
            default: return false;
        }
        return true;
    }

    /// <summary>Runs one routine of fights, magic and dungeons by the name a replay script gives it.</summary>
    internal Task RunFightRoutine(string routine, int[] arguments)
    {
        switch (routine)
        {
            case "fight": return Fight(arguments[0]);
            case "camp": return HoleUp();
            case "inn": return FightAtInn();
            case "cast": return Cast();
            case "mix": return Mix();
            case "ready": return ReadyWeapon();
            case "wear": return WearArmour();
            case "hazard": return MeetHazard();
            case "blast": return DamageParty();
            case "chest": return OpenChestHere(arguments[0]);
            case "stone": return UseStones();
            case "codex": return EnterCodexChamber();
            case "view": Redraw(); return Task.CompletedTask;
            case "room": return EnterRoom();
            case "turn": return EndDungeonTurn();
            case "search": return SearchDungeon();
            case "dungeon": return RunDungeon();
            case "resume": return ResumeDungeon();
            default: throw new ArgumentException($"Unknown routine '{routine}'.", nameof(routine));
        }
    }

    /// <summary>What happens to a character after their turn (routine 5d14).</summary>
    private async Task EndMemberTurn()
    {
        if (Battlefield.MemberTile[Active] == 0)
            return;
        if (CanAct(Active))
            await MeetHazard();
        var member = Party.Members[Active];
        if (!member.IsAlive)
            Battlefield.MemberTile[Active] = 0;
        else
        {
            if (CanAct(Active) && Aura == 'Q' && (Random.Next() & 1) != 0)
            {
                Active--;
                return;
            }
            if (member.Status == Ultima4Character.Asleep && (Random.Next() & 7) == 0)
            {
                member.Status = Ultima4Character.Good;
                ShowMemberAs(Active, PictureOf(Active));
                ShowParty();
            }
        }
        Eat(1);
    }

    // Movement

    // Routines 7b89 to 7bfd and 7ae3
    private async Task StepInFight(string name, int across, int down)
    {
        await Print(text[name]);
        var (x, y) = ((byte)(Battlefield.MemberX[Active] + across), (byte)(Battlefield.MemberY[Active] + down));
        Sound(StepCue);
        if (!IsOnField(x, y))
        {
            await LeaveField(x, y);
            return;
        }
        // The cells as shown, with everybody on them.
        var tile = Shown[CellIndex(x, y)];
        if (!IsWalkable(tile))
        {
            await Block();
            if (tile == Ultima4Tiles.EnergyField && !PlaysAsProgram)
                ScorchMember();
        }
        else if (IsSlowed(tile))
            await Print(text["slow-progress"]);
        else
        {
            (Battlefield.MemberX[Active], Battlefield.MemberY[Active]) = (x, y);
            Sound(StepCue);
            if (Scene == Ultima4Scene.DungeonRoom)
                SpringTriggers(x, y);
        }

        // Routine 29c3
        async Task Block()
        {
            await Print(text["blocked"]);
            Sound(Refused, occasion: Ultima4Occasion.Blocked);
            Drain();
        }
    }

    /// <summary>Steps off the edge. All must leave a dungeon room on the same side (routine 79c9).</summary>
    private async Task LeaveField(byte x, byte y)
    {
        if (Scene == Ultima4Scene.DungeonRoom)
        {
            if (ExitColumn == 0 && ExitRow == 0)
                (ExitColumn, ExitRow) = x < ViewSize ? ((byte)0, y) : (x, (byte)0);
            else if (ExitColumn != 0 ? x != ExitColumn : y != ExitRow)
            {
                await Print(text["battle-one-exit"]);
                Sound(Refused, occasion: Ultima4Occasion.OtherExit);
                return;
            }
        }
        // Routine 7962
        (Battlefield.MemberX[Active], Battlefield.MemberY[Active]) = (Ultima4Battlefield.Away, Ultima4Battlefield.Away);
        Battlefield.MemberTile[Active] = 0;
        Sound(FleeCue, occasion: Ultima4Occasion.MemberLeaves);
        var member = Party.Members[Active];
        if (Scene == Ultima4Scene.Combat && !IsInnocent(Attacker) && member.HitPoints == member.MaximumHitPoints)
        {
            await LowerKarma(Ultima4Virtue.Valor, 2);
            await LowerKarma(Ultima4Virtue.Sacrifice, 2);
        }
    }

    // Attacks

    // Routine 61d1
    private async Task AttackInFight()
    {
        var member = Party.Members[Active];
        var way = await ReadDirection(text["battle-attack-direction"]);
        if (way == (0, 0))
            return;
        EffectAt = (Battlefield.MemberX[Active], Battlefield.MemberY[Active]);
        if (!rules.IsRanged(member.Weapon))
        {
            // A halberd reaches over whatever is next to its bearer.
            if (member.Weapon == Halberd)
                EffectAt = ((byte)(EffectAt.X + way.X), (byte)(EffectAt.Y + way.Y));
            if (!MoveEffect(way))
            {
                await Miss(0);
                return;
            }
            Effect = Ultima4Tiles.Missile;
            RedrawBattle();
            Effect = 0;
            Sound(ThrowCue, occasion: member.Weapon == Halberd ? Ultima4Occasion.Missile : Ultima4Occasion.AsCue);
            var creature = CreatureAt(EffectAt.X, EffectAt.Y);
            if (creature >= 0)
            {
                await StrikeCreature(1, creature);
                return;
            }
            if (member.Weapon != Dagger)
            {
                await Miss(0);
                return;
            }
        }
        await Shoot(way);
    }

    /// <summary>Moves what flies on by a cell. False when something is in the way (routine 5ea2).</summary>
    private bool MoveEffect((int X, int Y) way)
    {
        var (x, y) = ((byte)(EffectAt.X + way.X), (byte)(EffectAt.Y + way.Y));
        if (!IsOnField(x, y))
            return false;
        var tile = View[CellIndex(x, y)];
        var passes = tile != Ultima4Tiles.Wall && (tile is > Ultima4Creatures.First or < Ultima4Tiles.Waters or 0x48 or > 0x30 and < 0x35 ||
            IsWalkable(tile));
        if (passes)
            EffectAt = (x, y);
        return passes;
    }

    /// <summary>The creature on a cell, or -1 (routine 59d5).</summary>
    private int CreatureAt(byte x, byte y)
    {
        for (var i = Ultima4Battlefield.Creatures - 1; i >= 0; i--)
            if (Battlefield.Tile[i] != 0 && Battlefield.X[i] == x && Battlefield.Y[i] == y)
                return i;
        return -1;
    }

    /// <summary>Shoots or throws the weapon from the effect's place on (routine 60f1).</summary>
    private async Task Shoot((int X, int Y) way)
    {
        const int farthest = 11, struckAtNoRange = 1;
        var member = Party.Members[Active];
        var range = farthest;
        if (member.Weapon == FlamingOil)
        {
            range = await ReadChoice(text["battle-range"], '0', '9', Ultima4Input.Number) - '0';
            if (range < 0)
                return;
        }
        if (member.Weapon is Dagger or FlamingOil)
        {
            var weapons = Party.Weapons;
            if (weapons[member.Weapon] == 0)
            {
                member.Weapon = Hands;
                await Print(text["battle-last-one"]);
            }
            else
                weapons[member.Weapon]--;
        }
        Effect = member.Weapon == MagicWand ? Ultima4Tiles.MagicBolt : Ultima4Tiles.Missile;
        Sound(ThrowCue, occasion: Ultima4Occasion.Missile);
        // With a range of 0 the program never sets the creature's number. What it finds there is always 1, so that one is
        // struck wherever it is, even when there is none. Ours burns where it is dropped.
        var (cells, creature) = (0, range == 0 && PlaysAsProgram ? struckAtNoRange : -1);
        while (creature < 0 && range-- > 0)
        {
            if (!MoveEffect(way))
                break;
            cells++;
            RedrawBattle();
            creature = CreatureAt(EffectAt.X, EffectAt.Y);
        }
        Effect = 0;
        if (creature < 0)
            await Miss(cells);
        else
            await StrikeCreature(cells, creature);
    }

    // Routine 5f9d
    private async Task Miss(int cells)
    {
        if (cells == 0)
            Sound(ThrowCue);
        Effect = 0;
        await Print(text["battle-missed"]);
        if (Party.Members[Active].Weapon == FlamingOil && IsOnField(EffectAt.X, EffectAt.Y))
            SetAlight(EffectAt.X, EffectAt.Y);
        RedrawBattle();
        ReturnAxe(cells);
    }

    /// <summary>Burning oil leaves a fire, but not on water.</summary>
    private void SetAlight(byte x, byte y)
    {
        ref var tile = ref View[CellIndex(x, y)];
        if (tile >= Ultima4Tiles.Waters)
            tile = Ultima4Tiles.FireField;
    }

    /// <summary>The magic axe flies back (routine 5f26).</summary>
    private void ReturnAxe(int cells)
    {
        if (Party.Members[Active].Weapon != MagicAxe || cells < 2)
            return;
        var way = (Math.Sign(Battlefield.MemberX[Active] - EffectAt.X), Math.Sign(Battlefield.MemberY[Active] - EffectAt.Y));
        Effect = Ultima4Tiles.Missile;
        for (; cells > 0; cells--)
        {
            MoveEffect(way);
            RedrawBattle();
        }
        Effect = 0;
    }

    /// <summary>A weapon reaches a creature after a number of cells (routine 6012).</summary>
    private async Task StrikeCreature(int cells, int creature)
    {
        const int sureHand = 40, base_ = 0x80;
        var member = Party.Members[Active];
        // In the Abyss only magic weapons do harm.
        if (Party.Location == Ultima4Places.LastDungeon && member.Weapon < MagicAxe)
        {
            await Miss(cells);
            return;
        }
        Effect = member.Weapon == MagicWand ? Ultima4Tiles.MagicBolt : Ultima4Tiles.Blast;
        if (member.Dexterity < sureHand && Random.Next() > member.Dexterity + base_)
        {
            await Miss(cells);
            return;
        }
        if (member.Weapon == FlamingOil)
            SetAlight(Battlefield.X[creature], Battlefield.Y[creature]);
        var harm = Remainder(Random.Next(), Math.Min(member.Strength + rules.WeaponDamage(member.Weapon), byte.MaxValue));
        RedrawBattle();
        Sound(HarmCue);
        Effect = 0;
        await HarmCreature((byte)harm, Active, creature);
        ReturnAxe(cells);
    }

    /// <summary>
    /// Takes hit points from a creature and says how it is. Whoever kills it gains experience; nobody does for a field
    /// or its own kind (routine 5dab). Lord British cannot be killed.
    /// </summary>
    private async Task HarmCreature(byte amount, int member, int creature)
    {
        var tile = Battlefield.Tile[creature];
        await Print(NameOf(tile));
        Put(' ');
        if (tile != Ultima4Tiles.LordBritish)
        {
            var dies = Battlefield.HitPoints[creature] < amount;
            Battlefield.HitPoints[creature] -= amount;
            if (dies)
            {
                await Print(text["battle-killed"]);
                if (member != NoMember)
                {
                    var experience = (rules.CreatureHitPoints(tile) >> 4) + 1;
                    AddExperience(member, experience);
                    await Print(text["battle-experience"]);
                    PutNumber(experience, 1, ' ');
                    NewLine();
                }
                Battlefield.Tile[creature] = 0;
                return;
            }
        }
        var half = rules.CreatureHitPoints(tile) >> 1;
        var left = Battlefield.HitPoints[creature];
        if (left < FleesBelow)
            await Print(text["battle-fleeing"]);
        else if (left < half >> 1)
            await Print(text["battle-critical"]);
        else
        {
            NewLine();
            await Print(text[left < half ? "battle-heavily" : left < (half >> 1) + half ? "battle-lightly" : "battle-barely"]);
            await Print(text["battle-wounded"]);
        }
    }

    // The end

    // Routine 837a
    private async Task EndFight()
    {
        if (Scene == Ultima4Scene.DungeonRoom)
        {
            await LeaveRoom();
            return;
        }
        var innocent = IsInnocent(Attacker);
        if (Battlefield.MemberTile.Any(tile => tile != 0))
        {
            await Print(text["battle-won"]);
            if (!innocent)
                RaiseKarma(Ultima4Virtue.Valor, Random.Next() & 1);
            if (SceneBefore != Ultima4Scene.Camp)
                LeaveSpoils();
            return;
        }
        // Everybody has fled.
        if (innocent)
        {
            RaiseKarma(Ultima4Virtue.Compassion, 2);
            RaiseKarma(Ultima4Virtue.Justice, 2);
        }
        else
        {
            await Print(text["battle-lost"]);
            await LowerKarma(Ultima4Virtue.Valor, 2);
        }
        GoBack();
    }

    // Routine 8214
    private void GoBack()
    {
        if (SceneBefore == Ultima4Scene.Dungeon)
            LookAround();
        Drain();
    }

    /// <summary>Leaves a chest where the enemy stood, or the pirates' ship (routine 8283).</summary>
    private void LeaveSpoils()
    {
        if (Attacker == Ultima4Creatures.Pirate)
            PutObject(Ultima4Tiles.Ship);
        else if (SceneBefore == Ultima4Scene.Dungeon)
        {
            if (Attacker is not (Ultima4Creatures.Bat or Ultima4Creatures.Insects or Ultima4Creatures.Slime) &&
                DungeonCell(Party.X, Party.Y) == 0)
                DungeonCell(Party.X, Party.Y) = DungeonChest;
        }
        else if (Attacker is >= Ultima4Creatures.Rat or >= 0x20 and <= 0x2E or >= 0x50 and <= 0x5E &&
            Attacker is not (Ultima4Creatures.Bat or Ultima4Creatures.Slime or Ultima4Creatures.Gazer or Ultima4Creatures.Insects or
            Ultima4Creatures.Wisp) && IsWalkable(FightGround))
            PutObject(Ultima4Tiles.Chest);
        GoBack();
    }

    private void PutObject(byte tile)
    {
        var place = FreeObject();
        (Objects.X[place], Objects.Y[place]) = FightPlace;
        Objects.Shown[place] = Objects.Tile[place] = tile;
    }

    /// <summary>A free object, from the last. When there is none a random one goes (routine 8228).</summary>
    private int FreeObject()
    {
        var outdoors = SceneBefore == Ultima4Scene.Outdoors;
        var place = Ultima4Objects.Count - 1;
        while (place >= (outdoors ? 1 : 0) && Objects.Tile[place] != 0)
            place--;
        return place == -1 || outdoors && place == Ultima4Objects.Creatures - 1 ?
            Random.Next() % (Ultima4Objects.Count - Ultima4Objects.Creatures) + Ultima4Objects.Creatures : place;
    }
}
