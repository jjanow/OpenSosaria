namespace OpenSosaria.Core;

public enum Ultima2SharedPrompt { View, Status, Yell, Save }

internal enum Ultima2SharedMessage
{
    Jump, Negate, NoCoin, RubCoin, Quit, QuitOutdoors, QuitEarth, QuitFoot, Saving, ViewWhat, ViewHelm, Yell,
    Enter, EnterWhat, EnterFoot, EnterVillage, EnterTown, EnterCastle, EnterTower, EnterDungeon, Sign,
    SignLegends, SignPrehistoric, SignAncient, SignPresent, SignFuture
}

/// <summary>What the DOS edition prints when something happens to the player.</summary>
internal enum Ultima2EventMessage
{
    FieldAverted, FieldDamage, LegsParalysed, LegMagic, LegMagicAverted, ArmMagic, ArmMagicAverted, MagicMissile,
    SleepMagic, SleepMagicAverted, MinaxAttack, Theft
}

internal sealed partial class Ultima2Surface
{
    private const int StrangeCoin = 13;
    private const int NegateDuration = 20;

    public Ultima2SharedPrompt? SharedPrompt { get; private set; }
    public int NegateTurns { get; private set; }

    private Ultima2SurfaceResult SharedCommand(Ultima2SurfaceCommand command)
    {
        switch (command)
        {
            case Ultima2SurfaceCommand.Jump:
                return SharedReply(Ultima2SurfaceResult.Jumped, Ultima2SharedMessage.Jump);
            case Ultima2SurfaceCommand.Negate:
                LastDialogue = sharedText?.Invoke(Ultima2SharedMessage.Negate);
                if (items[StrangeCoin] == 0)
                    return SharedReply(Ultima2SurfaceResult.Blocked, Ultima2SharedMessage.NoCoin);
                items[StrangeCoin]--;
                NegateTurns = NegateDuration;
                return SharedReply(Ultima2SurfaceResult.Negated, Ultima2SharedMessage.RubCoin);
            case Ultima2SurfaceCommand.Quit:
                LastDialogue = sharedText?.Invoke(Ultima2SharedMessage.Quit);
                if (Area != Ultima2EarthArea.Surface)
                    return SharedReply(Ultima2SurfaceResult.Blocked, Ultima2SharedMessage.QuitOutdoors);
                if (Planet != Earth)
                    return SharedReply(Ultima2SurfaceResult.Blocked, Ultima2SharedMessage.QuitEarth);
                if (IsMounted)
                    return SharedReply(Ultima2SurfaceResult.Blocked, Ultima2SharedMessage.QuitFoot);
                SharedPrompt = Ultima2SharedPrompt.Save;
                return SharedReply(Ultima2SurfaceResult.AwaitingSave, Ultima2SharedMessage.Saving);
            case Ultima2SurfaceCommand.View:
                if (items[Helm] == 0 || InteriorMap is not null)
                    return SharedReply(Ultima2SurfaceResult.Blocked, Ultima2SharedMessage.ViewWhat);
                items[Helm]--;
                SharedPrompt = Ultima2SharedPrompt.View;
                return SharedReply(Ultima2SurfaceResult.AwaitingSharedInput, Ultima2SharedMessage.ViewHelm);
            case Ultima2SurfaceCommand.Yell:
                SharedPrompt = Ultima2SharedPrompt.Yell;
                return SharedReply(Ultima2SurfaceResult.AwaitingSharedInput, Ultima2SharedMessage.Yell);
            case Ultima2SurfaceCommand.Ztatus:
                SharedPrompt = Ultima2SharedPrompt.Status;
                return Ultima2SurfaceResult.AwaitingSharedInput;
            default:
                throw new ArgumentOutOfRangeException(nameof(command));
        }
    }

    private Ultima2SurfaceResult SharedReply(Ultima2SurfaceResult result, Ultima2SharedMessage message)
    {
        if (sharedText is not null)
            LastDialogue += sharedText(message);
        return result;
    }

    public Ultima2SurfaceResult PressSharedKey(char key)
    {
        if (SharedPrompt is null or Ultima2SharedPrompt.Save)
            throw new InvalidOperationException("No shared command is waiting for a key.");
        if (SharedPrompt == Ultima2SharedPrompt.Yell && key != '\r')
        {
            if (!char.IsControl(key))
                LastDialogue += key;
            return Ultima2SurfaceResult.AwaitingSharedInput;
        }
        return CompleteSharedCommand(Ultima2SurfaceResult.Passed);
    }

    public Ultima2SurfaceResult CompleteSave()
    {
        if (SharedPrompt != Ultima2SharedPrompt.Save)
            throw new InvalidOperationException("No save is waiting for completion.");
        return CompleteSharedCommand(Ultima2SurfaceResult.Saved);
    }

    private Ultima2SurfaceResult CompleteSharedCommand(Ultima2SurfaceResult result)
    {
        SharedPrompt = null;
        LastDialogue = null;
        UpdateWorld(InteriorMap is null ? Map.Cell(X, Y) : InteriorMap.Cell(Floor, X, Y));
        return IsDead ? Ultima2SurfaceResult.Died : result;
    }

    // Everybody's turn begins on a new line, and the prompt ends the last one.
    private void AppendEventMessage(Ultima2EventMessage message)
    {
        if (eventText?.Invoke(message) is { } text)
            LastDialogue += "\r" + text.TrimEnd('\r');
    }

    // The chosen manual rule freezes distant creatures, including on another floor.
    private bool IsNegated(int actorX, int actorY, int? actorFloor = null)
    {
        if (NegateTurns == 0)
            return false;
        if (actorFloor is { } floor && floor != Floor)
            return true;
        var dx = Math.Abs(actorX - X);
        var dy = Math.Abs(actorY - Y);
        if (Area == Ultima2EarthArea.Surface)
        {
            dx = Math.Min(dx, Ultima2SurfaceMap.Width - dx);
            dy = Math.Min(dy, Ultima2SurfaceMap.Width - dy);
        }
        return dx > 1 || dy > 1;
    }
}
