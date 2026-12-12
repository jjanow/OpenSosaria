using System.Text;
using Microsoft.Xna.Framework;
using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Client.Ultima1Canvas;
using static OpenSosaria.Client.Ultima1PreviewText;

namespace OpenSosaria.Client;

internal sealed partial class Ultima1Game
{
    private const int Margin = 24;
    private const int MapWidth = 608;
    private const int MapHeight = 288;
    private const int MapTop = 122;
    private const int Sidebar = 656;
    private const int StatusTop = 420;
    private const int MessageTop = 473;
    // With the DOS pack the original's screen frame (rows 0–159, the view from row 8) surrounds the view at twice
    // its size and ends 16 pixels below it.
    internal const int DosFrameBottom = MapTop + (Ultima1DosScreenFrame.Height - DosViewTop) * 2;
    internal const int DosFramedStatusTop = DosFrameBottom + 6;
    internal const int DosFramedMessageTop = DosFramedStatusTop + MessageTop - StatusTop;
    /// <summary>The DOS pack draws the original's screen frame around its views.</summary>
    private bool DosFramed => art.Iigs is null;
    private const int SidebarWidth = Width - Sidebar - Margin;
    private const int LetterPageSize = 60;
    /// <summary>The DOS outdoor creature flicker's rolls, from the program's generator and range rule.</summary>
    private readonly Ultima1DosPresentationRandom flickerRandom = new();
    private static readonly string NameCharacters = ReadNameCharacters();
    private static readonly string[] Sexes = [Ui("Male"), Ui("Female")];

    private void Refresh()
    {
        dirty = false;
        buttons.Clear();
        pointerOnly.Clear();
        columns = 1;
        var currentPage = surface is { } play
            ? (object)(play.Session.OverlayTransfer?.Destination, play.Session.Space?.View,
                play.Session.AreaEntry?.GetType(), play.Session.IsAlive, play.PromptContext)
            : (startup.Stage, startup.Creation?.Step);
        var changedPage = !Equals(page, currentPage);
        if (changedPage)
        {
            page = currentPage;
            scroll = 0;
            focus = 0;
            commandPicker = false;
        }

        view.Clear();
        if (surface is not null)
            DrawSurface(surface, changedPage);
        else if (startup.Stage < Ultima1StartupStage.Menu)
            DrawAttract();
        else if (startup.Creation is { } creation && startup.Stage == Ultima1StartupStage.Creation)
            DrawCreation(creation);
        else
            DrawRoster();
        focus = Math.Clamp(focus, 0, Math.Max(0, buttons.Count - 1));
        view.Commit();
    }

    private void DrawAttract()
    {
        if (IigsAttract)
        {
            DrawIigsAttract();
            return;
        }
        var (title, detail) = startup.Stage switch
        {
            Ultima1StartupStage.Copyright => (Ui("Publisher"), startup.ShowsPublisherCaption ? Ui("Presents") : ""),
            Ultima1StartupStage.Publisher => (Ui("Publisher"), Ui("FirstAdventure")),
            Ultima1StartupStage.Credits => (Ui("Publisher"), Ui("Subtitle")),
            Ultima1StartupStage.Castle => (Ui("GameTitle"), Ui("Subtitle")),
            _ => (Ui("GameTitle"), Ui("Credits"))
        };
        var hasCastle = startup.Stage == Ultima1StartupStage.Castle || DosTitle is not null ||
            (art.Iigs is not null && startup.Stage < Ultima1StartupStage.Transition);
        var artX = Width - Margin - 640;
        var titleY = hasCastle ? 260 : 266;
        view.Text(title, hasCastle ? Margin : 266, titleY, title: true);
        view.Text(detail, hasCastle ? Margin : 266, titleY + 36, Brass);
        if (startup.Stage == Ultima1StartupStage.Transition)
            view.Text(Ui("DosConversion"), hasCastle ? Margin : 266, titleY + 64, Muted);
        if (hasCastle)
        {
            view.Frame(new(artX - 1, 116, 642, 402), Panel);
            if (DosTitle is { } dosTitle)
                DrawDosTitle(dosTitle, new(artX, 117, 640, 400));
            else
                view.AttractArt(startup.Stage, new(artX, 117, 640, 400));
        }
        if (startup.Stage != Ultima1StartupStage.Transition)
            Add(new(hasCastle ? Margin : 266, titleY + 76, 216, 42), Ui("Continue"), () => Send('\r'),
                pad ? controls.PadLabel(StartupAction.Confirm) : Ui("Enter"));
    }

