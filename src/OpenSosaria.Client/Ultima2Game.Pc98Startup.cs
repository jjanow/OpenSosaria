using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The PC-9801 credits, logo, title, trademark, menu and character creation screens.</summary>
internal sealed partial class Ultima2Game
{
    private const int Pc98CreditsCounts = 150;
    private const int Pc98RevealPauseCounts = 5;
    private const int Pc98PresentsCounts = 45;
    private const int Pc98TrademarkCounts = 65;
    private const int Pc98PatchCounts = 3;
    private const int Pc98TitleCycles = 6;
    private const int Pc98TitlePatches = 6;
    private const int Pc98HeaderLeft = 8;
    private const int Pc98HeaderRight = 31;
    private const int Pc98AttributeRow = 6;
    private const int Pc98AttributeColumn = 11;
    private const int Pc98AttributeWidth = 17;
    private const int Pc98PromptRow = 17;
    private const int Pc98OptionRow = 19;
    // Measured on a PC-9801RS in MAME 0.285: the logo dissolve, and the disk reads that leave the last screen up.
    private static readonly TimeSpan Pc98RevealTime = TimeSpan.FromMilliseconds(1390);
    private static readonly TimeSpan Pc98MusicLoad = TimeSpan.FromMilliseconds(1570);
    private static readonly TimeSpan Pc98LogoLoad = TimeSpan.FromMilliseconds(1700);
    private static readonly TimeSpan Pc98TitleLoad = TimeSpan.FromMilliseconds(10710);
    private static readonly TimeSpan Pc98MenuLoad = TimeSpan.FromMilliseconds(2100);
    private static readonly TimeSpan Pc98SaveTime = TimeSpan.FromMilliseconds(3600);

    private bool pc98StartupKey;
    private bool pc98PresentsShown;
    private bool pc98TrademarksKeepPresents;
    private int pc98RevealSteps;
    private int pc98StartupCursor;
    private Ultima2CharacterCreation? pc98SaveHold;

    private bool IsPc98TitlePage => pc98Art is not null &&
        page is (Page.Credits or Page.Presents or Page.Banner or Page.Trademarks);

    private void StartPc98TitlePage()
    {
        pageDelay = TimeSpan.Zero;
        pc98TitleFrame = pc98TitleCycles = pc98RevealSteps = 0;
        pc98PresentsShown = false;
        if (page != Page.Presents)
            pc98StartupKey = false;
        pc98TitleWait = page switch
        {
            Page.Credits => Pc98TitleTick * Pc98CreditsCounts + Pc98MusicLoad + Pc98LogoLoad,
            Page.Trademarks => Pc98TitleTick * Pc98TrademarkCounts + Pc98MenuLoad,
            _ => Pc98TitleTick * (Random.Shared.Next(1, 37) + Pc98PatchCounts)
        };
        speaker.Stop();
    }

    /// <summary>
    /// The startup program reads the keyboard only between timer counts. A key typed during the credits or the logo
    /// dissolve waits until the Presents line is up; then any key leads to the trademark lines and the menu.
    /// </summary>
    private void PressPc98TitleKey()
    {
        if (page == Page.Banner)
            ShowPc98Trademarks(keepPresents: false);
        else
            pc98StartupKey = true;
    }

    private void ShowPc98Trademarks(bool keepPresents)
    {
        pc98TrademarksKeepPresents = keepPresents;
        Show(Page.Trademarks);
    }

    private void AdvancePc98Title()
    {
        switch (page)
        {
            case Page.Credits when elapsed >= pc98TitleWait:
                var pending = pc98StartupKey;
                Show(Page.Presents);
                pc98StartupKey = pending;
                break;
            case Page.Presents:
                AdvancePc98Presents();
                break;
            case Page.Trademarks when elapsed >= pc98TitleWait:
                Show(Page.Menu);
                break;
            case Page.Banner when elapsed >= pc98TitleWait:
                AdvancePc98Dragon();
                break;
        }
    }

