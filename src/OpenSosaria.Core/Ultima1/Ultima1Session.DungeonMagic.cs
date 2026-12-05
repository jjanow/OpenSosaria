using static OpenSosaria.Core.Ultima1DungeonFloor;
using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

public sealed partial class Ultima1Session
{
    private void CastInDungeon(Ultima1DungeonEntry dungeon, string name, Ultima1TextCatalogue text, int spell)
    {
        var incantation = text.ReadName(Ultima1NameList.Incantations, spell);
        if (spell == Ultima1Spell.Prayer)
        {
            spell = random.Roll(Ultima1Spell.Open, Ultima1Spell.Kill);
            if (spell == Ultima1Spell.UnlistedInShops)
                spell = Ultima1Spell.LadderDown;
        }

        var (outcome, response, strike) = DungeonSpellEffect(dungeon, spell, text);
        var message = response.Length == 0 ? incantation : incantation + "\n" + response;
        FinishCast(new(outcome, name, message, strike));
    }

    private (Ultima1CastOutcome Outcome, string Response, Ultima1AttackResult? Strike) DungeonSpellEffect(
        Ultima1DungeonEntry dungeon, int spell, Ultima1TextCatalogue text)
    {
        if (spell == Ultima1Spell.UnlistedInShops)
            return (Ultima1CastOutcome.NoEffect, "", null);

        if (spell is Ultima1Spell.MagicMissile or Ultima1Spell.Kill)
        {
            var missile = spell == Ultima1Spell.MagicMissile;
            var target = missile ? FindDungeonTarget(dungeon, DungeonMissileRange) : DungeonCellAhead(dungeon);
            if (target is not { } cell || !dungeon.Floor.TryGetTerrain(cell, out var creature) ||
                creature.CreatureIndex == NoCreature)
                return (Ultima1CastOutcome.Failed, text.Read(SpellFailed), null);

            var damage = missile ? RollMissileDamage() : DungeonKillDamage;
            var strike = ResolveDungeonStrike(dungeon, cell, DungeonSpellAccuracy, damage, text);
            return (Ultima1CastOutcome.Projectile, "", strike);
        }

        if (spell == Ultima1Spell.Blink)
            return TryDungeonBlink(dungeon)
                ? (Ultima1CastOutcome.Teleported, text.Read(DungeonBlinked), null)
                : (Ultima1CastOutcome.Failed, text.Read(SpellFailed), null);

        var position = spell is Ultima1Spell.Create or Ultima1Spell.Destroy ? DungeonCellAhead(dungeon) : dungeon.Position;
        if (dungeon.Floor.TryGetTerrain(position, out var tile))
        {
            switch (spell)
            {
                case Ultima1Spell.Open when tile.Fixture == Coffin:
                case Ultima1Spell.Unlock when tile.Fixture == Chest:
                    ChangeDungeonCell(dungeon, position, tile with { Fixture = NoFixture });
                    var coin = AwardDungeonCoin(random.Roll(3, dungeon.Depth * dungeon.Depth + 9), text);
                    var container = text.Read(spell == Ultima1Spell.Open ? DungeonCoffin : DungeonChest);
                    return (Ultima1CastOutcome.OpenedContainer, container + text.Read(DungeonContainerOpened) + "\n" + coin, null);

                case Ultima1Spell.LadderDown when dungeon.Depth < MaximumDepth:
                case Ultima1Spell.LadderUp:
                    if (tile.Geometry != ForceField && ((position.X | position.Y) & 1) != 0)
                    {
                        var ladder = spell == Ultima1Spell.LadderUp ? UpLadder : DownLadder;
                        ChangeDungeonCell(dungeon, position, tile with { Geometry = ladder });
                        return (Ultima1CastOutcome.CreatedLadder, text.Read(DungeonLadderCreated), null);
                    }
                    break;

                case Ultima1Spell.Create when tile.Geometry == Ultima1DungeonFloor.Open &&
                    tile.CreatureIndex == NoCreature && tile.Fixture == NoFixture:
                    ChangeDungeonCell(dungeon, position, tile with { Geometry = ForceField });
                    return (Ultima1CastOutcome.CreatedField, text.Read(DungeonFieldCreated), null);

                case Ultima1Spell.Destroy when tile.Geometry == ForceField:
                    ChangeDungeonCell(dungeon, position, tile with { Geometry = Ultima1DungeonFloor.Open });
                    return (Ultima1CastOutcome.DestroyedField, text.Read(DungeonFieldDestroyed), null);
            }
        }

        return (Ultima1CastOutcome.Failed, text.Read(SpellFailed), null);
    }

    private bool TryDungeonBlink(Ultima1DungeonEntry dungeon)
    {
        var entrySeed = random.EncounterState;
        do
        {
            var position = (X: random.Roll(1, Side - 2), Y: random.Roll(1, Side - 2));
            if (position != dungeon.Position && dungeon.Floor.TryGetTerrain(position, out var cell) &&
                !BlocksContents(cell.Geometry) && cell.CreatureIndex == NoCreature)
            {
                AreaEntry = dungeon with { Position = position };
                return true;
            }
        }
        while (random.EncounterState != entrySeed);

        // A generated floor has eligible cells. Reject an unusable supplied floor after a full random cycle.
        return false;
    }
}
