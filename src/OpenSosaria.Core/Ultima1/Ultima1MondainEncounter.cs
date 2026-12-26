using System.Globalization;
using static OpenSosaria.Core.Ultima1MondainText;

namespace OpenSosaria.Core;

/// <summary>
/// The chamber events at which the DOS program sounds the speaker (docs/re/ultima1/dos-speaker.md), plus
/// <see cref="Ultima1ChamberSound.AimedAtMondain"/>: a weapon attack aimed along Mondain's row or column, at which
/// the Vitesse program plays a sample (docs/re/ultima1/iigs-audio.md).
/// </summary>
public enum Ultima1ChamberSound { Refusal, Step, Blocked, Hurt, Swing, MondainHit, MondainAttacks, Magic, Fizzle, AimedAtMondain }

public enum Ultima1MondainStage { Arrival, Chamber, Victory, EndingImage, Complete, Defeat, Returned }

public enum Ultima1MondainCommand
{
    Pass, Attack, Cast, Get, Inform, ToggleSound, Ready, Ztats, Board, Drop, Enter, Fire, HyperJump, Klimb,
    Open, Quit, Steal, Transact, Unlock, View, Exit, Unrecognized
}

/// <summary>The time-machine arrival, chamber commands, and ending for an imported Ultima I character.</summary>
public sealed partial class Ultima1MondainEncounter
{
    private const byte Empty = 0;
    private const byte TimeMachine = 1;
    private const byte WizardFrame = 2;
    private const byte FallenFrame = 4;
    private const byte Barrier = 5;
    private const byte Gem = 6;
    private const byte BatFrame = 11;
    private const byte Lightning = 14;
    public const byte PlayerFrame = 20;
    private const int IdlePollLimit = 1500;
    private const int VictoryNoticeTicks = 10;
    private const int VictoryPollLimit = 9998;
    private const int EndingImageTicks = 75;
    private const int DefeatTicks = 50;
    private static readonly (int X, int Y) GemPosition = (14, 4);

    private readonly Ultima1MondainRules rules;
    private readonly Ultima1InventoryRules inventory;
    private readonly Ultima1TextCatalogue text;
    private readonly Action<Ultima1DosSave> returnAfterDefeat;
    private readonly Ultima1Random random;
    private readonly byte[] chamber;
    private readonly byte[] graphicsLengthBytes;
    private readonly List<string> messages = [];
    private readonly List<Ultima1ChamberSound> sounds = [];
    private Queue<Ultima1ZtatsPage>? ztatsPages;
    private int idlePolls;
    private int sceneTicks;
    private int arrivalPanel;
    private int gemFrame;
    private int gemStep;
    private int mondainFrameOffset;
    private int mondainForm = WizardFrame;
    private int mondainBehavior = WizardBehavior;
    private int awakeFlag;
    private byte outsideMapPadding;
    private (int X, int Y) fieldPosition;
    private int fieldPhase = -1;
    private int fieldFrame = -1;
    private bool victory;
    private Ultima1MondainCommand? directionCommand;

    internal Ultima1MondainEncounter(Ultima1DosSave character, Ultima1MondainRules rules,
        Ultima1InventoryRules inventory, Ultima1TextCatalogue text, DateTimeOffset localTime,
        Action<Ultima1DosSave> returnAfterDefeat)
    {
        this.rules = rules;
        this.inventory = inventory;
        this.text = text;
        this.returnAfterDefeat = returnAfterDefeat;
        chamber = (byte[])rules.Chamber.Clone();
        graphicsLengthBytes = (byte[])rules.GraphicsLengthBytes.Clone();
        Character = character.WithMondainStatus();
        random = new(unchecked((ushort)(character.Seed + Ultima1DosSave.ClockSeed(localTime))));
        Position = rules.Arrival;
        MondainPosition = rules.MondainStart;
        MondainHitPoints = rules.MondainHitPoints;
        Messages = messages.AsReadOnly();
    }

    public const int Width = Ultima1MondainRules.Width;
    public const int Height = Ultima1MondainRules.Height;
    public const string EndingImageResource = "image/dos/nif-bin";