    private void DrawRoster()
    {
        var title = startup.Stage switch
        {
            Ultima1StartupStage.ReplaceSlot => Ui("ReplaceCharacter"),
            Ultima1StartupStage.Continue or Ultima1StartupStage.EmptyRoster => Ui("Continue"),
            Ultima1StartupStage.SaveError => Ui("SaveError"),
            Ultima1StartupStage.LoadError => Ui("LoadError"),
            _ => Ui("CharacterMenu")
        };
        Header(title);
        if (startup.Stage is Ultima1StartupStage.SaveError or Ultima1StartupStage.LoadError)
        {
            DrawText(startup.FileError?.Message ?? "", Margin, 158, Width - Margin * 2);
            if (startup.Stage == Ultima1StartupStage.SaveError)
                AddChoice(new('\r', Ui("ReturnToMenu")), new(Margin, 222, 260, 42));
            else
                AddChoice(new(' ', Ui("Retry")), new(Margin, 222, 260, 42));
            return;
        }
        if (startup.Stage == Ultima1StartupStage.Menu)
        {
            AddChoice(new('a', Ui("CreateCharacter")), new(Margin, 144, 320, 46));
            AddChoice(new('b', Ui("ContinueCharacter")), new(Margin, 200, 320, 46));
            return;
        }
        if (startup.Stage == Ultima1StartupStage.EmptyRoster)
        {
            view.Text(Ui("EmptyRoster"), Margin, 155, Muted);
            AddChoice(new('\r', Ui("CreateCharacter")), new(Margin, 178, 320, 44));
            AddChoice(new('\x1b', Ui("ReturnToMenu")), new(Margin, 232, 320, 44));
            return;
        }
        for (var index = 0; index < startup.RosterNames.Count; index++)
        {
            var slot = index + 1;
            var occupied = startup.IsSlotOccupied(slot);
            var box = new Rectangle(Margin, 142 + index * 52, 356, 44);
            var label = startup.RosterNames[index] ?? (occupied ? Ui("UnreadableSlot") : Ui("EmptySlot"));
            if (occupied)
                AddChoice(new((char)('0' + slot), label), box);
            else
                view.Button(box, label, false, false, slot.ToString());
        }
        AddChoice(new('\x1b', Ui("ReturnToMenu")), new(Margin, 362, 356, 44));
    }

    private void DrawCreation(Ultima1CharacterCreation creation)
    {
        Header(creation.Step switch
        {
            Ultima1CreationStep.Attributes => Ui("AllocateAttributes"),
            Ultima1CreationStep.Race => Ui("ChooseRace"),
            Ultima1CreationStep.Sex => Ui("ChooseSex"),
            Ultima1CreationStep.Class => Ui("ChooseClass"),
            Ultima1CreationStep.Name => Ui("EnterName"),
            _ => Ui("ReviewCharacter")
        });

        switch (creation.Step)
        {
            case Ultima1CreationStep.Attributes:
                DrawAllocation(creation);
                break;
            case Ultima1CreationStep.Race:
                DrawCreationChoices(labels.Races);
                break;
            case Ultima1CreationStep.Sex:
                DrawCreationChoices(Sexes);
                break;
            case Ultima1CreationStep.Class:
                DrawCreationChoices(labels.Classes);
                break;
            case Ultima1CreationStep.Name:
                DrawName(creation.Name);
                break;
            case Ultima1CreationStep.Confirm:
                view.Text(creation.Name, Margin, 160, Brass, title: true);
                view.Text($"{labels.Races[creation.RaceIndex]}  ·  {Sexes[creation.SexIndex]}  ·  {labels.Classes[creation.ClassIndex]}",
                    Margin, 192);
                DrawAttributes(creation, 224, allocate: false);
                AddChoice(new('y', Ui("SaveCharacter")), new(Margin, 500, 236, 44));
                AddChoice(new('n', Ui("StartOver")), new(Margin + 248, 500, 236, 44));
                break;
        }
    }

