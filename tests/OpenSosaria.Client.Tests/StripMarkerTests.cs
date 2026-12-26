using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

public sealed class StripMarkerTests
{
    private static readonly (string Label, ushort? Key)[] commands = Buttons(Ultima5Input.Command), directions = Buttons(Ultima5Input.Direction);

    [Fact]
    public void After_a_turn_the_marker_is_back_on_the_last_command()
    {
        var marker = new StripMarker();
        marker.Offer(commands, true);
        while (commands[marker.Index].Key != 't')
            marker.Move(1);
        marker.Offer(directions, false);
        Assert.Equal(0, marker.Index);
        marker.Move(2);
        marker.Offer(commands, true);
        Assert.Equal('t', (int)commands[marker.Index].Key!.Value);
        marker.Offer(commands, true);
        Assert.Equal('t', (int)commands[marker.Index].Key!.Value);
    }

    [Fact]
    public void A_command_is_found_again_in_another_place()
    {
        var marker = new StripMarker();
        marker.Offer(commands, true);
        marker.MoveTo(Array.FindIndex(commands, button => button.Key == 't'));
        marker.Offer([("t", 't'), ("options", null)], true);
        Assert.Equal(0, marker.Index);
        marker.Offer(commands, true);
        Assert.Equal('t', (int)commands[marker.Index].Key!.Value);
        marker.Offer([.. commands.Where(button => button.Key != 't')], true);
        Assert.Equal(0, marker.Index);
    }

    [Fact]
    public void The_options_are_no_command()
    {
        var marker = new StripMarker();
        marker.Offer(commands, true);
        marker.MoveTo(3);
        marker.Offer(directions, false);
        marker.Offer(commands, true);
        marker.MoveTo(commands.Length - 1);
        marker.Offer([("back", null)], false);
        marker.Offer(commands, true);
        Assert.Equal(3, marker.Index);
    }

    [Fact]
    public void The_marker_stays_on_an_option_whose_value_changes()
    {
        var marker = new StripMarker();
        marker.Offer([("Sound: ON", null), ("Colours: Warm", null), ("Back", null)], false);
        marker.Move(1);
        marker.Offer([("Sound: ON", null), ("Colours: Cool", null), ("Back", null)], false);
        Assert.Equal(1, marker.Index);
        marker.Offer([("Back to the title", null)], false);
        Assert.Equal(0, marker.Index);
    }

    /// <summary>All prompts of Ultima IV are such, its commands too.</summary>
    [Fact]
    public void Other_prompts_begin_at_their_first_button_and_keep_the_marker_between_letters()
    {
        var marker = new StripMarker();
        marker.Offer([("A", 'A'), ("B", 'B')], false);
        marker.Move(1);
        marker.Offer([("a", 'a'), ("b", 'b')], false);
        Assert.Equal(1, marker.Index);
        marker.Offer(directions, false, first: 2);
        Assert.Equal(2, marker.Index);
        marker.Offer([("A", 'A'), ("B", 'B')], false);
        Assert.Equal(0, marker.Index);
    }

    [Fact]
    public void A_game_that_starts_again_begins_at_the_first_command()
    {
        var marker = new StripMarker();
        marker.Offer(commands, true);
        marker.MoveTo(5);
        marker.Forget();
        marker.Offer(commands, true);
        Assert.Equal(0, marker.Index);
    }

    private static (string Label, ushort? Key)[] Buttons(Ultima5Input input) =>
        [.. Ultima5Choices.For(Ultima5Wait.Key, input, "", members: 2, capitals: false).Select(choice => (choice.Label, (ushort?)choice.Key)), ("options", null)];
}