    private void AdvancePc98Presents()
    {
        var steps = (int)Math.Min(Ultima2Pc98LogoReveal.Steps, elapsed / Pc98RevealTime * Ultima2Pc98LogoReveal.Steps);
        dirty |= steps != pc98RevealSteps;
        pc98RevealSteps = steps;
        var sinceText = elapsed - Pc98RevealTime - Pc98TitleTick * Pc98RevealPauseCounts;
        if (sinceText < TimeSpan.Zero)
            return;
        dirty |= !pc98PresentsShown;
        pc98PresentsShown = true;
        var counts = (int)(sinceText / Pc98TitleTick);
        // One more count follows the Presents line, then the title is read without looking at the keyboard.
        var loaded = sinceText >= Pc98TitleTick * (Pc98PresentsCounts + 1) + Pc98TitleLoad;
        if (pc98StartupKey && (counts is >= 1 and <= Pc98PresentsCounts + 1 || loaded))
            ShowPc98Trademarks(keepPresents: counts <= Pc98PresentsCounts);
        else if (loaded)
            Show(Page.Banner);
    }

    private void AdvancePc98Dragon()
    {
        if (pc98TitleCycles == Pc98TitleCycles)
        {
            Show(Page.Presents);
            pc98StartupKey = false;
            return;
        }
        elapsed -= pc98TitleWait;
        pc98TitleFrame++;
        pc98TitleWait = Pc98TitleTick * Pc98PatchCounts;
        if (pc98TitleFrame == Pc98TitlePatches)
        {
            pc98TitleCycles++;
            pc98TitleFrame = 0; // The last patch restores the first image.
            pc98TitleWait = Pc98TitleTick * (pc98TitleCycles == Pc98TitleCycles ? Random.Shared.Next(1, 19) :
                Random.Shared.Next(1, 37) + Pc98PatchCounts);
        }
        dirty = true;
    }

    private void DrawPc98TitlePage()
    {
        switch (page)
        {
            case Page.Presents:
                canvas.Pc98Reveal(pc98RevealSteps);
                if (pc98PresentsShown)
                    canvas.Pc98Text(pc98Art!.Presents, 14, 13);
                break;
            case Page.Credits:
                canvas.Pc98CreditsBars();
                ReadOnlySpan<int> columns = [16, 5, 2, 1, 6, 5, 5];
                ReadOnlySpan<int> rows = [2, 6, 12, 16, 18, 20, 22];
                for (var index = 0; index < pc98Art!.Credits.Length; index++)
                    canvas.Pc98Text(pc98Art.Credits[index], columns[index], rows[index]);
                break;
            case Page.Trademarks:
                canvas.Pc98Origin();
                if (pc98TrademarksKeepPresents)
                    canvas.Pc98Text(pc98Art!.Presents, 14, 13);
                ReadOnlySpan<int> trademarkColumns = [1, 2, 11, 1];
                ReadOnlySpan<int> trademarkRows = [17, 18, 19, 23];
                for (var index = 0; index < pc98Art!.Trademarks?.Length; index++)
                    canvas.Pc98Text(pc98Art.Trademarks[index], trademarkColumns[index], trademarkRows[index]);
                break;
            case Page.Banner:
                canvas.Pc98Title(pc98TitleFrame);
                break;
        }
        AddButton("Menu", () => Press('\x1b'));
    }

    /// <summary>The next cursor shape is due after each unanswered keyboard poll.</summary>
    private void AdvancePc98StartupCursor()
    {
        if (page is not (Page.Menu or Page.Creation) || (pc98SaveHold is null && pageDelay > TimeSpan.Zero))
            return;
        var frame = (int)(elapsed / Pc98KeyPoll);
        dirty |= frame != pc98StartupCursor;
        pc98StartupCursor = frame;
    }

    private void DrawPc98Menu()
    {
        canvas.Pc98Frame();
        canvas.Pc98Text($"*** {pc98Art!.Credits[0]} ***", 11, 6);
        canvas.Pc98Text($"{labels.Startup["Title1"].Trim()} {StartupText("Title2")}", 14, 9);
        canvas.Pc98Text(labels.Startup["Title3"].Trim(), 16, 10);
        canvas.Pc98Text(labels.Startup["Create"].Trim(), 6, 14);
        canvas.Pc98Text(labels.Startup["Play"].Trim(), 6, 15);
        canvas.Pc98Text(labels.Startup["Demo"].Trim(), 6, 16);
        DrawPc98Prompt(labels.Startup["Choice"].Trim(), 13, 18, 24);
    }

    private static string Own(string key) => CommandText.GetString(key)!;

