namespace OpenSosaria.Client;

/// <summary>A choice that holds for every game, as a game's own options show it.</summary>
/// <param name="Next">Goes to the next value and keeps it.</param>
internal sealed record SharedOption(string Name, string Value, Action Next)
{
    internal string Label => $"{Name}: {Value}";

    /// <summary>The choices with the values of this moment.</summary>
    internal static IReadOnlyList<SharedOption> All => For(ClientSettings.Current);

    internal static IReadOnlyList<SharedOption> For(ClientSettings settings) =>
    [
        new(Launcher.Own("look"), Launcher.Own("look-" + settings.Look), () =>
        {
            settings.Look = ClientSettings.After(ColorLook.Names, settings.Look);
            settings.Keep();
        }),
        new(Launcher.Own("pace"), Launcher.Own("pace-" + settings.Pace), () =>
        {
            settings.Pace = ClientSettings.After(ClientSettings.Paces, settings.Pace);
            settings.Keep();
        })
    ];
}
