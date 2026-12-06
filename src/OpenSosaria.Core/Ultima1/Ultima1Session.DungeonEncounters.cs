using static OpenSosaria.Core.Ultima1DungeonFloor;
using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

public enum Ultima1DungeonAttackOutcome
{
    Missed,
    Hit,
    ArmourDestroyed,
    FoodStolen,
    MentalAttack
}

public sealed record Ultima1DungeonAttack((int X, int Y) Position, short CreatureIndex,
    Ultima1DungeonAttackOutcome Outcome, int Damage, int? StolenWeaponIndex, IReadOnlyList<string> Lines);

public sealed partial class Ultima1Session
{
    private const int PursuitDistance = 6;
    private const int MovedFixtureOffset = 1000;
    private const int MaxDungeonRoll = 255;
    private const int MentalAttackThreshold = 128;
    private const int MentalAttackIntelligenceOffset = 5;
    private const int WeaponNameLineLimit = 11;

    private const short DungeonThief = 2;
    private const short GelatinousCube = 9;
    private const short Mimic = 11;
    private const short Gremlin = 16;
    private const short MindWhipper = 21;

    private readonly List<Ultima1DungeonAttack> dungeonAttacks = [];

    public IReadOnlyList<Ultima1DungeonAttack> LastDungeonAttacks { get; }

    public string DungeonCreatureName(short creature) => ReadDungeonCreatureName(RequireText(), creature);

    private ushort AdvanceDungeonEncounters(Ultima1DungeonEntry dungeon, ushort food)
    {
        Span<Ultima1DungeonCell> cells = stackalloc Ultima1DungeonCell[Side * Side];
        dungeon.Floor.Tiles.CopyTo(cells);
        var (playerX, playerY) = dungeon.Position;
        var playerGeometry = cells[CellIndex(playerX, playerY)].Geometry;
        var moved = false;

        // The original scans in column order and keeps the last pursuit result across creatures.
        for (var x = 1; x < Side - 1; x++)
        {
            for (var y = 1; y < Side - 1; y++)
            {
                var index = CellIndex(x, y);
                var cell = cells[index];
                if (cell.CreatureIndex != NoCreature && (short)cell.Fixture < MovedFixtureOffset - 1)
                {
                    var dx = playerX - x;
                    var dy = playerY - y;
                    var distance = Math.Abs(dx) + Math.Abs(dy);
                    if (distance == 1 && CanDungeonCreatureAttack(cell.Geometry, playerGeometry))
                        AttackFromDungeonCell((x, y), cell.CreatureIndex, dungeon.Depth, ref food);
                    else if (distance is >= 2 and <= PursuitDistance)
                    {
                        if (dx != 0)
                            moved = TryDungeonPursuit(cells, index, CellIndex(x + Math.Sign(dx), y));
                        if (dy != 0 && !moved)
                            moved = TryDungeonPursuit(cells, index, CellIndex(x, y + Math.Sign(dy)));
                    }
                }

                // A fatal attack ends the rest of this column. The next column still starts at row 1.
                if (!CanContinueDungeonTurn(food))
                    break;
            }
        }

        for (var x = 1; x < Side - 1; x++)
        {
            for (var y = 1; y < Side - 1; y++)
            {
                ref var cell = ref cells[CellIndex(x, y)];
                if ((short)cell.Fixture > MovedFixtureOffset - 1)
                    cell = cell with { Fixture = (ushort)(cell.Fixture - MovedFixtureOffset) };
            }
        }

        if (!cells.SequenceEqual(dungeon.Floor.Tiles))
            AreaEntry = dungeon with { Floor = new(Side, Side, cells) };
        return food;
    }

    private bool CanContinueDungeonTurn(ushort food) => (short)Character.HitPoints > 0 && (short)food > 0;

    private static int CellIndex(int x, int y) => y * Side + x;

    private static bool TryDungeonPursuit(Span<Ultima1DungeonCell> cells, int source, int destination)
    {
        var target = cells[destination];
        if (target.CreatureIndex != NoCreature || BlocksContents(target.Geometry))
            return false;

        cells[destination] = target with
        {
            CreatureIndex = cells[source].CreatureIndex,
            Fixture = unchecked((ushort)(target.Fixture + MovedFixtureOffset))
        };
        cells[source] = cells[source] with { CreatureIndex = NoCreature };
        return true;
    }

    private static bool CanDungeonCreatureAttack(ushort creatureGeometry, ushort playerGeometry) =>
        playerGeometry != ForceField &&
        (creatureGeometry != Doorway || playerGeometry is not (Wall or ConcealedDoor or Doorway));

