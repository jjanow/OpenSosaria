using System.Globalization;
using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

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

public sealed partial class Ultima1Session
{
    private Ultima1CastleAudienceResult? pendingAudienceResult;

    public Ultima1CastleAudiencePrompt? CastleAudiencePrompt { get; private set; }
    public Ultima1CastleAudienceResult? LastCastleAudienceResult { get; private set; }

    private void StartCastleAudience(Ultima1Settlement castle, int castleNumber)
    {
        var text = RequireText();
        var title = text.Read(AudienceTitle);
        LastCastleAudienceResult = null;
        if (castle.CounterAt(areas.ActiveArea.State.Position) != Ultima1SettlementTile.Throne)
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.NoThrone, [title, text.Read(AudienceNoThrone)], false));
        else if (castle.GuardsAlerted)
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.GuardsAlerted,
                [title, text.Read(AudienceGuardsAlerted)], false));
        else if (Character.CastleQuest(castleNumber) == 1)
            RewardCastleQuest(castle, castleNumber, text);
        else
            CastleAudiencePrompt = new(Ultima1CastleAudienceStage.Offer,
                [title, text.Read(AudienceOfferLine1), text.Read(AudienceOfferLine2)]);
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
                        [text.Read(AudiencePaymentLine1), text.Read(AudiencePaymentLine2)]);
                else if (key is 's' or 'S')
                    OfferCastleService(settlement!.CastleNumber!.Value, text);
                else
                    FinishCastleAudience(new(Ultima1CastleAudienceOutcome.Cancelled, [text.Read(AudienceCancelled)], false));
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

    private void PayForHealing(int amount, Ultima1TextCatalogue text)
    {
        if (amount == 0)
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.Cancelled, [text.Read(AudiencePaymentCancelled)], false));
        else if (amount > (short)Coin)
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.CannotAfford, [text.Read(AudienceCannotAfford)],
                Character.SoundEnabled));
        else
        {
            Coin -= (ushort)amount;
            var gain = amount * 3 / 2;
            var hitPoints = unchecked((short)(Character.HitPoints + gain));
            Character = Character.WithHitPoints((ushort)Math.Clamp((int)hitPoints, 0, Ultima1World.CounterCap));
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.Healed,
                [
                    text.Read(AudienceHealed),
                    FormattableString.Invariant(
                        $"{text.Read(AudienceHealedAmountPrefix)}{gain}{text.Read(AudienceHealedAmountSuffix)}")
                ], false));
        }
    }

    private void OfferCastleService(int castleNumber, Ultima1TextCatalogue text)
    {
        if (Character.CastleQuest(castleNumber) == -1)
        {
            FinishCastleAudience(new(Ultima1CastleAudienceOutcome.QuestActive,
                [text.Read(QuestActiveLine1), text.Read(QuestActiveLine2)], false));
            return;
        }

        Character = Character.WithCastleQuest(castleNumber, -1);
        var assignment = castleNumber % 2 == 1
            ? new[]
            {
                text.Read(QuestFindLandmark),
                text.ReadName(Ultima1NameList.Landmarks, Ultima1LandmarkId.LastSignpost + 1 - castleNumber)
            }
            : new[] { text.Read(QuestKillMonster), text.ReadName(Ultima1NameList.CastleQuestMonsters, castleNumber / 2 - 1) };
        AwaitCastleAcknowledgement(Ultima1CastleAudienceOutcome.QuestAssigned,
            [.. assignment, text.Read(QuestAssignedLine1), text.Read(QuestAssignedLine2)], text);
    }

    private void RewardCastleQuest(Ultima1Settlement castle, int castleNumber, Ultima1TextCatalogue text)
    {
        Character = Character.WithCastleQuest(castleNumber, 0);
        var lines = new List<string>
        {
            text.Read(QuestRewardGreetingPrefix) + Character.Name + text.Read(QuestRewardGreetingSuffix),
            text.Read(QuestRewardLine)
        };
        if (castleNumber % 2 == 1)
        {
            var strength = (short)Character.Strength;
            var gain = unchecked((short)(99 - strength)) / 8;
            if (gain == 0 && strength != 99)
                gain = 1;
            Character = Character.WithStrength(unchecked((ushort)(strength + gain)));
            var plural = gain == 1 ? "" : "s";
            lines.Add(text.Read(QuestStrengthReward));
            lines.Add(FormattableString.Invariant(
                $"{gain}{text.Read(QuestStrengthUnit)}{plural}{text.Read(QuestStrengthSuffix)}"));
        }
        else
        {
            var gem = Continent(Position);
            Character = Character.WithGemQuantity(gem, unchecked((ushort)(Character.GetGemQuantity(gem) + 1)));
            if (gem == Ultima1World.ContinentCount - 1)
                castle.CachePermissions = 9;
            lines.Add(text.Read(QuestGemReward));
            lines.AddRange(text.ReadBlock(Ultima1TextBlock.CastleGemClues, gem));
        }

        AwaitCastleAcknowledgement(Ultima1CastleAudienceOutcome.QuestRewarded, lines.AsReadOnly(), text);
    }

    private void AwaitCastleAcknowledgement(Ultima1CastleAudienceOutcome outcome, IReadOnlyList<string> lines,
        Ultima1TextCatalogue text)
    {
        pendingAudienceResult = new(outcome, lines, false);
        CastleAudiencePrompt = new(Ultima1CastleAudienceStage.Continue, [.. lines, text.Read(ContinuePrompt)]);
    }

    private void FinishCastleAudience(Ultima1CastleAudienceResult result)
    {
        CastleAudiencePrompt = null;
        pendingAudienceResult = null;
        LastCastleAudienceResult = result;
        areas.TakeAction(OverworldAction.Wait);
    }
}