    private void DrawAllocation(Ultima1CharacterCreation creation)
    {
        view.Text(Ui("PointsRemaining", creation.PointsRemaining), Margin, 150, Brass);
        view.Text(pad ? Ui("PadAllocationHelp") :
            Ui("KeyAllocationHelp"), Margin, 177, Muted);
        DrawAttributes(creation, 198, allocate: true);
        Add(new(Margin, 474, 225, 42), Ui("Continue"), () => Send(' '), pad ? "A" : Ui("SpaceKey"));
        Add(new(Margin + 237, 474, 200, 42), Ui("Cancel"), () => Send('\x1b'), pad ? "B" : Ui("EscapeKey"));
        if (showAllocationCue)
            view.Text(Ui("SpendPoints"), Margin, 549, Brass);
    }

    private void DrawAttributes(Ultima1CharacterCreation creation, int top, bool allocate)
    {
        for (var row = 0; row < creation.Attributes.Count; row++)
        {
            var y = top + row * 43;
            var selected = allocate && row == (int)creation.SelectedAttribute;
            view.Frame(new(Margin, y, 436, 38), selected ? new SkiaSharp.SKColor(74, 66, 43) : Panel);
            view.Text(labels.Attributes[row], Margin + 14, y + 24, selected ? Brass : Ink);
            view.Text(creation.Attributes[row].ToString(), Margin + 270, y + 24);
            if (!allocate)
                continue;
            var index = row;
            Add(new(Margin + 316, y + 3, 50, 32), "−", () => Adjust(index, OverworldAction.West), pointer: true);
            Add(new(Margin + 373, y + 3, 50, 32), "+", () => Adjust(index, OverworldAction.East), pointer: true);
            pointerOnly.Add(new(new(Margin, y, 308, 38), () => SelectAttribute(index)));
        }
    }

    private void SelectAttribute(int index)
    {
        while ((int)startup.Creation!.SelectedAttribute != index)
            SendAllocation(OverworldAction.South);
    }

    private void Adjust(int index, OverworldAction direction)
    {
        SelectAttribute(index);
        SendAllocation(direction);
    }

    private void DrawCreationChoices(IReadOnlyList<string> values)
    {
        for (var i = 0; i < values.Count; i++)
            AddChoice(new((char)('a' + i), values[i]), new(Margin, 144 + i * 52, 280, 44));
    }

    private void DrawName(string name)
    {
        view.Frame(new(Margin, 140, 420, 53), Panel);
        view.Text(name + "▏", Margin + 12, 174, Brass);
        view.Text(pad ? Ui("PadNameHelp") : Ui("NameHelp"),
            Margin, 221, Muted);

        columns = 12;
        var start = alphabetPage * LetterPageSize;
        var end = Math.Min(start + LetterPageSize, NameCharacters.Length);
        for (var i = start; i < end; i++)
        {
            var letter = NameCharacters[i];
            var cell = i - start;
            Add(new(Margin + cell % columns * 54, 242 + cell / columns * 44, 48, 38),
                letter.ToString(), () => Send(letter));
        }
        Add(new(Margin, 474, 100, 42), Ui("SpaceKey"), () => Send(' '));
        Add(new(Margin + 108, 474, 100, 42), Ui("Erase"), () => Send('\b'));
        Add(new(Margin + 216, 474, 150, 42), Ui("MoreKeys"), () =>
        {
            alphabetPage = end == NameCharacters.Length ? 0 : alphabetPage + 1;
            focus = 0;
            dirty = true;
        });
        Add(new(Margin + 374, 474, 150, 42), Ui("Continue"), () => Send('\r'));
    }

