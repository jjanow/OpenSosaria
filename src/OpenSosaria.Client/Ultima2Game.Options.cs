using System.Globalization;
using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>The options page of the Ultima II menu. The choices hold for the session and start as the settings say.</summary>
internal sealed partial class Ultima2Game
{
    private const char ManualStrengthKey = '1', AutomapKey = '2', FirstSharedKey = '3';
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
        else if (key == AutomapKey)
            SwitchAutomap();
        else if (key >= FirstSharedKey && key - FirstSharedKey < SharedOption.All.Count)
            SharedOption.All[key - FirstSharedKey].Next();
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
        row++;
        OptionsLine(string.Format(CultureInfo.CurrentCulture, Own("ultima2-automap"), Own(Automap is null ? "off" : "on")), row++);
        foreach (var line in Own("ultima2-automap-help").Split('\n'))
            OptionsLine(line.TrimEnd('\r'), row++);
        row++;
        foreach (var option in SharedOption.All)
            OptionsLine(option.Label.ToUpperInvariant(), row++);
        AddButton($"{ManualStrengthKey}  {Own("ultima2-manual-strength-button")}", () => Press(ManualStrengthKey));
        AddButton($"{AutomapKey}  {Launcher.Own("option-automap")}", () => Press(AutomapKey));
        for (var index = 0; index < SharedOption.All.Count; index++)
        {
            var key = (char)(FirstSharedKey + index);
            AddButton($"{key}  {SharedOption.All[index].Name}", () => Press(key));
        }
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
