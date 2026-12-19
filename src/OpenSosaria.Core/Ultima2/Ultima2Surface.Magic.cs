namespace OpenSosaria.Core;

internal sealed partial class Ultima2Surface
{
    private const int Staff = 2;
    private const int FirstClericSpell = 4;
    private const int FirstWizardSpell = 7;

    public int Spell { get; private set; } = readySpell;

    private Ultima2SurfaceResult ReadySpell(int spell)
    {
        Spell = spell;
        EquipmentPrompt = null;
        LastDialogue = interiorText?.Invoke(Ultima2InteriorMessage.SpellReady) + spellName?.Invoke(Spell);
        UpdateWorld(InteriorMap is null ? Map.Cell(X, Y) : InteriorMap.Cell(Floor, X, Y));
        return IsDead ? Ultima2SurfaceResult.Died : Ultima2SurfaceResult.SpellReady;
    }

    private Ultima2SurfaceResult CastSpell()
    {
        LastDialogue = interiorText?.Invoke(Ultima2InteriorMessage.Cast) + spellName?.Invoke(Spell);
        // [U] The manual restricts casting by location and profession. DOS allows the attempt
        // with either casting item, and spends the spell even when the location is invalid.
        if (InteriorMap is null && !choices.ConsumeOutdoorSpells ||
            !choices.AllowUnrestrictedMagic && !CanCastSchool())
            return MagicFailed();
        if (items[Wand] == 0 && items[Staff] == 0)
            return InteriorReply(Ultima2SurfaceResult.SpellFailed, Ultima2InteriorMessage.NeedWandOrStaff);
        if (Spell <= 0 || Spell > Trade.Spells.Length || Trade.Spells[Spell - 1] == 0)
            return InteriorReply(Ultima2SurfaceResult.SpellFailed, Ultima2InteriorMessage.NoSpell);
        Trade.Spells[Spell - 1]--;
        if (InteriorMap is null)
            return MagicFailed();
        // [U] The manual describes Wisdom as affecting spell success. No such check exists
        // in the decoded DOS Cast routine; every spell retains its observed failure conditions.
        return Spell switch
        {
            1 => MagicalLight(),
            2 => ChangeFloor(up: false, magical: true),
            3 => ChangeFloor(up: true, magical: true),
            4 => Passwall(),
            5 => ExitInterior(),
            6 => random() < 128 ? CastAtMonster(kill: true) : MagicFailed(),
            7 => CastAtMonster(kill: false),
            8 => Blink(),
            9 => CastAtMonster(kill: true),
            _ => MagicFailed()
        };
    }

    private bool CanCastSchool() => Trade.Profession switch
    {
        Cleric => Spell < FirstWizardSpell,
        Wizard => Spell < FirstClericSpell || Spell >= FirstWizardSpell,
        _ => false
    };

    private Ultima2SurfaceResult MagicalLight()
    {
        LightTurns = LightDuration;
        return Ultima2SurfaceResult.SpellCast;
    }

    private Ultima2SurfaceResult Passwall()
    {
        var (dx, dy) = Forward;
        var x = X + dx;
        var y = Y + dy;
        var map = InteriorMap!;
        if (!Ultima2InteriorMap.Contains(Floor, x, y) || x == 0 || y == 0 || (map.Cell(Floor, x, y) & Wall) == 0)
            return MagicFailed();
        map.SetCell(Floor, x, y, 0);
        return Ultima2SurfaceResult.SpellCast;
    }

    private Ultima2SurfaceResult Blink()
    {
        var x = (random() & 15) | 1;
        var y = (random() & 15) | 1;
        if (InteriorMap!.Cell(Floor, x, y) != 0)
            return MagicFailed();
        (X, Y) = (x, y);
        return Ultima2SurfaceResult.SpellCast;
    }

    private Ultima2SurfaceResult CastAtMonster(bool kill)
    {
        var slot = AdjacentMonster();
        if (slot <= 0)
            return MagicFailed();
        var level = Experience / 100;
        var packedLevel = (level / 10 << 4) | (level % 10);
        var missile = (packedLevel * 2 & 255) + 30 + (packedLevel >= 128 ? 1 : 0);
        var damage = kill ? byte.MaxValue : (missile & 255) + (missile < 256 ? 1 : 0);
        return DamageInteriorMonster(slot, damage);
    }

    private Ultima2SurfaceResult MagicFailed() => InteriorReply(Ultima2SurfaceResult.SpellFailed, Ultima2InteriorMessage.SpellFailed);
}
