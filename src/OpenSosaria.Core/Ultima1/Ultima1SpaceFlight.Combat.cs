namespace OpenSosaria.Core;

public sealed partial class Ultima1SpaceFlight
{
    private void Fire()
    {
        if (View == Ultima1SpaceView.Top)
        {
            LastEvent = Ultima1SpaceEvent.WrongView;
            return;
        }
        if (!SpendFuel(10))
            return;

        if (Target is not { } enemy ||
            !rules.AimBounds[enemy.Appearance].Contains(Reticle.X - enemy.Position.X, Reticle.Y - enemy.Position.Y))
        {
            LastEvent = Ultima1SpaceEvent.Missed;
            return;
        }

        Character = Character.WithSpaceKill();
        if (Character.EnemyVesselsDestroyed == 20)
            SeedStars();
        LastEvent = IsSpaceAce ? Ultima1SpaceEvent.SpaceAce : Ultima1SpaceEvent.EnemyDestroyed;
        Target = --CurrentSector.Enemies == 0 ? null : NewTarget();
    }

    private Ultima1SpaceTarget NewTarget() => new((random.Roll(40, 280), random.Roll(40, 120)), 0);

    private void StepCombat(bool jumping = false)
    {
        AdvanceStars();
        if (!jumping)
            MoveReticle();
        if (CurrentSector.Enemies == 0)
            return;

        var enemy = Target.GetValueOrDefault();
        var dx = Reticle.X - enemy.Position.X;
        var dy = Reticle.Y - enemy.Position.Y;
        var (x, y) = (enemy.Position.X - Math.Sign(dx), enemy.Position.Y - Math.Sign(dy));
        if (x is < 30 or > 280 || y is < 24 or > 125)
            Target = jumping ? null : NewTarget();
        else
        {
            enemy = enemy with { Position = (x, y) };
            if (enemyTimer > 15 || (jumping && enemyTimer >= 8 - Speed))
            {
                if (random.Roll(1, 10 * (Speed + 3)) > 20 || jumping)
                    enemy = enemy with { Appearance = enemy.Appearance + 1 };
                enemyTimer = 0;
                Target = enemy.Appearance <= 6 ? enemy : jumping ? null : NewTarget();
            }
            else
            {
                enemyTimer++;
                Target = enemy;
            }
        }

        if (Target is not { } target)
            return;
        var attack = random.Roll(1, 200);
        if (jumping || attack >= 4 || target.Appearance == 0)
            return;
        sounds.Add(Ultima1SpaceSound.AlienFired);
        if (random.Roll(1, 255) >= 64)
            return;

        sounds.Add(Ultima1SpaceSound.ShieldHit);

        player.Shields = Math.Max(0, player.Shields - 321);
        if (player.Shields == 0)
            Return(Ultima1SpaceEvent.ShieldsDepleted, Character.WithOverlayDefeat());
        else
            LastEvent = Ultima1SpaceEvent.ShieldHit;
    }

    private void MoveReticle()
    {
        var (dx, dy) = reticleStep;
        var (x, y) = (Reticle.X + dx, Reticle.Y + dy);
        if (x is <= 20 or >= 300)
        {
            x = Reticle.X;
            dx = 0;
        }
        if (y is <= 20 or >= 140)
        {
            y = Reticle.Y;
            dy = 0;
        }
        Reticle = (x, y);
        reticleStep = (dx, dy);
    }

    private void SeedStars()
    {
        for (var i = 0; i < stars.Length; i++)
            stars[i] = NewStar();
    }

    private (int X, int Y) NewStar()
    {
        var quadrant = random.Roll(0, 255) / 64;
        var x = random.Roll(2, 255) / 2;
        var y = random.Roll(4, 255) / 4;
        var offset = (X: quadrant is 1 or 2 ? -x : x, Y: quadrant >= 2 ? -y : y);
        return StarIsVisible(offset) ? offset : (5000, 5000);
    }

    private bool StarIsVisible((int X, int Y) offset) =>
        Reticle.X + offset.X is > 20 and < 300 && Reticle.Y + offset.Y is > 20 and < 140;

    private void AdvanceStars()
    {
        // The DOS frame routine clicks the speaker as it starts and as it ends.
        sounds.Add(Ultima1SpaceSound.Frame);
        for (var i = 0; i < stars.Length; i++)
        {
            var (x, y) = stars[i];
            var offset = (x + Expansion(x, 8), y + Expansion(y, 6));
            stars[i] = StarIsVisible(offset) ? offset : NewStar();
        }

        static int Expansion(int value, int divisor) => value / divisor == 0 ? Math.Sign(value) : value / divisor;
    }

    private void AnimateJump()
    {
        var seed = (ushort)(Ultima1DosSave.ClockSeed(clock.GetLocalNow()) | 0xbbbb);
        var startingSpeed = Speed;
        var phaseLength = startingSpeed < 4 ? 11 : 16;
        reticleStep = default;
        enemyTimer = 20;
        for (; Speed < 9; Speed++)
        {
            for (var tick = 0; tick < phaseLength; tick++)
                StepCombat(jumping: true);
        }

        Speed = 0;
        random.SetEncounterState(seed);
        SeedStars();
        for (var tick = 0; tick < 201; tick++)
            AdvanceStars();
        random.SetEncounterState(seed);
        SeedStars();
        for (var tick = 0; tick < 200; tick++)
            AdvanceStars();
        for (Speed = 8; Speed > startingSpeed; Speed--)
        {
            for (var tick = 0; tick < phaseLength; tick++)
                AdvanceStars();
        }
        Speed = startingSpeed;
    }
}
