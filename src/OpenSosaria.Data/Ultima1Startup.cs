using OpenSosaria.Core;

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

/// <summary>The DOS retail startup flow for an imported module and a player-owned roster directory.</summary>
public sealed class Ultima1Startup
{
    private const int SlotCount = 4;
    private const int AttractCycleTicks = 50 + 75 + 75 + 300;
    private readonly string rosterDirectory;
    private readonly TimeProvider clock;
    private readonly string?[] slotPaths = new string?[SlotCount];
    private readonly string?[] rosterNames = new string?[SlotCount];
    private int titleTicks;
    private bool queuedTitleKey;
    private int selectedSlot;

    private Ultima1Startup(RulesProfile profile, string rosterDirectory, TimeProvider clock)
    {
        Profile = profile;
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
    public Exception? FileError { get; private set; }
    public bool AllocationCue { get; private set; }

    public static Ultima1Startup Load(string moduleDirectory, string rosterDirectory, TimeProvider? clock = null)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(moduleDirectory));
        using var manifest = ModulePaths.Open(root, "module.json");
        var profile = ModuleRules.Read(manifest);
        if (profile.Id != RulesProfile.Ultima1DosRetailId)
            throw new InvalidDataException($"Profile '{profile.Id}' does not support Ultima I DOS startup.");

        return new Ultima1Startup(profile, Path.GetFullPath(rosterDirectory), clock ?? TimeProvider.System);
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
                Ultima1StartupStage.Copyright => 50,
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
            case Ultima1StartupStage.Copyright:
                queuedTitleKey = true;
                break;
            case Ultima1StartupStage.Publisher or Ultima1StartupStage.Credits or Ultima1StartupStage.Castle:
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
