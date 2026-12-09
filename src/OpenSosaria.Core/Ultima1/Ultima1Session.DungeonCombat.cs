using System.Globalization;
using static OpenSosaria.Core.Ultima1DungeonFloor;
using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

public sealed partial class Ultima1Session
{
    private const int DungeonSpellAccuracy = 101;
    private const int DungeonKillDamage = 10000;
    private const int DungeonMissileRange = 5;
    private const short CarrionCreeper = 14;
    private const short Lich = 19;
    private const short Balron = 24;

    private Ultima1AttackResult AttackInDungeon(Ultima1DungeonEntry dungeon)
    {
        BeginDungeonCommand();
        var text = RequireText();
        var weapon = Character.WeaponIndex;
        var name = weapon < Ultima1DosSave.WeaponCount ? text.ReadName(Ultima1NameList.AttackWeapons, weapon) : "";
        var heading = text.Read(DungeonWeaponAttack) + name;
        Ultima1AttackResult result;
        if (weapon >= rules.WeaponRanges.Length || rules.WeaponRanges[weapon] == 0)
        {
            result = new(Ultima1AttackOutcome.UnavailableWeapon)
            {
                Dungeon = new(null, null, heading + text.Read(QuestionMark))
            };
        }
        else if (FindDungeonTarget(dungeon, rules.WeaponRanges[weapon]) is { } target)
        {
            var damage = random.Roll(2, unchecked((short)(Character.Strength + 8 * weapon)));
            result = ResolveDungeonStrike(dungeon, target, unchecked((short)(Character.Agility + 50)), damage, text);
            var strike = result.Dungeon!;
            result = result with { Dungeon = strike with { Text = heading + "\n" + strike.Text } };
        }
        else
        {
            result = new(Ultima1AttackOutcome.NoTarget)
            {
                Dungeon = new(null, null, heading + "\n" + text.Read(CastInvalidDirection))
            };
        }

        session.TakeAction(OverworldAction.Wait);
        return result;
    }

    private static (int X, int Y) DungeonCellAhead(Ultima1DungeonEntry dungeon, int distance = 1)
    {
        var (dx, dy) = DirectionStep(dungeon.Facing);
        return (dungeon.Position.X + dx * distance, dungeon.Position.Y + dy * distance);
    }

    private static (int X, int Y)? FindDungeonTarget(Ultima1DungeonEntry dungeon, int range)
    {
        for (var distance = 1; distance <= range; distance++)
        {
            var target = DungeonCellAhead(dungeon, distance);
            if (!dungeon.Floor.TryGetTerrain(target, out var cell) || BlocksContents(cell.Geometry))
                break;
            if (cell.CreatureIndex != NoCreature)
                return target;
            if (cell.Geometry == Doorway)
                break;
        }
        return null;
    }

    private Ultima1AttackResult ResolveDungeonStrike(Ultima1DungeonEntry dungeon, (int X, int Y) target,
        int accuracy, int damage, Ultima1TextCatalogue text)
    {
        dungeon.Floor.TryGetTerrain(dungeon.Position, out var player);
        dungeon.Floor.TryGetTerrain(target, out var cell);
        var creature = cell.CreatureIndex;
        if (random.Roll(1, 100) > accuracy || BlocksContents(player.Geometry) ||
            (player.Geometry == Doorway && cell.Geometry is not (Ultima1DungeonFloor.Open or UpLadder or DownLadder)))
        {
            return new(Ultima1AttackOutcome.Missed) { Dungeon = new(target, creature, text.Read(AttackMissed)) };
        }

        var hit = damage == DungeonKillDamage ? "" : text.Read(DungeonHitPrefix);
        if ((short)cell.HitPoints > damage)
        {
            ChangeDungeonCell(dungeon, target, cell with { HitPoints = unchecked((ushort)(cell.HitPoints - damage)) });
            var response = FormattableString.Invariant($"{hit}{damage}{text.Read(DamageSuffix)}");
            return new(Ultima1AttackOutcome.Hit, Damage: damage) { Dungeon = new(target, creature, response) };
        }

        var name = ReadDungeonCreatureName(text, creature);
        var verb = text.Read(damage == DungeonKillDamage ? DungeonCreatureDestroyed : DungeonCreatureKilled);
        var quest = CompleteDungeonQuest(creature, text);
        var message = hit + name + verb + quest + "\n" +
            AwardDungeonCoin(random.Roll(2, 3 * dungeon.Depth + 10 + creature), text);
        var experience = random.Roll(2, dungeon.Depth * dungeon.Depth + 10);
        var totalExperience = unchecked((short)(Experience + experience));
        Experience = unchecked((ushort)Math.Min(Ultima1World.CounterCap, (int)totalExperience));
        dungeonCreatureTypes &= ~(1 << (creature % CreatureTypesPerBand));
        Span<Ultima1DungeonCell> cells = stackalloc Ultima1DungeonCell[Side * Side];
        dungeon.Floor.Tiles.CopyTo(cells);
        cells[CellIndex(target.X, target.Y)] = cell with { CreatureIndex = NoCreature, HitPoints = 0 };
        PlaceMonster(cells, dungeon.Depth, dungeon.Position, ref dungeonCreatureTypes, random);
        AreaEntry = dungeon with
        {
            Floor = new(Side, Side, cells),
            ExitHitPointAward = unchecked((ushort)(dungeon.ExitHitPointAward + 2 * experience))
        };
        return new(Ultima1AttackOutcome.Killed, Damage: damage)
        {
            Dungeon = new(target, creature, message) { QuestCompleted = quest is not null }
        };
    }

    /// <summary>Marks the castle's quest done for its dungeon creature; null when the kill completes none.</summary>
    private string? CompleteDungeonQuest(short creature, Ultima1TextCatalogue text)
    {
        var castle = creature switch
        {
            GelatinousCube => 2,
            CarrionCreeper => 4,
            Lich => 6,
            Balron => 8,
            _ => 0
        };
        if (castle == 0 || Character.CastleQuest(castle) != -1)
            return null;

        Character = Character.WithCastleQuest(castle, 1);
        return "\n" + text.Read(DungeonQuestCompleted);
    }

    private string AwardDungeonCoin(int copper, Ultima1TextCatalogue text)
    {
        if (unchecked((short)(Coin + copper)) > Ultima1World.CounterCap)
            copper = Ultima1World.CounterCap - Coin;
        Coin = unchecked((ushort)(Coin + copper));
        var amounts = new[] { copper % 10, copper / 10 % 10, copper / 100 };
        var names = new[] { DungeonCopper, DungeonSilver, DungeonGold };
        List<string> denominations = [];
        for (var i = 0; i < amounts.Length; i++)
        {
            if (amounts[i] != 0)
                denominations.Add(amounts[i].ToString(CultureInfo.InvariantCulture) + text.Read(names[i]));
        }
        return text.Read(DungeonTreasure) + string.Join("\n", denominations);
    }

    private void ChangeDungeonCell(Ultima1DungeonEntry dungeon, (int X, int Y) position, Ultima1DungeonCell cell)
    {
        Span<Ultima1DungeonCell> cells = stackalloc Ultima1DungeonCell[Side * Side];
        dungeon.Floor.Tiles.CopyTo(cells);
        cells[CellIndex(position.X, position.Y)] = cell;
        AreaEntry = dungeon with { Floor = new(Side, Side, cells) };
    }
}
