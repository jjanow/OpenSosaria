using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class MixedModeHudTests
{
    [Fact]
    public void CommandLinesScrollAndClearIndependentlyOfTheStatus()
    {
        var hud = new MixedModeHud(new Dictionary<string, IReadOnlyList<ModuleTextToken>>
        {
            ["prompt"] = [new ModuleTextToken.Text("> ")],
            ["food"] = [new ModuleTextToken.Text("F=")],
            ["hit-points"] = [new ModuleTextToken.Text("H=")],
            ["gold"] = [new ModuleTextToken.Text("G=")]
        });
        var status = new AkalabethSurfaceStatus(0.6, 0.5, 10);

        hud.Prompt();
        hud.Print("North");
        hud.Print("Blocked");
        hud.Prompt();
        Assert.Equal(["", "> North", "Blocked", "> "], hud.Lines.Select(line => line.Text));

        hud.Print("Pass");
        hud.Print("Chest", inverse: true);
        hud.Prompt();
        Assert.Equal(["Blocked", "> Pass", "Chest", "> "], hud.Lines.Select(line => line.Text));
        Assert.True(hud.Lines[2].Inverse);
        Assert.Equal(("F=.6", "H=.5", "G=10"), hud.Status(status));

        hud.Clear();
        hud.Prompt();
        Assert.Equal(["", "", "", "> "], hud.Lines.Select(line => line.Text));
        Assert.DoesNotContain(hud.Lines, line => line.Inverse);
        Assert.Equal(("F=.6", "H=.5", "G=10"), hud.Status(status));
    }

    [Fact]
    public void CommandColumnsWrapWithoutLosingText()
    {
        var hud = new MixedModeHud(new Dictionary<string, IReadOnlyList<ModuleTextToken>>
        {
            ["prompt"] = [new ModuleTextToken.Text("> ")]
        });
        var message = new string('a', MixedModeHud.CommandColumns - 2);

        hud.Prompt();
        hud.Print(message + "bc");
        hud.Prompt();

        Assert.Equal(["", "> " + message, "bc", "> "], hud.Lines.Select(line => line.Text));
    }

    [Fact]
    public void FullWidthOutputDoesNotScrollASecondTime()
    {
        var hud = new MixedModeHud(new Dictionary<string, IReadOnlyList<ModuleTextToken>>());
        var full = new string('a', MixedModeHud.CommandColumns);

        hud.Print("Earlier");
        hud.Print(full);

        Assert.Equal(["", "Earlier", full, ""], hud.Lines.Select(line => line.Text));
    }

    [Fact]
    public void LongCombatPromptKeepsRecentOutputAndDoesNotChangeHistory()
    {
        var hud = new MixedModeHud(new Dictionary<string, IReadOnlyList<ModuleTextToken>>());
        var full = new string('a', MixedModeHud.CommandColumns);
        hud.Print("Previous result");
        hud.Print("Latest result", inverse: true);
        var history = hud.Lines.ToArray();

        var display = hud.WithPrompt(full + "Continue").ToArray();

        Assert.Equal(["Previous result", "Latest result", full, "Continue"], display.Select(line => line.Text));
        Assert.True(display[1].Inverse);
        Assert.Equal(history, hud.Lines);
    }

    [Fact]
    public void OnlyPrintingImportedEntriesQueuesEachCueOnce()
    {
        IReadOnlyList<ModuleTextToken> first =
            [new ModuleTextToken.Text("Blocked"), new ModuleTextToken.Control("bell")];
        IReadOnlyList<ModuleTextToken> second =
            [new ModuleTextToken.Text("Hit"), new ModuleTextToken.Control("bell"), new ModuleTextToken.Control("bell")];
        var hud = new MixedModeHud(new Dictionary<string, IReadOnlyList<ModuleTextToken>>
        {
            ["blocked"] = first
        });

        _ = hud.WithPrompt(hud.Text("blocked")).ToArray();
        Assert.Null(hud.TakeSpeakerCue());

        hud.PrintEntry("blocked");
        hud.Print("Pause");
        hud.Print(second);
        Assert.Equal(["Blocked", "Pause", "Hit", ""], hud.Lines.Select(line => line.Text));
        Assert.Equal(Apple2Bell.Synthesize(first), hud.TakeSpeakerCue());
        Assert.Equal(Apple2Bell.Synthesize(second), hud.TakeSpeakerCue());
        Assert.Null(hud.TakeSpeakerCue());
    }
}