    private void DrawSurface(Ultima1SurfaceClient play, bool changedPage)
    {
        var session = play.Session;
        if (session.Space is { } space)
        {
            DrawSpace(play, space, changedPage);
            return;
        }
        if (session.Mondain is { } mondain)
        {
            DrawMondain(play, mondain, changedPage);
            return;
        }
        var title = session.AreaEntry?.Landmark.Name ?? Ui("Overworld");
        Header(title, session.Character.Name);
        if (play.IsHandoff)
        {
            var destination = session.OverlayTransfer?.Destination;
            view.Text(destination is { } overlay ? Ui("Destination", overlay) : title, Margin, 172, Brass);
            view.Text(Ui("Handoff"), Margin, 202, Muted);
            Add(new(Margin, 228, 214, 42), Ui("ClosePreview"), Exit);
            return;
        }

        if (play.ZtatsPage is not null)
        {
            var choices = play.Choices();
            var ztats = new Rectangle(Margin, MapTop, MapWidth, 506);
            DrawMessages(play.PromptLines(), ztats, changedPage, fromTop: true);
            DrawOptions(choices);
            return;
        }

        var mapBox = new Rectangle(Margin, MapTop, MapWidth, MapHeight);
        dosDungeonSeen = [];
        if (session.IsAlive && session.AreaEntry is Ultima1DungeonEntry dungeon)
        {
            if (!DrawIigsDungeon(dungeon, session.Turns, mapBox))
                DrawDungeon(dungeon, session, mapBox);
        }
        else
            DrawSurfaceMap(play, session, mapBox);

        // The DOS frame reaches 16 pixels below the view, so the panels under it sit lower with that pack.
        var framed = DosFramed;
        DrawStatus(session.Character.HitPoints, session.Food, session.Experience, session.Coin,
            flightLabels: play.ShowsFlightStatusLabels, top: framed ? DosFramedStatusTop : StatusTop);
        var messageBox = new Rectangle(Margin, framed ? DosFramedMessageTop : MessageTop, MapWidth, 153);
        if (session.Resurrection is { } resurrection)
        {
            var notices = new[] { resurrection.DeathNotice, resurrection.ResurrectionNotice }.OfType<string>();
            // The DOS and Vitesse flight windows scroll the notices in below the event that caused the death.
            if (framed || play.ShowsFlightDeathLog)
                DrawMessages([.. play.Messages, .. notices], messageBox, changedPage, fromTop: false);
            else
                DrawMessages(notices, messageBox, changedPage, fromTop: true);
        }
        else
            DrawPlayMessages(play, messageBox, changedPage);

        DrawOptions(play.Choices());
        if (play.UsesDirections)
            DrawDirectionButtons();
    }

    private void DrawPlayMessages(Ultima1SurfaceClient play, Rectangle box, bool changedPage) =>
        DrawMessages(play.Prompt is null ? play.Messages.Concat(dosDungeonSeen) : play.PromptLines(), box, changedPage,
            fromTop: play.Prompt is not null);

    private void DrawSurfaceMap(Ultima1SurfaceClient play, Ultima1Session session, Rectangle mapBox)
    {
        var settlement = session.IsAlive ? session.CaptureSettlementViewport() : null;
        var map = settlement ?? session.CaptureViewport();
        var size = MapWidth / map.Width;
        if (DosFramed)
        {
            var (screen, scale) = DosScreen(mapBox);
            view.DosScreenFrame(screen, scale);
        }
        else
            view.Frame(Outside(mapBox), Panel);
        if (!DrawIigsMap(session, settlement is not null, map, mapBox, size) && !DrawDosDeath(session, mapBox))
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            if (!map.TryGetTerrain((x, y), out var frame))
                continue;
            if (settlement is null)
                frame = Ultima1DosSurfaceAnimation.Frame(frame, play.AnimationPolls,
                    Ultima1DosSurfaceAnimation.Flickers(frame) && flickerRandom.CreatureFlicker());
            view.Tile(frame, new(mapBox.X + x * size, mapBox.Y + y * size, size, size), settlement is not null,
                Ultima1DosSurfaceAnimation.WaterShift(play.WaterScrolls));
        }

