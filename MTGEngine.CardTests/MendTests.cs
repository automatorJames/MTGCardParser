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

    /// <summary>Blocks what it can in the first combat of the turn, and nothing after that.</summary>
    sealed class BlocksOnce : IDecisionMaker
    {
        readonly Do _rest = new();
        public int Combats;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseBlockers blockers ? new DecisionResponse(Blocks: Combats++ == 0 ? [.. blockers.LegalBlocks.Take(1)] : []) : _rest.Decide(state, decision);
    }

    /// <summary>Blocked in the first combat, unblocked in the one a card adds: there it deals its damage (parcel 056).</summary>
    [Fact]
    public void An_attacker_blocked_before_deals_its_damage_in_the_combat_Aurelia_adds()
    {
        var blocks = new BlocksOnce();
        var game = Start(null, blocks);
        Put(game, "Aurelia, the Warleader");
        var big = Put(game, Creature("Big", 5, 5), P0);
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        game.PlayTurn(P0);
        Assert.Equal(2, blocks.Combats);
        Assert.Equal([TargetRef.Of(wall), TargetRef.Of(P1)], game.Log.OfType<DamageDealt>().Where(x => x.Source == big).Select(x => x.Target));
        Assert.Equal(20 - 3 - 3 - 5, Life(game, P1));
    }

    [Fact]
    public void Storm_Fleet_Negotiator_flies()
    {
        var game = Start();
        var siren = Put(game, "Storm Fleet Negotiator");
        var bear = Put(game, Bear, P1);
        Fight(game, [siren], (bear, siren));
        Assert.Equal(20 - Now(game, siren).Power, Life(game, P1));
    }
}
