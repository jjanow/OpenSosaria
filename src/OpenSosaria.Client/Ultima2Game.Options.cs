using System.Globalization;
using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>The options page of the Ultima II menu. The choices hold for the session and start as the settings say.</summary>
internal sealed partial class Ultima2Game
{
    private const char ManualStrengthKey = '1';
    private const int OptionsTitleRow = 4;
    private const int OptionsTextRow = 8;
    private const int OptionsColumn = 3;
    private Ultima2Options options = new() { ManualStrengthBonuses = ClientSettings.Current.IsOn(GameCatalog.Ultima2, GameCatalog.ManualStrength) };

    /// <summary>Opens the page from the menu and closes it again. Keyboard, mouse and gamepad all come here.</summary>
    private void ToggleOptions()
    {
        if (page is not (Page.Menu or Page.Options) || pageDelay > TimeSpan.Zero)
            return;
        notice = null;
        Show(page == Page.Menu ? Page.Options : Page.Menu);
    }

    private void PressOption(char key)
    {
        if (key == '\x1b')
            ToggleOptions();
        else if (key == ManualStrengthKey)
            options = options with { ManualStrengthBonuses = !options.ManualStrengthBonuses };
    }

    private void DrawOptions()
    {
        if (pc98Art is not null)
            canvas.Pc98Frame();
        var enabled = options.ManualStrengthBonuses;
        OptionsLine(Own("ultima2-options-title"), OptionsTitleRow);
        var row = OptionsTextRow;
        OptionsLine(string.Format(CultureInfo.CurrentCulture, Own("ultima2-manual-strength"), Own(enabled ? "on" : "off")), row++);
        foreach (var line in Own("ultima2-manual-strength-help").Split('\n'))
            OptionsLine(line.TrimEnd('\r'), row++);
        AddButton($"{ManualStrengthKey}  {Own(enabled ? "turn-off" : "turn-on")}", () => Press(ManualStrengthKey));
        AddButton(Own("back"), () => Press('\x1b'));
    }

    private void OptionsLine(string text, int row)
    {
        if (pc98Art is not null)
            canvas.Pc98Text(text, OptionsColumn, row);
        else
            canvas.TextCells(text, OptionsColumn, row, textMode: true);
    }
}