    public Ultima1DosSave Character { get; private set; }
    public Ultima1MondainStage Stage { get; private set; }
    public (int X, int Y) Position { get; private set; }
    public (int X, int Y) MondainPosition { get; private set; }
    public int MondainHitPoints { get; private set; }
    public int MondainFrame => mondainForm + mondainFrameOffset;
    public bool MondainAwake => awakeFlag != 0;
    public bool GemDestroyed { get; private set; }
    public bool HasWon => Stage is Ultima1MondainStage.Victory or Ultima1MondainStage.EndingImage or Ultima1MondainStage.Complete;
    public int Turns { get; private set; }
    public bool PlayRejectionSound { get; private set; }
    public bool PlayKillSound { get; private set; }
    /// <summary>The DOS program's speaker cues for the last command, in order; empty while sound is off.</summary>
    public IReadOnlyList<Ultima1ChamberSound> Sounds => sounds;
    public IReadOnlyList<string> Messages { get; }
    public bool NeedsDirection => directionCommand is not null;
    public string? ReadyCategoryPrompt { get; private set; }
    public Ultima1ReadyMenu? ReadyMenu { get; private set; }
    public Ultima1ZtatsPage? ZtatsPage => ztatsPages?.Peek();
    public bool ShowArrivalGems => Stage == Ultima1MondainStage.Arrival && arrivalPanel == 0;
    public string? ContinuePrompt => Stage == Ultima1MondainStage.Arrival ? Read(Continue) : null;
    public IReadOnlyList<Ultima1MondainLine> SceneLines => Stage switch
    {
        Ultima1MondainStage.Arrival => rules.ArrivalPanels[arrivalPanel],
        Ultima1MondainStage.Victory => [new(11, 8, Read(Victorious))],
        Ultima1MondainStage.Complete => [new(4, 24, Read(Restart))],
        Ultima1MondainStage.Defeat => rules.DefeatPanel,
        _ => []
    };

    /// <summary>Advances a narrative panel or an open inventory page.</summary>
    public void Acknowledge()
    {
        if (Stage == Ultima1MondainStage.Arrival)
        {
            if (++arrivalPanel == rules.ArrivalPanels.Count)
                Stage = Ultima1MondainStage.Chamber;
        }
        else if (ztatsPages is { } pages)
        {
            pages.Dequeue();
            if (pages.Count == 0)
            {
                ztatsPages = null;
                Redraw();
                FinishTurn();
            }
        }
    }

    /// <summary>Applies a key at the timed victory notice once its introductory delay has passed.</summary>
    public void SkipVictoryNotice()
    {
        if (Stage == Ultima1MondainStage.Victory && sceneTicks == VictoryNoticeTicks)
            ShowEndingImage();
    }

    public void AdvanceScene(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        switch (Stage)
        {
            case Ultima1MondainStage.Victory:
                sceneTicks += Math.Min(ticks, VictoryNoticeTicks - sceneTicks);
                break;
            case Ultima1MondainStage.EndingImage:
                sceneTicks += Math.Min(ticks, EndingImageTicks - sceneTicks);
                if (sceneTicks == EndingImageTicks)
                    Stage = Ultima1MondainStage.Complete;
                break;
            case Ultima1MondainStage.Defeat:
                sceneTicks += Math.Min(ticks, DefeatTicks - sceneTicks);
                if (sceneTicks == DefeatTicks)
                {
                    returnAfterDefeat(Character);
                    Stage = Ultima1MondainStage.Returned;
                }
                break;
        }
    }

    /// <summary>Whether a scene runs that no key ends: the notice of the victory, the ending's picture or the defeat.</summary>
    public bool SceneRuns => Stage switch
    {
        Ultima1MondainStage.Victory => sceneTicks < VictoryNoticeTicks,
        Ultima1MondainStage.EndingImage or Ultima1MondainStage.Defeat => true,
        _ => false
    };

    /// <summary>Advances the input loop by one poll, including animation where it runs in DOS.</summary>
    public void Poll()
    {
        if (Stage == Ultima1MondainStage.Victory && sceneTicks == VictoryNoticeTicks)
        {
            if (++idlePolls == VictoryPollLimit)
                ShowEndingImage();
            return;
        }

        if (Stage != Ultima1MondainStage.Chamber || ReadyMenu is not null || ztatsPages is not null)
            return;
        if (ReadyCategoryPrompt is not null)
        {
            if (++idlePolls == IdlePollLimit)
                ChooseReadyCategory(null);
            return;
        }

        Animate();
        if (!NeedsDirection && ++idlePolls == IdlePollLimit)
        {
            ResetCommand();
            Say(Pass);
            FinishTurn();
        }
    }

    /// <summary>Returns a logical map cell. Mondain and frame animation are separate from this grid.</summary>
    public bool TryGetTile((int X, int Y) cell, out byte tile)
    {
        var inside = Inside(cell);
        tile = inside ? chamber[Index(cell)] : Empty;
        return inside;
    }

    public bool TryGetFrame((int X, int Y) cell, out int frame)
    {
        var inside = TryGetTile(cell, out var tile);
        frame = tile;
        if (inside)
        {
            if (cell == GemPosition && gemFrame != 0)
                frame = Gem + gemFrame - 1;
            if (cell == fieldPosition && fieldFrame >= 0)
                frame = fieldFrame;
            if (cell == MondainPosition)
                frame = MondainFrame;
        }
        return inside;
    }

