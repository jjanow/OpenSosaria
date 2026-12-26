using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Plays the Origin DOS edition of Ultima III from an imported module: the title (ULTIMA.COM), the party program
/// (BOOTUP.COM) and the game (EXODUS.COM), at the pace of the 4.77 MHz IBM PC.
/// </summary>
internal sealed partial class Ultima3Game : ScaledGame
{
    private enum Page { Title, Startup, Journey }

    private static readonly System.Resources.ResourceManager CommandText =
        new("OpenSosaria.Client.CommandHudText", typeof(Ultima3Game).Assembly);
    /// <summary>A PC keeps fifteen keys typed ahead.</summary>
    private const int KeyBufferSize = 15;
    private readonly Ultima3DosModule module;
    private readonly Ultima3PlayerFiles files;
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
    private long now, busyUntil, musicUntil;
    private SpriteBatch? sprites;
    private Ultima3Canvas? canvas;

    /// <param name="amiga">The Amiga edition's art and sound in place of the DOS edition's, or null.</param>
    internal Ultima3Game(Ultima3DosModule module, string playerDirectory, (Ultima3AmigaArt Art, Ultima3AmigaAudio Audio)? amiga = null) : base(Ultima3Canvas.Width, Ultima3Canvas.Height)
    {
        this.module = module;
        files = new(module, playerDirectory);
        if (amiga is var (art, audio))
        {
            amigaArt = art;
            amigaSound = new(audio) { MusicOff = ClientSettings.Current.IsOn(GameCatalog.Ultima3, GameCatalog.MusicOff) };
            var amigaScreen = new Ultima3AmigaScreen(art, RandomByte);
            screen = amigaScreen;
            title = new Ultima3AmigaTitle(amigaScreen, art, () => keys.Count > 0);
        }
        else
        {
            screen = new(module.Font(), new(module.Tiles()));
            title = new Ultima3TitleSequence(screen, Ultima3TitleArt.Load(module), () => keys.Count > 0, RandomByte);
        }
        Autosaver = new(playerDirectory, () => page == Page.Journey && journey is { KeepsTime: true, Session.CanSaveCopy: true }, () =>
        {
            var copy = new CapturedFiles();
            session!.SaveCopy(copy);
            return WithMap(copy.Written, session.CopyAutomap());
        });
        OfferAutomap(GameCatalog.Ultima3, playerDirectory);
        Restart();
        Window.Title = "OpenSosaria | Ultima III";
    }

    /// <summary>Starts the disk again, as turning the machine off and on did. What is saved stays.</summary>
    private void Restart()
    {
        speaker.Stop();
        amigaSound?.Stop();
        journey = null;
        Automap?.Close();
        keys.Clear();
        titleSteps?.Dispose();
        titleSteps = title.Play().GetEnumerator();
        (page, busyUntil, viewDraws, optionsOpen, startup) = (Page.Title, now, 0, false, null);
    }

    private void ToggleAutomap()
    {
        SwitchAutomap();
        session?.UseAutomap(Automap);
        startup?.Automap = Automap;
    }

    private protected override AutomapArt CreateMapArt()
    {
        const int terrain = 64, left = Ultima3Hud.ViewLeft, top = 8;
        var drawn = amigaArt is null ? new Ultima3Screen(module.Font(), new(module.Tiles())) : new Ultima3AmigaScreen(amigaArt, RandomByte);
        return new AutomapViewArt(Ultima3Tiles.Size, terrain, tiles =>
        {
            drawn.DrawTiles([.. tiles.Select(tile => (byte)tile)], Ultima3Hud.ViewSize, left, top);
            var pixels = new uint[Ultima3Screen.Width * Ultima3Screen.Height];
            Ultima3Canvas.Paint(drawn.Pixels, drawn.Palette, pixels);
            return (pixels, Ultima3Screen.Width, left, top);
        });
    }

    private static string Own(string name) => CommandText.GetString("ultima3-" + name) ?? CommandText.GetString(name)!;
    private static byte RandomByte() => (byte)System.Random.Shared.Next(256);

    protected override void LoadContent()
    {
        sprites = new(GraphicsDevice);
        canvas = new(GraphicsDevice);
    }

    private protected override void Advance(GameTime gameTime)
    {
        controls.Poll(IsActive, HandleKey, HandleAction, Click);
        if (IsActive && !optionsOpen)
        {
            // A long stall is not made up for.
            const double longestStep = 0.25;
            Pass(() =>
            {
                now += (long)(Math.Min(gameTime.ElapsedGameTime.TotalSeconds, longestStep) * Ultima1DosAudio.ClockRate);
                while (now >= busyUntil && Advance()) { }
            });
            Autosaver?.Pass(gameTime.ElapsedGameTime.TotalSeconds);
        }
        amigaSound?.Update();
    }

    private protected override bool KeepsTime => now < musicUntil || page switch
    {
        Page.Title => false,
        // The demonstration beside the menu goes on until a key comes. Only the menu's sounds are waited for.
        Page.Startup => viewDraws > 0 || startup!.Stage == Ultima3StartupStage.View || now >= busyUntil,
        _ => journey!.KeepsTime
    };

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
        {
            Spend((long)(amigaSound.Play(sound) * Ultima1DosAudio.ClockRate));
            if (Ultima3AmigaSound.IsFanfare(sound))
                musicUntil = busyUntil;
        }
        else
            Play(Ultima3Speaker.Periods(sound.Cue, sound.Argument, RandomByte));
    }

    private void Play(int[] periods)
    {
        speaker.Play(periods, Pace);
        Spend(periods.Sum(period => (long)period));
    }

    private bool AdvanceTitle()
    {
        if (titleSteps!.MoveNext())
        {
            var step = titleSteps.Current;
            if (step.Sound is { } sound)
                speaker.Play(sound, Pace);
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
        startup = new(files, module.StartupText(), atMenu) { Automap = Automap };
        Automap?.Close();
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
