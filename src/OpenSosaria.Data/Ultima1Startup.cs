using System.Text.Json;
using OpenSosaria.Core;
using static OpenSosaria.Data.ModuleRules;
using static OpenSosaria.Core.Ultima1OutdoorLocations;

namespace OpenSosaria.Data;

public enum Ultima1StartupStage
{
    Copyright,
    Publisher,
    Credits,
    Castle,
    Transition,
    Menu,
    ReplaceSlot,
    EmptyRoster,
    Continue,
    Creation,
    SaveError,
    LoadError,
    Overworld
}

/// <summary>The original slot number and loaded character at the overworld handoff.</summary>
public sealed record Ultima1OverworldStart(int Slot, Ultima1DosSave Character);

public sealed record Ultima1CharacterLabels(IReadOnlyList<string> Attributes, IReadOnlyList<string> Races,
    IReadOnlyList<string> Classes);

/// <summary>The DOS retail startup flow for an imported module and a player-owned roster directory.</summary>
public sealed class Ultima1Startup
{
    private const string OverworldMapKey = "rule-table/base/overworld-map";
    private const string SettlementLayoutsKey = "rule-table/base/settlement-layouts";
    private const int SlotCount = 4;
    /// <summary>DOS ticks given to the logo dissolve, which the original runs without a timer: 248.6 ticks on a
    /// 4.77 MHz IBM PC with CGA under PC DOS 3.30, rounded up to the tick where the next panel's timer starts.</summary>
    public const int LogoDissolveTicks = 249;
    private const int PublisherTicks = LogoDissolveTicks + 50;
    private const int AttractCycleTicks = PublisherTicks + 75 + 75 + 300;
    private readonly ModuleResources resources;
    private readonly string moduleDirectory;
    private readonly string rosterDirectory;
    private readonly TimeProvider clock;
    private readonly string?[] slotPaths = new string?[SlotCount];
    private readonly string?[] rosterNames = new string?[SlotCount];
    private int titleTicks;
    private bool queuedTitleKey;
    private int selectedSlot;

    private Ultima1Startup(RulesProfile profile, ModuleResources resources, string moduleDirectory,
        string rosterDirectory, TimeProvider clock)
    {
        Profile = profile;
        this.resources = resources;
        this.moduleDirectory = moduleDirectory;
        this.rosterDirectory = rosterDirectory;
        this.clock = clock;
        RosterNames = Array.AsReadOnly(rosterNames);
    }

    public RulesProfile Profile { get; }
    public Ultima1StartupStage Stage { get; private set; }

    /// <summary>Names in slot order, starting with slot 1.</summary>
    public IReadOnlyList<string?> RosterNames { get; }
    public Ultima1CharacterCreation? Creation { get; private set; }
    public Ultima1OverworldStart? Overworld { get; private set; }
    /// <summary>The folder with the characters.</summary>
    public string RosterDirectory => rosterDirectory;
    public Ultima1Session? Session { get; private set; }
    public Exception? FileError { get; private set; }
    public bool AllocationCue { get; private set; }
    public bool ShowsPublisherCaption => Stage == Ultima1StartupStage.Copyright && titleTicks >= LogoDissolveTicks + 5;

    /// <summary>Ticks spent in the current attract or transition panel.</summary>
    public int TitleTicks => Stage <= Ultima1StartupStage.Transition ? titleTicks : 0;

    /// <summary>Whether the publisher logo is still dissolving in; a key now goes straight to the transition.</summary>
    public bool DissolvingLogo => Stage == Ultima1StartupStage.Copyright && titleTicks < LogoDissolveTicks;

    public Ultima1CharacterLabels ReadCharacterLabels() => Ultima1ModuleRules.ReadCharacterLabels(resources);

    public Ultima1DosAudio? ReadDosAudio() => Ultima1DosAudio.Load(moduleDirectory);

    public bool IsSlotOccupied(int slot) => slot is >= 1 and <= SlotCount && slotPaths[slot - 1] is not null;