    public void TakeAction(OverworldAction action)
    {
        if (action == OverworldAction.Wait)
        {
            TakeAction(Ultima1MondainCommand.Pass);
            return;
        }
        var step = DirectionStep(action);
        BeginCommand();
        var next = (Position.X + step.X, Position.Y + step.Y);
        if (Inside(next) && next != MondainPosition && Tile(next) == Empty)
        {
            messages.Add(DirectionName(action));
            MovePlayer(next);
            Sound(Ultima1ChamberSound.Step);
        }
        else if (Inside(next) && next != MondainPosition && Tile(next) == TimeMachine)
        {
            Say(Blocked);
            PlayRejectionSound = Character.SoundEnabled;
            Sound(Ultima1ChamberSound.Blocked);
        }
        else
        {
            var damage = Math.Max(1, (short)Character.HitPoints / 10);
            Sound(Ultima1ChamberSound.Blocked);
            HurtPlayer(damage, Burned);
            PlayRejectionSound = Character.SoundEnabled;
        }

        if (gemFrame == 0 && NearGem())
        {
            gemFrame = 1;
            awakeFlag = 1;
        }
        FinishTurn();
    }

    public void TakeAction(Ultima1MondainCommand command)
    {
        if (!Enum.IsDefined(command))
            throw new ArgumentOutOfRangeException(nameof(command));

        BeginCommand();
        switch (command)
        {
            case Ultima1MondainCommand.Pass:
                Say(Pass);
                break;
            case Ultima1MondainCommand.Attack:
                if (StartAttack())
                {
                    directionCommand = command;
                    return;
                }
                break;
            case Ultima1MondainCommand.Cast:
                if (StartCast())
                {
                    directionCommand = command;
                    return;
                }
                break;
            case Ultima1MondainCommand.Get:
                GetGem();
                break;
            case Ultima1MondainCommand.Inform:
                Say(Inform);
                messages.AddRange(GemDestroyed ? rules.GemGone : rules.GemIntact);
                break;
            case Ultima1MondainCommand.ToggleSound:
                Character = Character.WithSoundEnabled(!Character.SoundEnabled);
                messages.Add(Read(Noise) + Read(Character.SoundEnabled ? SoundOn : SoundOff));
                break;
            case Ultima1MondainCommand.Ready:
                ReadyCategoryPrompt = inventory.CategoryPrompt;
                return;
            case Ultima1MondainCommand.Ztats:
                ztatsPages = inventory.Ztats(Character, Character.Coin, Character.Experience, Character.TransportIndex);
                return;
            default:
                Refuse(command);
                break;
        }
        FinishTurn();
    }

    public void ChooseReadyCategory(Ultima1EquipmentKind? kind)
    {
        if (ReadyCategoryPrompt is null)
            throw new InvalidOperationException("The chamber Ready category prompt is closed.");

        ReadyCategoryPrompt = null;
        if (kind is { } selected)
        {
            ReadyMenu = inventory.ReadyMenu(Character, selected);
            return;
        }
        messages.Add(inventory.NoSelection);
        FinishTurn();
    }

    public void ChooseReadyItem(int? index)
    {
        var menu = ReadyMenu ?? throw new InvalidOperationException("The chamber Ready item prompt is closed.");
        (Character, var message) = inventory.ReadyItem(Character, menu.Kind, index);
        messages.Add(message);
        ReadyMenu = null;
        Redraw();
        FinishTurn();
    }

    private void BeginCommand()
    {
        if (Stage != Ultima1MondainStage.Chamber || NeedsDirection || ReadyCategoryPrompt is not null ||
            ReadyMenu is not null || ztatsPages is not null)
            throw new InvalidOperationException("The chamber command prompt is closed.");

        ResetCommand();
        Animate();
    }

    private void ResetCommand()
    {
        idlePolls = 0;
        messages.Clear();
        PlayRejectionSound = false;
        PlayKillSound = false;
        sounds.Clear();
    }

    private void FinishTurn()
    {
        idlePolls = 0;
        Turns++;
        UpdateMondain();
        if (victory)
        {
            mondainForm = FallenFrame;
            mondainFrameOffset = 0;
            Character = Character.WithSoundEnabled(true);
            Sound(Ultima1ChamberSound.Magic);
            Stage = Ultima1MondainStage.Victory;
            return;
        }

        MondainTurn();
        if ((short)Character.HitPoints <= 0 || (short)Character.Food <= 0)
        {
            Character = Character.WithOverlayDefeat();
            Say(Dead);
            Stage = Ultima1MondainStage.Defeat;
        }
    }

