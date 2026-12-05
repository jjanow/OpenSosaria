using System.Globalization;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

public enum Ultima1CastleAudienceStage { Offer, Payment, Continue }

public enum Ultima1CastleAudienceOutcome
{
    NoThrone,
    GuardsAlerted,
    Cancelled,
    CannotAfford,
    Healed,
    QuestAssigned,
    QuestActive,
    QuestRewarded
}

public sealed record Ultima1CastleAudiencePrompt(Ultima1CastleAudienceStage Stage,
    IReadOnlyList<string> Lines, string PaymentInput = "");

public sealed record Ultima1CastleAudienceResult(Ultima1CastleAudienceOutcome Outcome,
    IReadOnlyList<string> Lines, bool PlayRejectionSound);

public sealed partial class Ultima1SurfaceSession
{
    private static readonly int[] CastleMonsterNames = [0x12f1, 0x1302, 0x1313, 0x131d];

    private static readonly int[][] CastleGemClues =
    [
        [0x13ab, 0x13ca, 0x13e6],
        [0x1405, 0x1423, 0x143e, 0x1459],
        [0x146f, 0x148b, 0x14a6, 0x14c0],
        [0x14d4, 0x14f2, 0x1510, 0x152e]
    ];

    private Ultima1CastleAudienceResult? pendingAudienceResult;

    public Ultima1CastleAudiencePrompt? CastleAudiencePrompt { get; private set; }
    public Ultima1CastleAudienceResult? LastCastleAudienceResult { get; private set; }

    private void StartCastleAudience(Ultima1Settlement castle, int castleNumber)
    {
        var text = RequireText();
        var title = text.Read(0x156a);
        LastCastleAudienceResult = null;
        if (castle.CounterAt(areas.ActiveArea.State.Position) != 62)
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.NoThrone, [title, text.Read(0x157d)], false));
        else if (castle.GuardsAlerted)
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.GuardsAlerted, [title, text.Read(0x158d)], false));
        else if (Character.CastleQuest(castleNumber) == 1)
            RewardCastleQuest(castle, castleNumber, text);
        else
            CastleAudiencePrompt = new(Ultima1CastleAudienceStage.Offer,
                [title, text.Read(0x15a5), text.Read(0x15bb)]);
    }

    /// <summary>Feeds one key to the current castle audience prompt.</summary>
    public void EnterCastleAudienceKey(char key)
    {
        var prompt = CastleAudiencePrompt ?? throw new InvalidOperationException("The castle audience prompt is closed.");
        if (key == '\0')
            return;

        var text = RequireText();
        switch (prompt.Stage)
        {
            case Ultima1CastleAudienceStage.Offer:
                if (key is 'p' or 'P')
                    CastleAudiencePrompt = new(Ultima1CastleAudienceStage.Payment,
                        [text.Read(0x15d0), text.Read(0x15d6)]);
                else if (key is 's' or 'S')
                    OfferCastleService(settlement!.CastleNumber!.Value, text);
                else
                    FinishCastleAudience(new(Ultima1CastleAudienceOutcome.Cancelled, [text.Read(0x15c8)], false));
                break;
            case Ultima1CastleAudienceStage.Payment:
                var (digits, submitted) = ReadQuantityKey(prompt.PaymentInput, key);
                if (submitted)
                    PayForHealing(digits.Length == 0 ? 0 : int.Parse(digits, CultureInfo.InvariantCulture), text);
                else
                    CastleAudiencePrompt = prompt with { PaymentInput = digits };
                break;
            case Ultima1CastleAudienceStage.Continue:
                if (key is '\r' or ' ')
                    FinishCastleAudience(pendingAudienceResult!);
                break;
        }
    }

    private void PayForHealing(int amount, Ultima1DosText text)
    {
        if (amount == 0)
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.Cancelled, [text.Read(0x3df)], false));
        else if (amount > (short)Coin)
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.CannotAfford, [text.Read(0x3e4)], Character.SoundEnabled));
        else
        {
            Coin -= (ushort)amount;
            var gain = amount * 3 / 2;
            var hitPoints = unchecked((short)(Character.HitPoints + gain));
            Character = Character.WithHitPoints((ushort)Math.Clamp((int)hitPoints, 0, 9999));
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.Healed,
                [text.Read(0x15e1), FormattableString.Invariant($"{text.Read(0x15f7)}{gain}{text.Read(0x15fd)}")], false));
        }
    }

    private void OfferCastleService(int castleNumber, Ultima1DosText text)
    {
        if (Character.CastleQuest(castleNumber) == -1)
        {
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.QuestActive, [text.Read(0x1609), text.Read(0x161d)], false));
            return;
        }

        Character = Character.WithCastleQuest(castleNumber, -1);
        var assignment = castleNumber % 2 == 1
            ? new[] { text.Read(0x1328), text.ReadName(0x307c, 49 - castleNumber) }
            : new[] { text.Read(0x12df), text.Read(CastleMonsterNames[castleNumber / 2 - 1]) };
        AwaitCastleAcknowledgement(Ultima1CastleAudienceOutcome.QuestAssigned,
            [.. assignment, text.Read(0x133a), text.Read(0x134e)], text);
    }

    private void RewardCastleQuest(Ultima1Settlement castle, int castleNumber, Ultima1DosText text)
    {
        Character = Character.WithCastleQuest(castleNumber, 0);
        var lines = new List<string> { text.Read(0x1543) + Character.Name + text.Read(0x1548), text.Read(0x1555) };
        if (castleNumber % 2 == 1)
        {
            var strength = (short)Character.Strength;
            var gain = unchecked((short)(99 - strength)) / 8;
            if (gain == 0 && strength != 99)
                gain = 1;
            Character = Character.WithStrength(unchecked((ushort)(strength + gain)));
            var plural = gain == 1 ? "" : "s";
            lines.Add(text.Read(0x1361));
            lines.Add(FormattableString.Invariant($"{gain}{text.Read(0x137b)}{plural}{text.Read(0x1382)}"));
        }
        else
        {
            var gem = Continent(Position);
            Character = Character.WithGemQuantity(gem, unchecked((ushort)(Character.GetGemQuantity(gem) + 1)));
            if (gem == 3)
                castle.CachePermissions = 9;
            lines.Add(text.Read(0x1390));
            lines.AddRange(CastleGemClues[gem].Select(text.Read));
        }

        AwaitCastleAcknowledgement(Ultima1CastleAudienceOutcome.QuestRewarded, lines.AsReadOnly(), text);
    }

    private void AwaitCastleAcknowledgement(Ultima1CastleAudienceOutcome outcome, IReadOnlyList<string> lines,
        Ultima1DosText text)
    {
        pendingAudienceResult = new(outcome, lines, false);
        CastleAudiencePrompt = new(Ultima1CastleAudienceStage.Continue, [.. lines, text.Read(0x19d2)]);
    }

    private void FinishCastleAudience(Ultima1CastleAudienceResult result)
    {
        CastleAudiencePrompt = null;
        pendingAudienceResult = null;
        LastCastleAudienceResult = result;
        areas.TakeAction(OverworldAction.Wait);
    }
}
