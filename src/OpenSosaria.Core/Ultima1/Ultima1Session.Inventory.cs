namespace OpenSosaria.Core;

public sealed partial class Ultima1Session
{
    private Queue<Ultima1ZtatsPage>? ztatsPages;

    public string? ReadyCategoryPrompt { get; private set; }
    public Ultima1ReadyMenu? ReadyMenu { get; private set; }
    public string? LastReadyMessage { get; private set; }
    public Ultima1ZtatsPage? ZtatsPage => ztatsPages?.Peek();

    /// <summary>Opens Ready's timed category prompt without spending a turn.</summary>
    public void StartReady()
    {
        BeginAreaCommand();
        ReadyCategoryPrompt = RequireInventory().CategoryPrompt;
        LastReadyMessage = null;
    }

    /// <summary>Opens the selected category. A null category ends the command as no selection.</summary>
    public void ChooseReadyCategory(Ultima1EquipmentKind? kind)
    {
        if (ReadyCategoryPrompt is null)
            throw new InvalidOperationException("The Ready category prompt is closed.");

        var inventory = RequireInventory();
        if (kind is Ultima1EquipmentKind category)
        {
            ReadyMenu = inventory.ReadyMenu(Character, category);
            ReadyCategoryPrompt = null;
            return;
        }

        LastReadyMessage = inventory.NoSelection;
        ReadyCategoryPrompt = null;
        idlePolls = 0;
        areas.TakeAction(OverworldAction.Wait);
    }

    /// <summary>Closes Ready and spends a turn. A null or unavailable inventory index keeps the equipment.</summary>
    public void ChooseReadyItem(int? index)
    {
        var menu = ReadyMenu ?? throw new InvalidOperationException("The Ready item prompt is closed.");
        (Character, LastReadyMessage) = RequireInventory().ReadyItem(Character, menu.Kind, index);
        ReadyMenu = null;
        idlePolls = 0;
        areas.TakeAction(OverworldAction.Wait);
    }

    /// <summary>Opens the inventory using the live character state.</summary>
    public void OpenZtats()
    {
        BeginAreaCommand();
        ztatsPages = RequireInventory().Ztats(Character, Coin, Experience, TransportIndex);
    }

    /// <summary>Acknowledges the current inventory page. Closing the final page spends one turn.</summary>
    public void AdvanceZtats()
    {
        var pages = ztatsPages ?? throw new InvalidOperationException("The inventory is closed.");
        pages.Dequeue();
        if (pages.Count != 0)
            return;

        ztatsPages = null;
        areas.TakeAction(OverworldAction.Wait);
    }
}
