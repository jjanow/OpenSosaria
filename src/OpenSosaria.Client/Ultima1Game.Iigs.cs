using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Draws the outdoor and settlement maps from the Vitesse tile atlas when that pack is selected.</summary>
internal sealed partial class Ultima1Game
{
    private static readonly TimeSpan IigsTick = TimeSpan.FromTicks(TimeSpan.TicksPerSecond / Ultima1IigsTiles.TicksPerSecond);
    private readonly Random iigsCreatureRandom = new();
    private TimeSpan iigsRemainder;
    private long iigsTick;
    private bool[] iigsCreatureFrames = [];

    /// <summary>Advances the Vitesse tile animation clock and reports whether a visible phase changed.</summary>
    private bool AdvanceIigsAnimation(TimeSpan elapsed)
    {
        if (surface is null || !view.HasIigsMap)
            return false;

        iigsRemainder += elapsed;
        var ticks = iigsRemainder.Ticks / IigsTick.Ticks;
        if (ticks == 0)
            return false;
        iigsRemainder -= TimeSpan.FromTicks(ticks * IigsTick.Ticks);
        var before = iigsTick;
        iigsTick += ticks;
        var changed = before / Ultima1IigsTiles.FlagStepTicks != iigsTick / Ultima1IigsTiles.FlagStepTicks;
        if (before / Ultima1IigsTiles.CreatureStepTicks != iigsTick / Ultima1IigsTiles.CreatureStepTicks)
        {
            for (var i = 0; i < iigsCreatureFrames.Length; i++)
                iigsCreatureFrames[i] = iigsCreatureRandom.Next(2) == 1;
            changed = true;
        }
        return changed;
    }

    /// <summary>Draws the map with Vitesse tiles, or returns false when the pack has no tile atlas.</summary>
    private bool DrawIigsMap(Ultima1Session session, bool indoors, OverworldMap<ushort> map, Rectangle mapBox, int size)
    {
        if (!view.HasIigsMap)
            return false;
        if (session.Resurrection is not null && view.IigsDeath(mapBox))
            return true;

        var ground = indoors ? null : session.CaptureGroundViewport();
        if (iigsCreatureFrames.Length != map.Width * map.Height)
            iigsCreatureFrames = new bool[map.Width * map.Height];
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            if (!map.TryGetTerrain((x, y), out var frame))
                continue;
            var bounds = new Rectangle(mapBox.X + x * size, mapBox.Y + y * size, size, size);
            if (indoors)
            {
                var cell = Ultima1IigsTiles.SettlementCell(frame);
                if (cell >= 0)
                    view.IigsCell(cell, bounds);
                continue;
            }

            var tile = Ultima1IigsTiles.SurfaceTile(frame);
            if (tile < 0)
                continue;
            if (Ultima1IigsTiles.IsCreature(tile))
                tile = (tile & ~1) + (iigsCreatureFrames[y * map.Width + x] ? 1 : 0);
            if (Ultima1IigsTiles.IsMasked(tile) && ground!.TryGetTerrain((x, y), out var under) &&
                Ultima1IigsTiles.SurfaceTile(under) is >= 0 and var groundTile)
                view.IigsSurfaceTile(Ultima1IigsTiles.AnimatedFrame(groundTile, iigsTick), bounds, masked: false);
            view.IigsSurfaceTile(Ultima1IigsTiles.AnimatedFrame(tile, iigsTick), bounds,
                Ultima1IigsTiles.IsMasked(tile));
        }
        return true;
    }

    private const int IigsEndingRevealTicks = 180;
    private long? iigsEndingStart;

    private int DrawDosEnding()
    {
        view.Ending(new(Margin, MapTop, 640, 336));
        return 495;
    }

    /// <summary>Shows the Vitesse ending picture, revealing its text after three seconds, and returns the text top.</summary>
    private int? DrawIigsEnding()
    {
        if (!view.HasIigsEnding)
            return null;
        iigsEndingStart ??= iigsTick;
        view.Ending(new(Margin, MapTop, 640, 400), iigsTick - iigsEndingStart >= IigsEndingRevealTicks);
        return MapTop + 400 + 26;
    }

    // The rendered Vitesse title song plays while the startup and roster screens are shown.
    private SoundEffect? iigsTitleSong;
    private SoundEffectInstance? iigsTitlePlayback;
    private bool iigsMusicUnavailable;

    /// <summary>One pass of the title song as signed 16-bit mono PCM, looped by the Client.</summary>
    internal byte[]? IigsTitleMusic { get; init; }

    private void UpdateIigsMusic()
    {
        if (IigsTitleMusic is null || iigsMusicUnavailable)
            return;
        try
        {
            if (surface is null)
            {
                iigsTitleSong ??= new(IigsTitleMusic, Ultima1IigsMusicSynth.SampleRate,
                    AudioChannels.Mono);
                if (iigsTitlePlayback is null)
                {
                    iigsTitlePlayback = iigsTitleSong.CreateInstance();
                    iigsTitlePlayback.IsLooped = true;
                    iigsTitlePlayback.Play();
                }
            }
            else if (iigsTitlePlayback is not null)
            {
                iigsTitlePlayback.Stop();
                iigsTitlePlayback.Dispose();
                iigsTitlePlayback = null;
            }
        }
        catch (NoAudioHardwareException)
        {
            iigsMusicUnavailable = true;
        }
    }

    private void DisposeIigsMusic()
    {
        iigsTitlePlayback?.Dispose();
        iigsTitleSong?.Dispose();
    }
}
