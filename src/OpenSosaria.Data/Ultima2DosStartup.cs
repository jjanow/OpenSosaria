using OpenSosaria.Core;

namespace OpenSosaria.Data;

public sealed record Ultima2DosStart(Ultima2DosSave Character, Ultima2DosMapId MapId, Ultima2DosMap Map,
    IReadOnlyList<Ultima2DosActor> Actors)
{
    public (int X, int Y) Position => (Character.X, Character.Y);

    internal Ultima2DosModule? Module { get; init; }
    internal IReadOnlyList<Ultima2DosSavedMap> SavedMaps { get; init; } = [];

    public Ultima2DosSurfaceSession BeginSurface(Ultima2SurfaceChoices choices, byte randomSeed = 0) =>
        new(this, Module ?? throw new InvalidOperationException("Begin surface play from an imported module."),
            choices, randomSeed);
}

/// <summary>Creates or opens a player record against an imported Sierra DOS module.</summary>
public sealed class Ultima2DosStartup(Ultima2DosModule module, Ultima2DosSave? playerDisk = null)
{
    private Ultima2CharacterCreation? creation;

    public Ultima2DosSave PlayerDisk { get; private set; } = playerDisk ?? module.PlayerMaster();

    public Ultima2CharacterCreation BeginCreation()
    {
        if (!PlayerDisk.IsEmpty)
            throw new InvalidOperationException("Character creation requires a blank Player Disk.");

        creation = new Ultima2CharacterCreation();
        return creation;
    }

    /// <summary>Updates the in-memory Player Disk. The caller controls where the record is written.</summary>
    public Ultima2DosSave SaveCharacter()
    {
        if (creation is not { Step: Ultima2CreationStep.Complete })
            throw new InvalidOperationException("Confirm character creation before saving.");

        PlayerDisk = PlayerDisk.WithNewCharacter(creation);
        creation = null;
        return PlayerDisk;
    }

    public Ultima2DosStart Play()
    {
        if (PlayerDisk.IsEmpty)
            throw new InvalidOperationException("Play requires a populated Player Disk.");
        if (PlayerDisk.World > 9 || PlayerDisk.Area > 9)
            throw new InvalidDataException("Player Disk map selectors must be single decimal digits.");

        var id = Ultima2DosMapId.ForPlayer(PlayerDisk.Planet, PlayerDisk.World, PlayerDisk.Area);
        return new Ultima2DosStart(PlayerDisk, id, module.Map(id), module.Actors(id)) { Module = module };
    }
}
