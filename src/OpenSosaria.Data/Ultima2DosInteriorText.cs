using OpenSosaria.Core;

namespace OpenSosaria.Data;

internal sealed record Ultima2DosInteriorText(Dictionary<string, string> Lines, string[] Spells)
{
    public void Validate()
    {
        if (Lines is null || Enum.GetValues<Ultima2InteriorMessage>().Any(message =>
                Lines.GetValueOrDefault(message.ToString()) is null) || Spells?.Length != 10 || Spells.Any(name => name is null))
            throw new InvalidDataException("Invalid Ultima II DOS interior text.");
    }

    public string Message(Ultima2InteriorMessage message) => Lines[message.ToString()];
    public string? SpellName(int id) => (uint)id < Spells.Length ? Spells[id] : null;
}
