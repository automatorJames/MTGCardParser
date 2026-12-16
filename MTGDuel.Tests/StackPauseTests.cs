using MTGDuel.Server.Play;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>
/// The moment the screen holds after the bot acts: always for a land, attackers or blockers, and for what it puts on the
/// stack. With stack pauses turned down, its permanent spells that target nothing don't hold the screen, and its other
/// spells and abilities hold for the time the player chose.
/// </summary>
public class StackPauseTests
{
    const int Usual = 700;

    private static HumanSeat Human(bool noStackPauses, int stackPauseMs = 1200)
    {
        var seat = new HumanSeat(0, "Me");
        seat.Stops.Settings = seat.Stops.Settings with { NoStackPauses = noStackPauses, StackPauseMs = stackPauseMs };
        return seat;
    }

    static int Pause(bool permanent, bool stacked, bool acted, params HumanSeat[] humans) => Match.PauseFor(permanent, stacked, acted, humans, Usual);

    [Fact]
    public void Stack_pauses_are_on_by_default()
    {
        Assert.False(new HumanSeat(0, "Me").Stops.Settings.NoStackPauses);
        Assert.Equal(Usual, Pause(false, true, false, new HumanSeat(0, "Me")));
        Assert.Equal(Usual, Pause(true, false, false, new HumanSeat(0, "Me")));
    }

    [Fact]
    public void Turned_down_a_permanent_spell_that_targets_nothing_doesnt_hold_the_screen()
    {
        Assert.Equal(0, Pause(true, false, false, Human(noStackPauses: true)));
    }

    [Fact]
    public void Turned_down_other_spells_and_abilities_hold_for_the_time_chosen()
    {
        Assert.Equal(1200, Pause(false, true, false, Human(noStackPauses: true)));
        Assert.Equal(400, Pause(true, true, false, Human(noStackPauses: true, stackPauseMs: 400)));
        Assert.Equal(5000, Pause(false, true, false, Human(noStackPauses: true, stackPauseMs: 60000)));
    }

    [Fact]
    public void A_land_or_combat_still_pauses_as_usual()
    {
        Assert.Equal(Usual, Pause(false, false, true, Human(noStackPauses: true)));
        Assert.Equal(Usual, Pause(true, false, true, Human(noStackPauses: true, stackPauseMs: 200)));
    }

    [Fact]
    public void Nothing_the_bot_did_or_no_human_watching_never_pauses()
    {
        Assert.Equal(0, Pause(false, false, false, Human(noStackPauses: false)));
        Assert.Equal(0, Pause(true, true, true));
    }
}
