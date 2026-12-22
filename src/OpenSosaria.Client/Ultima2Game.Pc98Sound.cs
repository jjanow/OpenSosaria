using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The PC-9801 edition's sound switch, Control-P: music and effects together
/// (docs/re/ultima2/pc98-effects.md, "On and off").</summary>
internal sealed partial class Ultima2Game
{
    private static readonly TimeSpan Pc98DriverReset =
        Ultima2Pc98Effects.WaitCount * Ultima2Pc98SongChoice.ChangeWaitCounts;

    // Kept until the Client closes. The original saves it with the character, which the DOS save has no room for.
    private bool pc98SoundOff;
    private bool pc98SoundSwitched;

    /// <summary>Whether the original's command loops read the switch now: at a command prompt, in flight and in orbit.</summary>
    private bool CanSwitchPc98Sound => pc98Art is not null && page == Page.Play && pageDelay <= TimeSpan.Zero &&
        game is { IsDead: false, IsVictorious: false, WaitingForDirection: false } &&
        !HasPrompt && pc98Script.Count == 0 && turnDelay <= TimeSpan.Zero;

    private bool HandlePc98SoundKey(Keys key)
    {
        if (pc98Art is null || !controls.ControlDown)
            return false;
        if (key == Keys.P)
            SwitchPc98Sound();
        // Control alone must not answer a prompt that takes any key.
        return key is Keys.P or Keys.LeftControl or Keys.RightControl;
    }

    private void AddPc98SoundButton()
    {
        if (pc98Art is not null)
            AddButton(pc98SoundOff ? "Ctrl+P  Sound on" : "Ctrl+P  Sound off", SwitchPc98Sound);
    }

    private void SwitchPc98Sound()
    {
        if (!CanSwitchPc98Sound)
            return;
        padPicker = false;
        pc98SoundOff = !pc98SoundOff;
        // The DOS landing request leaves the cursor behind its text.
        if (commandWindow.Column > 1)
            commandWindow.Write("\r");
        commandWindow.Write(Pc98Label(pc98SoundOff ? "pc98-sound-off" : "pc98-sound-on"));
        var song = pc98MusicPlace is { } place ? Ultima2Pc98SongChoice.For(place) : Ultima2Pc98SongChoice.Silence;
        if (pc98SoundOff)
        {
            pc98Audio?.StopSong();
            pc98Audio?.StopEffects();
            pc98DueSong = song;
        }
        else if (song != Ultima2Pc98SongChoice.Silence)
        {
            pc98Audio?.StartSong(song);
            pc98DueSong = Ultima2Pc98SongChoice.Silence;
        }
        if (game!.Space is { Phase: Ultima2SpacePhase.Orbit })
        {
            Pc98After(Pc98DriverReset, BeginSpacePrompt);
            Changed();
        }
        else if (game.IsFlying || game.Space is not null)
        {
            commandWindow.BeginArrowPrompt();
            turnDelay = Pc98DriverReset;
            Changed();
        }
        else
        {
            // At the command prompt the switch takes a turn, like any other key of the original.
            PollPc98Surface();
            pc98SoundSwitched = true;
            Resolve(game.Step(Ultima2SurfaceCommand.Pass), showResult: false);
        }
    }
}
