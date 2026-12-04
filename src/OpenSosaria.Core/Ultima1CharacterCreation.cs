using System.Text;

namespace OpenSosaria.Core;

public enum Ultima1CreationStep
{
    Attributes,
    Race,
    Sex,
    Class,
    Name,
    Confirm
}

public enum Ultima1Attribute
{
    Strength,
    Agility,
    Stamina,
    Charisma,
    Wisdom,
    Intelligence
}

internal enum Ultima1CreationResult
{
    None,
    UnspentPoints,
    Cancel,
    Save
}

/// <summary>The allocation and character choices for the Ultima I DOS retail rules profile.</summary>
public sealed class Ultima1CharacterCreation
{
    private const int MinimumAttribute = 10;
    private const int MaximumAttribute = 25;
    private const int InitialPointPool = 30;
    internal const int MaximumNameBytes = 14;
    internal static readonly Encoding NameEncoding = CodePagesEncodingProvider.Instance.GetEncoding(
        437, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)!;

    private readonly int[] attributes = new int[6];
    private readonly byte[] name = new byte[MaximumNameBytes];
    private int nameLength;

    internal Ultima1CharacterCreation()
    {
        Attributes = Array.AsReadOnly(attributes);
        Reset();
    }

    public Ultima1CreationStep Step { get; private set; }
    public IReadOnlyList<int> Attributes { get; }
    public Ultima1Attribute SelectedAttribute { get; private set; }
    public int PointsRemaining { get; private set; }
    public int RaceIndex { get; private set; }
    public int SexIndex { get; private set; }
    public int ClassIndex { get; private set; }
    public string Name => NameEncoding.GetString(name, 0, nameLength);
    internal ReadOnlySpan<byte> NameBytes => name.AsSpan(0, nameLength);

    internal Ultima1CreationResult Press(ConsoleKeyInfo input)
    {
        var letter = char.ToUpperInvariant(input.KeyChar);
        var option = letter - 'A';
        switch (Step)
        {
            case Ultima1CreationStep.Attributes:
                return Allocate(input.Key);
            case Ultima1CreationStep.Race when option is >= 0 and < 4:
                RaceIndex = option;
                ApplyRace();
                Step = Ultima1CreationStep.Sex;
                break;
            case Ultima1CreationStep.Sex when option is >= 0 and < 2:
                SexIndex = option;
                Step = Ultima1CreationStep.Class;
                break;
            case Ultima1CreationStep.Class when option is >= 0 and < 4:
                ClassIndex = option;
                ApplyClass();
                Step = Ultima1CreationStep.Name;
                break;
            case Ultima1CreationStep.Name:
                EditName(input);
                break;
            case Ultima1CreationStep.Confirm when letter == 'Y':
                return Ultima1CreationResult.Save;
            case Ultima1CreationStep.Confirm when letter == 'N':
                Reset();
                break;
        }

        return Ultima1CreationResult.None;
    }

    private void Reset()
    {
        Array.Fill(attributes, MinimumAttribute);
        PointsRemaining = InitialPointPool;
        SelectedAttribute = Ultima1Attribute.Strength;
        RaceIndex = SexIndex = ClassIndex = nameLength = 0;
        Step = Ultima1CreationStep.Attributes;
    }

    private Ultima1CreationResult Allocate(ConsoleKey key)
    {
        var index = (int)SelectedAttribute;
        switch (key)
        {
            case ConsoleKey.UpArrow:
                SelectedAttribute = (Ultima1Attribute)((index + attributes.Length - 1) % attributes.Length);
                break;
            case ConsoleKey.DownArrow:
                SelectedAttribute = (Ultima1Attribute)((index + 1) % attributes.Length);
                break;
            case ConsoleKey.LeftArrow when attributes[index] > MinimumAttribute:
                attributes[index]--;
                PointsRemaining++;
                break;
            case ConsoleKey.RightArrow when attributes[index] < MaximumAttribute && PointsRemaining > 0:
                attributes[index]++;
                PointsRemaining--;
                break;
            case ConsoleKey.Spacebar when PointsRemaining == 0:
                Step = Ultima1CreationStep.Race;
                break;
            case ConsoleKey.Spacebar:
                return Ultima1CreationResult.UnspentPoints;
            case ConsoleKey.Escape:
                return Ultima1CreationResult.Cancel;
        }

        return Ultima1CreationResult.None;
    }

    private void ApplyRace()
    {
        switch (RaceIndex)
        {
            case 0:
                attributes[(int)Ultima1Attribute.Intelligence] += 5;
                break;
            case 1:
                attributes[(int)Ultima1Attribute.Agility] += 5;
                break;
            case 2:
                attributes[(int)Ultima1Attribute.Strength] += 5;
                break;
            case 3:
                attributes[(int)Ultima1Attribute.Strength] -= 5;
                attributes[(int)Ultima1Attribute.Wisdom] += 10;
                break;
        }
    }

    private void ApplyClass()
    {
        switch (ClassIndex)
        {
            case 0:
                attributes[(int)Ultima1Attribute.Strength] += 10;
                attributes[(int)Ultima1Attribute.Agility] += 10;
                break;
            case 1:
                attributes[(int)Ultima1Attribute.Wisdom] += 10;
                break;
            case 2:
                attributes[(int)Ultima1Attribute.Intelligence] += 10;
                break;
            case 3:
                attributes[(int)Ultima1Attribute.Agility] += 10;
                break;
        }
    }

    private void EditName(ConsoleKeyInfo input)
    {
        if (input.Key is ConsoleKey.Backspace or ConsoleKey.LeftArrow)
        {
            if (nameLength > 0)
                nameLength--;
            return;
        }
        if (input.Key == ConsoleKey.Enter)
        {
            if (nameLength > 0)
                Step = Ultima1CreationStep.Confirm;
            return;
        }
        if (nameLength == name.Length || input.KeyChar < ' ' || (nameLength == 0 && input.KeyChar == ' '))
            return;

        Span<byte> encoded = stackalloc byte[1];
        try
        {
            NameEncoding.GetBytes([input.KeyChar], encoded);
        }
        catch (EncoderFallbackException)
        {
            return;
        }
        name[nameLength++] = encoded[0];
    }
}
