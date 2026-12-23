using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Plays the Origin DOS edition of Ultima III from an imported module: the title (ULTIMA.COM), the party program
/// (BOOTUP.COM) and the game (EXODUS.COM), at the pace of the 4.77 MHz IBM PC.
/// </summary>
internal sealed partial class Ultima3Game : Game
{
    private enum Page { Title, Startup, Journey }

    private static readonly System.Resources.ResourceManager CommandText =
        new("OpenSosaria.Client.CommandHudText", typeof(Ultima3Game).Assembly);
    /// <summary>A PC keeps fifteen keys typed ahead.</summary>
    private const int KeyBufferSize = 15;
    private readonly Ultima3DosModule module;
    private readonly Ultima3PlayerFiles files;
    private readonly StartupControls controls = new();
    private readonly Ultima3Speaker speaker = new();
    private readonly Ultima3AmigaArt? amigaArt;
    private readonly Ultima3AmigaSound? amigaSound;
    private readonly Ultima3Screen screen;
    private readonly Queue<ushort> keys = new();
    private readonly IUltima3Title title;
    private IEnumerator<Ultima3TitleStep>? titleSteps;
    private Ultima3Startup? startup;
    private Page page;
    // Game time and the moment the original's program is free again, in 4.77 MHz clocks.
    private long now, busyUntil;
    private SpriteBatch? sprites;
    private Ultima3Canvas? canvas;

    /// <param name="amiga">The Amiga edition's art and sound in place of the DOS edition's, or null.</param>
    internal Ultima3Game(Ultima3DosModule module, string playerDirectory, (Ultima3AmigaArt Art, Ultima3AmigaAudio Audio)? amiga = null)
    {
        this.module = module;
        files = new(module, playerDirectory);
        if (amiga is var (art, audio))
        {
            amigaArt = art;
            amigaSound = new(audio);
            var amigaScreen = new Ultima3AmigaScreen(art, RandomByte);
            screen = amigaScreen;
            title = new Ultima3AmigaTitle(amigaScreen, art, () => keys.Count > 0);
        }
        else
        {
            screen = new(module.Font(), new(module.Tiles()));
            title = new Ultima3TitleSequence(screen, Ultima3TitleArt.Load(module), () => keys.Count > 0, RandomByte);
        }
        Restart();
        _ = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = Ultima3Canvas.Width,
            PreferredBackBufferHeight = Ultima3Canvas.Height
        };
        Window.Title = "OpenSosaria | Ultima III";
        IsMouseVisible = true;
    }

    /// <summary>Starts the disk again, as turning the machine off and on did. What is saved stays.</summary>
    private void Restart()
    {
        speaker.Stop();
        amigaSound?.Stop();
        journey = null;
        keys.Clear();
        titleSteps?.Dispose();
        titleSteps = title.Play().GetEnumerator();
        (page, busyUntil, viewDraws, optionsOpen, startup) = (Page.Title, now, 0, false, null);
    }

    private static string Own(string name) => CommandText.GetString("ultima3-" + name) ?? CommandText.GetString(name)!;
    private static byte RandomByte() => (byte)System.Random.Shared.Next(256);

    protected override void LoadContent()
    {
        sprites = new(GraphicsDevice);
        canvas = new(GraphicsDevice);
    }

    protected override void Update(GameTime gameTime)
    {
        controls.Poll(IsActive, HandleKey, HandleAction, Click);
        if (IsActive && !optionsOpen)
        {
            // A long stall is not made up for.
            const double longestStep = 0.25;
            now += (long)(Math.Min(gameTime.ElapsedGameTime.TotalSeconds, longestStep) * Ultima1DosAudio.ClockRate);
            while (now >= busyUntil && Advance()) { }
        }
        amigaSound?.Update();
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        canvas!.Show(screen);
        DrawStrip(canvas);
        sprites!.Begin(samplerState: SamplerState.PointClamp);
        canvas.Draw(sprites);
        sprites.End();
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        titleSteps?.Dispose();
        speaker.Dispose();
        amigaSound?.Dispose();
        canvas?.Dispose();
        sprites?.Dispose();
        base.UnloadContent();
    }

    /// <summary>Does the original's next piece of work. False when it waits for a key.</summary>
    private bool Advance() => page switch
    {
        Page.Title => AdvanceTitle(),
        Page.Startup => AdvanceStartup(),
        _ => AdvanceJourney()
    };

    /// <summary>Starts from now if the last work ended while nothing was going on, and otherwise follows on.</summary>
    private void Spend(long clocks) => busyUntil = Math.Max(busyUntil, now - Ultima1DosAudio.ClockRate / 30) + clocks;

    private void Play(Ultima3SoundEvent sound)
    {
        // The Amiga plays an effect while the game goes on. Only its two fanfares hold the game up.
        if (amigaSound is not null)
            Spend((long)(amigaSound.Play(sound) * Ultima1DosAudio.ClockRate));
        else
            Play(Ultima3Speaker.Periods(sound.Cue, sound.Argument, RandomByte));
    }

    private void Play(int[] periods)
    {
        speaker.Play(periods);
        Spend(periods.Sum(period => (long)period));
    }

    private bool AdvanceTitle()
    {
        if (titleSteps!.MoveNext())
        {
            var step = titleSteps.Current;
            if (step.Sound is { } sound)
                speaker.Play(sound);
            if (step.Noise is { } noise)
                amigaSound?.Play(noise);
            if (step.Effect is { } effect)
                amigaSound?.PlayEffect(effect);
            Spend(step.Clocks);
            return true;
        }
        // The title forgets the keys that skipped it, then loads the next program.
        titleSteps.Dispose();
        titleSteps = null;
        keys.Clear();
        OpenStartup();
        return true;
    }

    private void OpenStartup(bool atMenu = false)
    {
        startup = new(files, module.StartupText(), atMenu);
        amigaSound?.PlayDemo();
        page = Page.Startup;
        screen.Write(startup.Screen);
    }

    private bool AdvanceStartup()
    {
        // Six draws of the view to a beat. See docs/re/ultima3/startup.md for the measured time of one.
        const int viewLeft = 8, viewTop = 88, drawClocks = 176_600;
        // The Amiga's window is a row lower and it draws four times to a beat, each time in five frames of the screen.
        const int amigaViewTop = 96, amigaDraws = 4;
        var amiga = amigaArt is not null;
        if (startup!.Stage == Ultima3StartupStage.Journey)
        {
            BeginJourney();
            return true;
        }
        if (viewDraws > 0)
        {
            viewDraws--;
            screen.Tiles.Step();
            screen.DrawTiles(startup.View, Ultima3Startup.ViewWidth, viewLeft, amiga ? amigaViewTop : viewTop);
            Spend(amiga ? Ultima3Pace.Amiga.PassWithoutWind : drawClocks);
            return true;
        }
        if (keys.TryDequeue(out var key))
        {
            startup.Press(key);
            PlayStartupEvents();
            screen.Write(startup.Screen);
            focus = 0;
            return true;
        }
        if (startup.Stage != Ultima3StartupStage.View)
            return false;
        viewDraws = startup.AdvanceView() * (amiga ? amigaDraws : Ultima3Startup.DrawsPerBeat);
        return true;
    }

    private int viewDraws;

    private void PlayStartupEvents()
    {
        foreach (var value in startup!.TakeEvents())
            if (value is Ultima3SoundEvent sound)
                Play(sound);
    }

    private void Type(ushort key)
    {
        if (optionsOpen)
            return;
        if (keys.Count < KeyBufferSize)
            keys.Enqueue(key);
    }
}