    private void GetGem()
    {
        if (GemDestroyed || !NearGem())
        {
            messages.Add(Read(Get) + Read(GemMissing));
            PlayRejectionSound = Character.SoundEnabled;
            Sound(Ultima1ChamberSound.Refusal);
            return;
        }

        Say(Get);
        GemDestroyed = true;
        awakeFlag = 1;
        gemFrame = 0;
        chamber[Index(GemPosition)] = Empty;
        HurtPlayer(3 * (short)Character.HitPoints / 4, GemDamage);
        Say(Ultima1MondainText.GemDestroyed);
        victory = mondainBehavior == FallenBehavior;
    }

    private bool NearGem() => Tile(GemPosition) == Gem && Position != GemPosition &&
        Math.Abs(Position.X - GemPosition.X) <= 1 && Math.Abs(Position.Y - GemPosition.Y) <= 1;

    private void MovePlayer((int X, int Y) next)
    {
        chamber[Index(Position)] = Empty;
        chamber[Index(next)] = PlayerFrame;
        Position = next;
    }

    private void ShowEndingImage()
    {
        Stage = Ultima1MondainStage.EndingImage;
        sceneTicks = 0;
    }

    private void Redraw()
    {
        if (gemFrame != 0)
            (gemFrame, gemStep) = (1, 1);
        fieldFrame = fieldPhase < 0 ? -1 : Lightning;
    }

    private void Animate()
    {
        if (fieldPhase == 6)
        {
            chamber[Index(fieldPosition)] = Empty;
            fieldPhase = -1;
            fieldFrame = -1;
        }
        else if (fieldPhase >= 0)
            fieldFrame = Lightning + fieldPhase++;

        if (gemFrame != 0)
        {
            gemFrame = unchecked((short)(gemFrame + gemStep));
            if (gemFrame == 1)
                gemStep = 1;
            else if (gemFrame > 4)
                gemStep = -1;
        }

        if (mondainForm == WizardFrame)
            mondainFrameOffset = random.Roll(1, 200) < 100 ? 1 : 0;
        else if (mondainForm == BatFrame)
            mondainFrameOffset = mondainFrameOffset == 2 ? 0 : unchecked((short)(mondainFrameOffset + 1));
    }

    private void Refuse(Ultima1MondainCommand command)
    {
        Reject(command switch
        {
            Ultima1MondainCommand.Board => Board,
            Ultima1MondainCommand.Drop => Drop,
            Ultima1MondainCommand.Enter => Enter,
            Ultima1MondainCommand.Fire => Fire,
            Ultima1MondainCommand.HyperJump => HyperJump,
            Ultima1MondainCommand.Klimb => Klimb,
            Ultima1MondainCommand.Open => Open,
            Ultima1MondainCommand.Quit => Quit,
            Ultima1MondainCommand.Steal => Steal,
            Ultima1MondainCommand.Transact => Transact,
            Ultima1MondainCommand.Unlock => Unlock,
            Ultima1MondainCommand.View => View,
            Ultima1MondainCommand.Exit => Exit,
            _ => Unrecognized
        });
        if (command == Ultima1MondainCommand.Steal)
            Say(StealWarning);
        else if (command == Ultima1MondainCommand.Transact)
            Say(TransactRefusal);
        else if (command == Ultima1MondainCommand.HyperJump)
            gemFrame = 1;
    }

    private string Read(Ultima1MondainText id) => rules.ReadText(id);
    private void Say(Ultima1MondainText id) => messages.Add(Read(id));

    private void Reject(Ultima1MondainText id, Ultima1ChamberSound sound = Ultima1ChamberSound.Refusal)
    {
        Say(id);
        PlayRejectionSound = Character.SoundEnabled;
        Sound(sound);
    }

    private void Sound(Ultima1ChamberSound sound)
    {
        if (Character.SoundEnabled)
            sounds.Add(sound);
    }

    private void HurtPlayer(int damage, Ultima1MondainText prefix)
    {
        messages.Add(Read(prefix) + damage.ToString(CultureInfo.InvariantCulture) + Read(Damage));
        Sound(Ultima1ChamberSound.Hurt);
        Character = Character.WithHitPoints((ushort)Math.Max(0, (short)Character.HitPoints - damage));
    }

    private string DirectionName(OverworldAction direction) => rules.Directions[direction switch
    {
        OverworldAction.West => 1,
        OverworldAction.East => 2,
        OverworldAction.North => 3,
        OverworldAction.South => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(direction))
    }];

    private static (int X, int Y) DirectionStep(OverworldAction action) => action switch
    {
        OverworldAction.North => (0, -1),
        OverworldAction.East => (1, 0),
        OverworldAction.South => (0, 1),
        OverworldAction.West => (-1, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    private static bool Inside((int X, int Y) cell) => cell.X >= 0 && cell.X < Width && cell.Y >= 0 && cell.Y < Height;
    private static int Index((int X, int Y) cell) => cell.X * Height + cell.Y;
    private byte Tile((int X, int Y) cell) => chamber[Index(cell)];
}
