namespace OpenSosaria.Core;

internal sealed partial class Ultima2Surface
{
    private const int FleeHealth = 15;
    private const int SpecialAttackChance = 64;
    private const int TorchExtinguisher = 2;
    private const int Gremlin = 5;
    private const int SleepCaster = 7;
    private const int StolenFood = 10_000;
    private const int DefenceArmourBonus = 8;
    private const int BaseInteriorDefence = 40;

    private void UpdateInterior()
    {
        // The DOS turn begins on a new line before the monster and light messages.
        if (interiorText is not null)
            LastDialogue += "\r";
        var map = InteriorMap!;
        SpawnInteriorMonsters(map);
        for (var slot = map.Actors.Length - 1; slot > 0 && !IsDead; slot--)
        {
            var actor = map.Actors[slot];
            if (actor.Monster != 0 && !IsNegated(actor.X, actor.Y, actor.Floor))
                UpdateInteriorMonster(map, slot, actor);
        }
        if (IsDead)
            return;
        if (LightTurns == 0)
            AppendInteriorMessage(Ultima2InteriorMessage.Dark);
        else if (--LightTurns == 0)
            AppendInteriorMessage(Ultima2InteriorMessage.TorchBurnedOut, beeps: true);
        Eat(InteriorFoodCost);
        if (!IsDead && NegateTurns > 0)
            NegateTurns--;
    }

    private void SpawnInteriorMonsters(Ultima2InteriorMap map)
    {
        for (var slot = map.Actors.Length - 1; slot > 0; slot--)
        {
            var actor = map.Actors[slot];
            if (actor.Monster != 0)
                continue;
            var x = (byte)(((random() & 7) * 2) + 1);
            var y = (byte)(((random() & 7) * 2) + 1);
            var floor = (byte)(slot / 2);
            actor = actor with { X = x, Y = y, Floor = floor };
            map.Actors[slot] = actor;
            if (map.Cell(floor, x, y) != 0)
                continue;
            var index = random() & 7;
            if (index == 7 || index * 2 > floor)
                continue;
            var monster = (byte)(index + 1);
            var health = (byte)((8 * (2 * monster + floor)) | 0x10);
            map.Actors[slot] = actor with { Monster = monster, HitPoints = health };
            map.SetCell(floor, x, y, monster);
        }
    }

    private void UpdateInteriorMonster(Ultima2InteriorMap map, int slot, Ultima2InteriorActor actor)
    {
        var dx = Math.Sign(X - actor.X);
        var dy = Math.Sign(Y - actor.Y);
        if (actor.HitPoints < FleeHealth)
        {
            dx = -dx;
            dy = -dy;
        }
        lastMonsterStep = (dx, dy);
        if (dx != 0 && TryInteriorMonsterMove(map, slot, actor, actor.X + dx, actor.Y))
            return;
        if (dy != 0)
            TryInteriorMonsterMove(map, slot, actor, actor.X, actor.Y + dy);
    }

    // Returns true when the original has selected an X/Y candidate (even an occupied one).
    private bool TryInteriorMonsterMove(Ultima2InteriorMap map, int slot, Ultima2InteriorActor actor, int x, int y)
    {
        if ((x, y) == (X, Y))
        {
            MonsterAttacks(actor);
            return true;
        }
        if (actor.Floor != Floor || !Ultima2InteriorMap.Contains(actor.Floor, x, y))
            return false;
        var terrain = map.Cell(actor.Floor, x, y);
        if (terrain == Wall || terrain == 0xFF)
            return false;
        if ((terrain & MonsterBits) != 0)
            return true;
        map.SetCell(actor.Floor, actor.X, actor.Y, (byte)(map.Cell(actor.Floor, actor.X, actor.Y) & ~OccupancyBits));
        map.SetCell(actor.Floor, x, y, (byte)(terrain | actor.Monster));
        map.Actors[slot] = actor with { X = (byte)x, Y = (byte)y, CandidateX = (byte)x, CandidateY = (byte)y };
        return true;
    }

    private void MonsterAttacks(Ultima2InteriorActor actor)
    {
        var special = random() < SpecialAttackChance;
        if (actor.Floor != Floor)
            return;
        if (special)
        {
            switch (actor.Monster)
            {
                case TorchExtinguisher:
                    if (LightTurns != 0)
                        AppendInteriorMessage(Ultima2InteriorMessage.TorchBlownOut, beeps: true);
                    LightTurns = 0;
                    return;
                case Gremlin:
                    AppendInteriorMessage(Ultima2InteriorMessage.StolenFood, beeps: true);
                    Eat(StolenFood);
                    return;
                case SleepCaster:
                    AppendInteriorMessage(Ultima2InteriorMessage.StrongMagic, beeps: true);
                    sleep = random() & 7;
                    report?.Invoke(Ultima2TurnEvent.HostileMagic);
                    return;
            }
        }
        Sound(Ultima2SoundCue.MonsterApproach);
        var defence = PackedAmount(packedStamina) / 2 + DefenceArmourBonus * Armour + BaseInteriorDefence - (Floor + 1);
        if (DefenceRoll(byte.MaxValue) + 1 <= defence)
            return;
        Sound(Ultima2SoundCue.Damage, Ultima2EffectPicture.Inverted);
        DamagePacked(0, (random() & 0x77) + ((4 * Floor) & 0x77));
    }
}