        if (play.UsesDirections)
        {
            var center = settlement is null ? (X: map.Width / 2, Y: map.Height / 2) : session.CurrentSettlement!.Position;
            AddMapDirections(mapBox, center, size, map.Width, map.Height);
        }

    }

    /// <summary>
    /// The four status counters. With <paramref name="flightLabels"/> the hits and food rows keep the shield and
    /// fuel labels printed at launch, as after a death in flight (neither death routine redraws the labels).
    /// </summary>
    private void DrawStatus(ushort hits, ushort food, ushort experience, ushort coin, bool flightLabels = false,
        int top = StatusTop) =>
        DrawCounters([
            (flightLabels ? Ui("Shields") : Ui("Hits"), hits, true), (flightLabels ? Ui("Fuel") : Ui("Food"), food, true),
            (Ui("Experience"), experience, false), (Ui("Coin"), coin, false)
        ], top, 42);

    private void DrawCounters((string Label, ushort Value, bool LowWarning)[] counters, int top, int height)
    {
        var dos = art.Iigs is null;
        var width = MapWidth / counters.Length;
        for (var i = 0; i < counters.Length; i++)
        {
            var bounds = new Rectangle(Margin + i * width, top, width, height);
            view.Frame(bounds, Panel);
            var baseline = bounds.Y + height / 2 + 5;
            view.Text(counters[i].Label, bounds.X + 10, baseline, Muted);
            var number = unchecked((short)counters[i].Value).ToString();
            view.Text(number, bounds.Right - 10 - view.Measure(number), baseline,
                dos ? Ultima1Canvas.Ega(DosCounterColor(counters[i].Value, counters[i].LowWarning)) : Brass);
        }
    }

    // The DOS programs draw hits and food below 100 in the low colour and every other counter in the normal one.
    internal static int DosCounterColor(ushort value, bool lowWarning) =>
        lowWarning ? Ultima1DosStatus.HitsOrFoodColor(unchecked((short)value)) : Ultima1DosStatus.NormalColor;

    private void DrawOptions(IReadOnlyList<Ultima1Choice> choices)
    {
        if (choices.Count == 0)
            return;
        var main = surface!.IsCommand;
        var directions = surface.Aiming;
        view.Text(main ? Ui("Commands") : Ui("Choose"), Sidebar, 145, Brass);
        var wide = !main && choices.Count <= 8 && choices.Any(choice => view.Measure(choice.Label) > 92);
        columns = wide ? 1 : 2;
        var width = SidebarWidth / columns;
        var y = directions ? 243 : 157;
        for (var i = 0; i < choices.Count; i++)
            AddChoice(choices[i], new(Sidebar + i % columns * width, y + i / columns * 34, width - 5, 30),
                showFocus: !main || commandPicker);
        if (main)
        {
            view.Text(pad ? Ui("PadCommandHelp") :
                surface.Session.Space is not null ? Ui("SpaceKeyboardHelp") : Ui("KeyboardCommandHelp"),
                Sidebar, 548, Muted);
        }
    }

    private void DrawDirectionButtons()
    {
        var play = surface!;
        if (play.IsCommand)
        {
            var hint = play.Session.Space is not null ? "PadSpaceHelp" :
                play.Session.Mondain is not null ? "PadChamberHelp" :
                play.Session.AreaEntry is Ultima1DungeonEntry ? "PadDungeonHelp" : "PadMoveHelp";
            view.Text(pad ? Ui(hint) : Ui("Move"), Sidebar, 576, Muted);
        }
        var y = play.IsCommand ? 585 : 157;
        for (var i = 0; i < Directions.Length; i++)
        {
            var direction = Directions[i];
            var width = SidebarWidth / 2;
            Add(new(Sidebar + i % 2 * width, y + i / 2 * 32, width - 5, 28),
                Ui(play.DirectionLabel(direction)), () => Move(direction), pointer: true);
        }
    }

    private void AddMapDirections(Rectangle box, (int X, int Y) center, int size, int width, int height)
    {
        foreach (var direction in Directions)
        {
            var (dx, dy) = direction switch
            {
                OverworldAction.North => (0, -1), OverworldAction.South => (0, 1),
                OverworldAction.West => (-1, 0), _ => (1, 0)
            };
            if (center.X + dx >= 0 && center.X + dx < width && center.Y + dy >= 0 && center.Y + dy < height)
                pointerOnly.Add(new(new(box.X + (center.X + dx) * size, box.Y + (center.Y + dy) * size, size, size),
                    () => Move(direction)));
        }
    }

    private void DrawMessages(IEnumerable<string> messages, Rectangle box, bool initial, bool fromTop)
    {
        view.Frame(box, Panel);
        var lines = view.Wrap(messages, box.Width - 24).ToArray();
        var capacity = (box.Height - 30) / 19;
        scrollLimit = Math.Max(0, lines.Length - capacity);
        scroll = initial && fromTop ? scrollLimit : Math.Min(scroll, scrollLimit);
        var first = scrollLimit - scroll;
        for (var line = 0; line < capacity && first + line < lines.Length; line++)
            view.Text(lines[first + line], box.X + 12, box.Y + 22 + line * 19);
        WriteMessagePanel(lines.Skip(first).Take(capacity));
        if (scrollLimit > 0)
        {
            Add(new(box.Right - 134, box.Bottom - 28, 60, 24), Ui("Older"), () => Scroll(1), pointer: true);
            Add(new(box.Right - 67, box.Bottom - 28, 60, 24), Ui("Newer"), () => Scroll(-1), pointer: true);
        }
    }

    // Screen checks compare the message window by content: with OPENSOSARIA_MESSAGE_PANEL set to a file path, the
    // lines the panel shows are written there (one per line) whenever they change.
    private static readonly string? MessagePanelFile = Environment.GetEnvironmentVariable("OPENSOSARIA_MESSAGE_PANEL");
    private string? writtenPanel;

    private void WriteMessagePanel(IEnumerable<string> shown)
    {
        if (MessagePanelFile is null)
            return;
        var text = string.Join("\n", shown) + "\n";
        if (text == writtenPanel)
            return;
        writtenPanel = text;
        File.WriteAllText(MessagePanelFile, text);
    }

    private void DrawText(string text, int x, int y, int width)
    {
        foreach (var line in view.Wrap([text], width))
        {
            view.Text(line, x, y, Muted);
            y += 22;
        }
    }

    private void Header(string heading, string? name = null)
    {
        view.Text(name ?? Ui("GameTitle"), Margin, 43, Brass);
        view.Text(heading, Margin, 92, title: true);
        if (pad && surface?.IsCommand != true && startup.Creation?.Step is not
            (Ultima1CreationStep.Name or Ultima1CreationStep.Attributes))
            view.Text(Ui(surface?.UsesDirections == true ? "PadDirectionHelp" : "PadChoiceHelp"), Sidebar, 92, Muted);
    }

    private void AddChoice(Ultima1Choice choice, Rectangle bounds, bool showFocus = true) =>
        Add(bounds, choice.Label, () => Send(choice.Key),
            choice.Label == choice.Key.ToString() || pad && !char.IsAsciiDigit(choice.Key) ? null : KeyLabel(choice.Key),
            showFocus: showFocus);

    private void Add(Rectangle bounds, string label, Action activate, string? shortcut = null,
        bool pointer = false, bool showFocus = true)
    {
        view.Button(bounds, label, !pointer && showFocus && focus == buttons.Count, true, shortcut);
        (pointer ? pointerOnly : buttons).Add(new(bounds, activate));
    }

    private static string? KeyLabel(char key) => key switch
    {
        '\r' => Ui("Enter"), '\x1b' => Ui("EscapeKey"), '\b' => Ui("BackspaceKey"), ' ' => Ui("SpaceKey"),
        _ => char.ToUpperInvariant(key).ToString()
    };

    private static string ReadNameCharacters()
    {
        var codePage = CodePagesEncodingProvider.Instance.GetEncoding(437)!;
        return "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789" +
            codePage.GetString(Enumerable.Range(33, 94).Concat(Enumerable.Range(128, 128))
                .Select(value => (byte)value).ToArray()).Where(character => !char.IsLetterOrDigit(character) || character > 127)
                .Aggregate(new StringBuilder(), (text, character) => text.Append(character));
    }
}