    // The DOS title pads its short words with a second space.
    private string StartupText(string key) =>
        string.Join(' ', labels.Startup[key].Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private void DrawPc98Prompt(string text, int column, int row, int cursorColumn)
    {
        canvas.Pc98Text(text, column, row);
        canvas.Pc98Cursor(Math.Max(cursorColumn, column + text.Length + 1), row, pc98StartupCursor);
    }

    private void DrawPc98Creation(Ultima2CharacterCreation current)
    {
        canvas.Pc98Frame();
        canvas.Pc98BarTitle(top: true, Pc98HeaderLeft, Pc98HeaderRight, labels.Startup["Generation"].Trim(' ', ':'));
        var allocating = current.Step == Ultima2CreationStep.Attributes;
        if (allocating)
        {
            canvas.Pc98Text(StartupText("Points").Replace(" :", ":", StringComparison.Ordinal).Trim(), 6, 4);
            canvas.Pc98Text($"{current.PointsRemaining,3}", 32, 4);
        }
        for (var index = 0; index < current.Attributes.Count; index++)
            canvas.Pc98Text(labels.Attributes[index].Trim().TrimEnd('.').PadRight(Pc98AttributeWidth, '.') +
                $"{current.Attributes[index],2}", Pc98AttributeColumn, Pc98AttributeRow + index);
        if (current.Step > Ultima2CreationStep.Race)
            canvas.Pc98Text(Own("pc98-race") + labels.Races[current.RaceIndex], 14, 13);
        if (current.Step > Ultima2CreationStep.Sex)
            canvas.Pc98Text(Own("pc98-sex") + labels.Status[current.Sex == 'M' ? "Male" : "Female"], 14, 14);
        if (current.Step > Ultima2CreationStep.Profession)
            canvas.Pc98Text(Own("pc98-profession") + labels.Professions[current.ProfessionIndex], 14, 15);
        switch (current.Step)
        {
            case Ultima2CreationStep.Attributes:
                var selected = Pc98AttributeRow + (int)current.SelectedAttribute;
                canvas.Pc98SelectionArrows(10, 30, selected);
                var row = current.AllocationRejected ? 14 : Pc98PromptRow;
                var help = current.AllocationRejected ? Own("pc98-allocation-rejected") : Own("pc98-allocation-help");
                foreach (var line in help.Split('\n'))
                    canvas.Pc98Text(line, current.AllocationRejected ? 2 : 10, row++);
                break;
            case Ultima2CreationStep.Race:
                DrawPc98Choice(Own("pc98-race"), 20, labels.Races.Select((name, index) => $"{index + 1}) {name}"));
                break;
            case Ultima2CreationStep.Sex:
                DrawPc98Choice(Own("pc98-sex"), 19,
                    [$"M) {labels.Status["Male"]}", $"F) {labels.Status["Female"]}"]);
                break;
            case Ultima2CreationStep.Profession:
                DrawPc98Choice(Own("pc98-profession"), 21,
                    labels.Professions.Select((name, index) => $"{index + 1}) {name}"));
                break;
            case Ultima2CreationStep.Name:
                var prompt = Own("pc98-name");
                canvas.Pc98Text(prompt, 3, Pc98PromptRow);
                canvas.Pc98Text(current.Name, 19, Pc98PromptRow);
                canvas.Pc98Cursor(19 + current.Name.Length, Pc98PromptRow, pc98StartupCursor);
                break;
            default:
                canvas.Pc98Text(current.Name, 12, 4);
                var confirm = Own("pc98-save");
                canvas.Pc98Text(confirm, 3, 22);
                if (current.Step == Ultima2CreationStep.Complete)
                    canvas.Pc98Text(Own("pc98-yes"), 4 + confirm.Length, 22);
                else
                    canvas.Pc98Cursor(4 + confirm.Length, 22, pc98StartupCursor);
                break;
        }
    }

    private void DrawPc98Choice(string prompt, int cursorColumn, IEnumerable<string> options)
    {
        DrawPc98Prompt(prompt, 12, Pc98PromptRow, cursorColumn);
        var row = Pc98OptionRow;
        foreach (var option in options)
            canvas.Pc98Text(option, 12, row++);
    }

    private bool IsPc98GameLoading(Ultima2DosSurfaceSession live) =>
        diskTransition && displayedInterior is null && heldDiskSurface is null && live.Space is null;

    /// <summary>While the disk is read or written, the original leaves its screen up instead of clearing it.</summary>
    private void DrawPc98DiskWait()
    {
        if (pc98SaveHold is not null)
            DrawPc98Creation(pc98SaveHold);
        else if (page == Page.Play)
        {
            canvas.Pc98Frame(commands: true);
            canvas.Pc98Text(Own("pc98-wait"), 15, 10);
        }
    }
}