    private void AttackFromDungeonCell((int X, int Y) position, short creature, int depth, ref ushort food)
    {
        // Use the DOS threshold with Agility, as specified by the reference card decision.
        var armour = Character.ArmourIndex;
        var defence = unchecked((short)(56 + (short)Character.Agility / 2 + 8 * armour));
        if (random.Roll(1, MaxDungeonRoll) <= defence)
        {
            RecordDungeonAttack(position, creature, Ultima1DungeonAttackOutcome.Missed);
            return;
        }

        var effectRoll = random.Roll(1, MaxDungeonRoll);
        var damage = depth + creature * creature;
        if (damage > MaxDungeonRoll)
            damage = random.Roll(creature + 1, MaxDungeonRoll);

        switch (creature)
        {
            case GelatinousCube when armour != 0:
                Character = Character.WithArmourQuantity(armour, unchecked((ushort)(Character.GetArmourQuantity(armour) - 1)))
                    .WithEquipment(Ultima1EquipmentKind.Armour, 0);
                RecordDungeonAttack(position, creature, Ultima1DungeonAttackOutcome.ArmourDestroyed);
                return;
            case Gremlin:
                food = (ushort)Math.Clamp((short)food / 2, 0, Ultima1World.CounterCap);
                RecordDungeonAttack(position, creature, Ultima1DungeonAttackOutcome.FoodStolen);
                return;
            case MindWhipper when effectRoll < MentalAttackThreshold:
                Character = Character.WithIntelligence(unchecked((ushort)((short)Character.Intelligence / 2 +
                    MentalAttackIntelligenceOffset)));
                RecordDungeonAttack(position, creature, Ultima1DungeonAttackOutcome.MentalAttack);
                return;
        }

        var stolenWeapon = creature == DungeonThief ? StealDungeonWeapon() : null;
        ApplyDungeonDamage(damage);
        RecordDungeonAttack(position, creature, Ultima1DungeonAttackOutcome.Hit, damage, stolenWeapon);
    }

    private void ApplyDungeonDamage(int damage)
    {
        var remaining = unchecked((short)(Character.HitPoints - damage));
        Character = Character.WithHitPoints((ushort)Math.Clamp((int)remaining, 0, Ultima1World.CounterCap));
    }

    private int? StealDungeonWeapon()
    {
        for (var i = 1; i < Ultima1DosSave.WeaponCount; i++)
        {
            var quantity = Character.GetWeaponQuantity(i);
            if (i == Character.WeaponIndex || quantity == 0)
                continue;

            Character = Character.WithWeaponQuantity(i, (ushort)(quantity - 1));
            return i;
        }
        return null;
    }

    private void RecordDungeonAttack((int X, int Y) position, short creature, Ultima1DungeonAttackOutcome outcome,
        int damage = 0, int? stolenWeapon = null)
    {
        List<string> lines = [];
        if (rules.Text is { } text)
        {
            var name = ReadDungeonCreatureName(text, creature);
            lines.Add(text.Read(DungeonAttackPrefix) + name + text.Read(DungeonAttackSuffix));

            if (stolenWeapon is int weapon)
            {
                var weaponName = text.ReadName(Ultima1NameList.Weapons, weapon);
                var vowel = weaponName.Length > 0 && char.ToUpperInvariant(weaponName[0]) is 'A' or 'E' or 'I' or 'O' or 'U';
                var prefix = text.Read(DungeonWeaponStolen) + (vowel ? text.Read(DungeonWeaponVowelArticleEnding) : " ");
                if (weaponName.Length > WeaponNameLineLimit)
                    lines.Add(prefix.TrimEnd());
                else
                    weaponName = prefix + weaponName;
                lines.Add(weaponName);
            }

            lines.Add(outcome switch
            {
                Ultima1DungeonAttackOutcome.Missed => text.Read(AttackMissed),
                Ultima1DungeonAttackOutcome.Hit =>
                    FormattableString.Invariant($"{text.Read(DungeonHitPrefix)}{damage}{text.Read(DamageSuffix)}"),
                Ultima1DungeonAttackOutcome.ArmourDestroyed => text.Read(DungeonArmourDestroyed),
                Ultima1DungeonAttackOutcome.FoodStolen => text.Read(DungeonFoodStolen),
                Ultima1DungeonAttackOutcome.MentalAttack => text.Read(DungeonMentalAttack),
                _ => throw new ArgumentOutOfRangeException(nameof(outcome))
            });
        }

        dungeonAttacks.Add(new(position, creature, outcome, damage, stolenWeapon, lines.AsReadOnly()));
    }

    private static string ReadDungeonCreatureName(Ultima1TextCatalogue text, short creature) =>
        creature == Mimic ? text.Read(DungeonMimic) : text.ReadName(Ultima1NameList.DungeonCreatures, creature);
}