    /// <summary>Returns to the roster after a successful outdoor save.</summary>
    public void ReturnAfterQuit()
    {
        if (Session?.HasQuit != true)
            throw new InvalidOperationException("Save and quit the active session before returning to the roster.");

        ScanRoster();
        Session = null;
        Overworld = null;
        ShowMenu();
    }

    public static Ultima1Startup Load(string moduleDirectory, string rosterDirectory, TimeProvider? clock = null)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(moduleDirectory));
        using var stream = ModulePaths.Open(root, "module.json");
        return ReadJson(stream, "module", manifest =>
        {
            var profile = ReadProfile(manifest, out var index);
            if (profile.Id != RulesProfile.Ultima1DosRetailId)
                throw new InvalidDataException($"Profile '{profile.Id}' does not support Ultima I DOS startup.");

            return new Ultima1Startup(profile, new ModuleResources(root, index), root, Path.GetFullPath(rosterDirectory),
                clock ?? TimeProvider.System);
        });
    }

    /// <summary>Opens the play session for the selected DOS roster slot.</summary>
    public Ultima1Session StartSession()
    {
        if (Session is not null)
            return Session;

        var start = RequireOverworldStart(out var map, out _);
        var path = slotPaths[start.Slot - 1]!;
        var rules = Ultima1ModuleRules.Read(resources, moduleDirectory);
        Session = new Ultima1Session(map, start.Character, save => WriteSlot(save, path, replace: true),
            rules, clock.GetLocalNow(), index => resources.Read(SettlementLayoutsKey, table => ReadSettlement(table, index)),
            clock);
        return Session;
    }

    /// <summary>Starts a headless session from the loaded roster record with caller-supplied surface rules.</summary>
    public OverworldSession<byte, TPlayer> StartOverworld<TPlayer>(
        Func<Ultima1DosSave, TPlayer> loadPlayer, OverworldRules<byte, TPlayer> rules)
    {
        ArgumentNullException.ThrowIfNull(loadPlayer);
        ArgumentNullException.ThrowIfNull(rules);
        var start = RequireOverworldStart(out var map, out var position);
        return new OverworldSession<byte, TPlayer>(map, new(position, 0, loadPlayer(start.Character)), rules);
    }

    private Ultima1OverworldStart RequireOverworldStart(out OverworldMap<byte> map, out (int X, int Y) position)
    {
        var start = Overworld ?? throw new InvalidOperationException("Load a roster character before starting the overworld.");
        map = resources.Read(OverworldMapKey, ReadOverworldMap);
        position = (start.Character.SurfaceX, start.Character.SurfaceY);
        if (!map.TryGetTerrain(position, out _))
            throw new InvalidDataException($"Roster slot {start.Slot} has a surface position outside the overworld map.");
        return start;
    }

    internal static OverworldMap<byte> ReadOverworldMap(JsonElement table)
    {
        ValidateFields(table, "overworld map", "width", "height", "count", "tiles");
        var width = ReadPositiveInteger("width");
        var height = ReadPositiveInteger("height");
        if (ReadPositiveInteger("count") != 1)
            throw new InvalidDataException("The overworld resource must contain one grid.");

        var tiles = RequiredProperty(table, "tiles", JsonValueKind.Array);
        if ((long)width * height != tiles.GetArrayLength())
            throw new InvalidDataException("The overworld tile count must match the grid dimensions.");

        var terrain = new byte[tiles.GetArrayLength()];
        var cell = 0;
        foreach (var tile in tiles.EnumerateArray())
        {
            if (tile.ValueKind != JsonValueKind.Number || !tile.TryGetByte(out var value) || value > 15)
                throw new InvalidDataException($"Overworld tile {cell} must be an integer from 0 through 15.");
            terrain[cell++] = value;
        }

        return new OverworldMap<byte>(width, height, terrain);

        int ReadPositiveInteger(string name)
        {
            if (!RequiredProperty(table, name, JsonValueKind.Number).TryGetInt32(out var value) || value <= 0)
                throw new InvalidDataException($"Overworld property '{name}' must be a positive integer.");
            return value;
        }
    }

    internal static byte[] ReadSettlement(JsonElement table, int index)
    {
        const int cellCount = SettlementWidth * SettlementHeight;
        ValidateFields(table, "settlement layouts", "width", "height", "count", "tiles");
        if (!RequiredProperty(table, "width", JsonValueKind.Number).TryGetInt32(out var width) || width != SettlementWidth ||
            !RequiredProperty(table, "height", JsonValueKind.Number).TryGetInt32(out var height) || height != SettlementHeight ||
            !RequiredProperty(table, "count", JsonValueKind.Number).TryGetInt32(out var count) || count != SettlementCount)
            throw new InvalidDataException("Expected ten settlement layouts with 38 columns and 18 rows.");

        var tiles = RequiredProperty(table, "tiles", JsonValueKind.Array);
        if (tiles.GetArrayLength() != SettlementCount * cellCount)
            throw new InvalidDataException("The settlement tile count must match the layout dimensions.");

        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, SettlementCount);
        var result = new byte[cellCount];
        var cell = 0;
        foreach (var tile in tiles.EnumerateArray().Skip(index * cellCount).Take(cellCount))
        {
            if (tile.ValueKind != JsonValueKind.Number || !tile.TryGetByte(out var value))
                throw new InvalidDataException($"Settlement layout {index} tile {cell} must be a byte.");
            result[cell++] = value;
        }
        return result;
    }

    /// <summary>Advances the attract or transition panels in original DOS timer ticks.</summary>
    public void AdvanceTitle(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        while (ticks > 0 && Stage <= Ultima1StartupStage.Transition)
        {
            if (Stage == Ultima1StartupStage.Copyright && titleTicks == 0 && !queuedTitleKey)
                ticks %= AttractCycleTicks;

            var duration = Stage switch
            {
                Ultima1StartupStage.Copyright => PublisherTicks,
                Ultima1StartupStage.Castle => 300,
                Ultima1StartupStage.Transition => 60,
                _ => 75
            };
            var elapsed = Math.Min(ticks, duration - titleTicks);
            titleTicks += elapsed;
            ticks -= elapsed;
            if (titleTicks < duration)
                return;

            if (Stage == Ultima1StartupStage.Transition)
            {
                ScanRoster();
                ShowMenu();
            }
            else
                Stage = Stage switch
                {
                    Ultima1StartupStage.Copyright when queuedTitleKey => Ultima1StartupStage.Transition,
                    Ultima1StartupStage.Copyright => Ultima1StartupStage.Publisher,
                    Ultima1StartupStage.Publisher => Ultima1StartupStage.Credits,
                    Ultima1StartupStage.Credits => Ultima1StartupStage.Castle,
                    Ultima1StartupStage.Castle => Ultima1StartupStage.Copyright,
                    _ => throw new InvalidOperationException("The title has already ended.")
                };
            titleTicks = 0;
            queuedTitleKey = false;
        }
    }

    public void Press(ConsoleKeyInfo input)
    {
        AllocationCue = false;
        var choice = char.ToUpperInvariant(input.KeyChar);
        var slot = choice - '1';
        switch (Stage)
        {
            case Ultima1StartupStage.Copyright when !DissolvingLogo:
                queuedTitleKey = true;
                break;
            case Ultima1StartupStage.Copyright or Ultima1StartupStage.Publisher or Ultima1StartupStage.Credits or Ultima1StartupStage.Castle:
                Stage = Ultima1StartupStage.Transition;
                titleTicks = 0;
                break;
            case Ultima1StartupStage.Menu when choice == 'A':
                ScanRoster();
                var freeSlot = Array.IndexOf(slotPaths, null);
                if (freeSlot >= 0)
                    StartCreation(freeSlot);
                else
                    Stage = Ultima1StartupStage.ReplaceSlot;
                break;
            case Ultima1StartupStage.Menu when choice == 'B':
                ScanRoster();
                Stage = Array.TrueForAll(slotPaths, path => path is null)
                    ? Ultima1StartupStage.EmptyRoster : Ultima1StartupStage.Continue;
                break;
            case Ultima1StartupStage.ReplaceSlot when slot is >= 0 and < SlotCount:
                StartCreation(slot);
                break;
            case Ultima1StartupStage.EmptyRoster when input.Key == ConsoleKey.Enter:
                StartCreation(0);
                break;
            case Ultima1StartupStage.Continue when slot is >= 0 and < SlotCount && slotPaths[slot] is not null:
                selectedSlot = slot;
                LoadSelected();
                break;
            case Ultima1StartupStage.ReplaceSlot or Ultima1StartupStage.EmptyRoster or Ultima1StartupStage.Continue
                when input.Key == ConsoleKey.Escape:
            case Ultima1StartupStage.SaveError when input.Key == ConsoleKey.Enter:
                ShowMenu();
                break;
            case Ultima1StartupStage.LoadError when input.Key == ConsoleKey.Spacebar:
                LoadSelected();
                break;
            case Ultima1StartupStage.Creation:
                EditCharacter(input);
                break;
        }
    }

    private void ScanRoster()
    {
        var names = Directory.EnumerateFiles(rosterDirectory).ToLookup(Path.GetFileName, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < SlotCount; i++)
        {
            var paths = names[SlotFileName(i)].ToArray();
            if (paths.Length > 1)
                throw new InvalidDataException($"Multiple files match DOS roster slot {i + 1}.");
            slotPaths[i] = paths.SingleOrDefault();
            rosterNames[i] = null;
            if (paths.Length == 0)
                continue;

            try
            {
                using var stream = File.OpenRead(paths[0]);
                rosterNames[i] = Ultima1DosSave.ReadRosterName(stream);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Keep the slot occupied and report the file error if the player selects it.
            }
        }
    }

    private void ShowMenu()
    {
        Creation = null;
        FileError = null;
        Stage = Ultima1StartupStage.Menu;
    }

    private void StartCreation(int slot)
    {
        selectedSlot = slot;
        Creation = new Ultima1CharacterCreation();
        Stage = Ultima1StartupStage.Creation;
    }

    private void EditCharacter(ConsoleKeyInfo input)
    {
        switch (Creation!.Press(input))
        {
            case Ultima1CreationResult.UnspentPoints:
                AllocationCue = true;
                break;
            case Ultima1CreationResult.Cancel:
                ShowMenu();
                break;
            case Ultima1CreationResult.Save:
                SaveCharacter();
                break;
        }
    }

    private void LoadSelected()
    {
        try
        {
            using var stream = File.OpenRead(slotPaths[selectedSlot]!);
            Overworld = new Ultima1OverworldStart(selectedSlot + 1, Ultima1DosSave.Read(stream));
            FileError = null;
            Stage = Ultima1StartupStage.Overworld;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            FileError = exception;
            Stage = Ultima1StartupStage.LoadError;
        }
    }

    private void SaveCharacter()
    {
        var save = Ultima1DosSave.Create(Creation!, clock.GetLocalNow());
        var existing = slotPaths[selectedSlot];
        var path = existing ?? Path.Combine(rosterDirectory, SlotFileName(selectedSlot));
        try
        {
            WriteSlot(save, path, replace: existing is not null);
            slotPaths[selectedSlot] = path;
            rosterNames[selectedSlot] = save.Name;
            ShowMenu();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            FileError = exception;
            Stage = Ultima1StartupStage.SaveError;
        }
    }

    private void WriteSlot(Ultima1DosSave save, string path, bool replace)
    {
        var temporary = Path.Combine(rosterDirectory, $".{Guid.NewGuid():N}.tmp");
        var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (stream)
            {
                save.WriteTo(stream);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: replace);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    private static string SlotFileName(int index) => $"PLAYER{index + 1}.U1";
}
