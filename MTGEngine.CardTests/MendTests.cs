namespace MTGEngine.CardTests;

/// <summary>Plays of cards that a mend could have broken: the orchestrator's, made as the agents' branches are merged.</summary>
public sealed class MendTests : CardPlay
{
    /// <summary>A trigger puts no counters on the new object its permanent has become (400.7), but it does on the one it returns itself.</summary>
    [Theory]
    [InlineData("Unstoppable Slasher", "stun", 2)]
    [InlineData("Otherworldly Escort", "charge", 4)]
    [InlineData("Infernal Vessel", "+1/+1", 2)]
    [InlineData("Bogardan Phoenix", "death", 1)]
    public void A_creature_that_brings_itself_back_has_its_counters(string name, string kind, int count)
    {
        var game = Start();
        var it = Enter(game, name);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, count), (In(game, it), Counters(game, it, kind)));
    }

    [Fact]
    public void Nine_Lives_Familiar_comes_back_with_one_counter_fewer()
    {
        var game = Start();
        var it = Cast(game, "Nine-Lives Familiar");
        var had = Counters(game, it, "revival");
        Dies(game, it);
        Begin(game, Step.End);
        Assert.True(had > 1);
        Assert.Equal((Zone.Battlefield, had - 1), (In(game, it), Counters(game, it, "revival")));
    }
}
