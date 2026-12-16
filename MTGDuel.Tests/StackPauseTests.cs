using MTGDuel.Server.Play;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>
/// The moment the screen holds after the bot acts: always for a land, attackers or blockers; for a spell or ability the
/// bot put on the stack, unless the human turned stack pauses off (off by default).
/// </summary>
public class StackPauseTests
{
    private static HumanSeat Human(bool noStackPauses)
    {
        var seat = new HumanSeat(0, "Me");
        seat.Stops.Settings = seat.Stops.Settings with { NoStackPauses = noStackPauses };
        return seat;
    }

    [Fact]
    public void Stack_pauses_are_on_by_default()
    {
        Assert.False(new HumanSeat(0, "Me").Stops.Settings.NoStackPauses);
        Assert.True(Match.PausesFor(botStacked: true, botActed: false, [new HumanSeat(0, "Me")]));
    }

    [Fact]
    public void With_stack_pauses_off_the_bots_spell_doesnt_hold_the_screen()
    {
        Assert.False(Match.PausesFor(botStacked: true, botActed: false, [Human(noStackPauses: true)]));
    }

    [Fact]
    public void A_land_or_combat_still_pauses_with_stack_pauses_off()
    {
        Assert.True(Match.PausesFor(botStacked: false, botActed: true, [Human(noStackPauses: true)]));
        Assert.True(Match.PausesFor(botStacked: true, botActed: true, [Human(noStackPauses: true)]));
    }

    [Fact]
    public void Nothing_the_bot_did_or_no_human_watching_never_pauses()
    {
        Assert.False(Match.PausesFor(botStacked: false, botActed: false, [Human(noStackPauses: false)]));
        Assert.False(Match.PausesFor(botStacked: true, botActed: true, []));
    }
}
