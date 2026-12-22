using System.Text;

namespace OpenSosaria.Core;

public enum Ultima2CreationStep { Attributes, Race, Profession, Sex, Name, Confirm, Complete }

public enum Ultima2Attribute { Strength, Agility, Stamina, Charisma, Wisdom, Intelligence }

/// <summary>Collects the choices for a new Ultima II player record.</summary>
public sealed class Ultima2CharacterCreation
{
    private const int InitialPointPool = 90;
    private const int MinimumAttribute = 10;
    private const int MaximumNameLength = 15;
    private const int ProfessionBonus = 10;
    private const int DosFighterBonus = 15;
    internal static readonly Encoding NameEncoding = CodePagesEncodingProvider.Instance.GetEncoding(
        437, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)!;

    private readonly int[] attributes = new int[6];
    private readonly byte[] name = new byte[MaximumNameLength];
    private int tensDigit = -1;
    private int nameLength;

    internal Ultima2CharacterCreation(Ultima2Options options = default)
    {
        Options = options;
        Attributes = Array.AsReadOnly(attributes);
    }

    public Ultima2Options Options { get; }

    public Ultima2CreationStep Step { get; private set; }
    public IReadOnlyList<int> Attributes { get; }
    public Ultima2Attribute SelectedAttribute { get; private set; }
    public int PointsRemaining { get; private set; } = InitialPointPool;
    public bool AllocationRejected { get; private set; }
    public int RaceIndex { get; private set; }
    public int ProfessionIndex { get; private set; }
    public char Sex { get; private set; }
    public string Name => NameEncoding.GetString(name, 0, nameLength);
    // A name reset leaves byte zero in the original edit buffer until the next character is typed.
    internal ReadOnlySpan<byte> NameBytes => name.AsSpan(0, Math.Max(1, nameLength));

    public void Press(char key)
    {
        AllocationRejected = false;
        var choice = key is >= 'a' and <= 'z' ? char.ToUpperInvariant(key) : key;
        switch (Step)
        {
            case Ultima2CreationStep.Attributes when choice is >= '0' and <= '9':
                Allocate(choice - '0');
                break;
            case Ultima2CreationStep.Race when choice is >= '1' and <= '4':
                RaceIndex = choice - '1';
                var raceAttribute = choice switch
                {
                    '1' => Ultima2Attribute.Intelligence,
                    '2' => Ultima2Attribute.Agility,
                    '3' => Ultima2Attribute.Strength,
                    _ => Ultima2Attribute.Wisdom
                };
                attributes[(int)raceAttribute] += 5;
                Step = Ultima2CreationStep.Profession;
                break;
            case Ultima2CreationStep.Profession when choice is >= '1' and <= '4':
                ProfessionIndex = choice - '1';
                var professionAttribute = choice switch
                {
                    '1' => Ultima2Attribute.Strength,
                    '2' => Ultima2Attribute.Wisdom,
                    '3' => Ultima2Attribute.Intelligence,
                    _ => Ultima2Attribute.Agility
                };
                attributes[(int)professionAttribute] +=
                    choice == '1' && !Options.ManualStrengthBonuses ? DosFighterBonus : ProfessionBonus;
                Step = Ultima2CreationStep.Sex;
                break;
            case Ultima2CreationStep.Sex when choice is 'M' or 'F':
                Sex = choice;
                if (choice == 'M')
                    attributes[(int)Ultima2Attribute.Strength] += 5;
                else
                    attributes[(int)Ultima2Attribute.Charisma] += 10;
                Step = Ultima2CreationStep.Name;
                break;
            case Ultima2CreationStep.Name:
                EditName(choice);
                break;
            case Ultima2CreationStep.Confirm when choice == 'N':
                Reset();
                break;
            case Ultima2CreationStep.Confirm when choice == 'Y':
                Step = Ultima2CreationStep.Complete;
                break;
        }
    }

    private void Allocate(int digit)
    {
        if (tensDigit < 0)
        {
            tensDigit = digit;
            return;
        }

        var score = 10 * tensDigit + digit;
        tensDigit = -1;
        if (score < MinimumAttribute || score > PointsRemaining)
        {
            Reset();
            AllocationRejected = true;
            return;
        }

        attributes[(int)SelectedAttribute] = score;
        PointsRemaining -= score;
        if (SelectedAttribute == Ultima2Attribute.Intelligence)
        {
            PointsRemaining = 0;
            Step = Ultima2CreationStep.Race;
        }
        else
            SelectedAttribute++;
    }

    private void Reset()
    {
        Array.Clear(attributes);
        PointsRemaining = InitialPointPool;
        SelectedAttribute = Ultima2Attribute.Strength;
        RaceIndex = ProfessionIndex = 0;
        Sex = default;
        nameLength = 0;
        tensDigit = -1;
        Step = Ultima2CreationStep.Attributes;
    }

    private void EditName(char key)
    {
        switch (key)
        {
            case '\b':
                nameLength = 0;
                return;
            case '\r':
                Step = Ultima2CreationStep.Confirm;
                return;
        }

        if (char.IsControl(key))
            return;

        try
        {
            NameEncoding.GetBytes([key], name.AsSpan(nameLength, 1));
        }
        catch (EncoderFallbackException)
        {
            return;
        }

        if (++nameLength == MaximumNameLength)
            Step = Ultima2CreationStep.Confirm;
    }
}
