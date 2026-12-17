namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and twenty-eight, from harness playtests: Phyrexian Dreadnought's "unless you sacrifice any
/// number of creatures with total power 12 or greater" counted as paid with nothing sacrificed; Faerie Conclave tapped
/// for mana to pay for its own animation, and while its animation waited on the stack.
/// </summary>
public sealed class EngineRoundNineHundredTwentyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId CastDreadnought(Game game)
    {
        var dreadnought = Put(game, Cards.Named("Phyrexian Dreadnought"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Take(new CastSpell(dreadnought), P0);
        game.ResolveStack();
        return dreadnought;
    }

    [Fact]
    public void A_lone_dreadnought_leaves_whether_its_cost_is_paid_or_not()
    {
        var game = Started();
        var dreadnought = CastDreadnought(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(dreadnought).Zone);
    }

    [Fact]
    public void Too_little_power_beside_it_pays_only_with_the_dreadnought_itself()
    {
        var game = Started();
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0);
        var dreadnought = CastDreadnought(game);
        // The Bear's 2 isn't enough: whatever is chosen, the Dreadnought goes (paid with it, or sacrificed for not paying).
        Assert.Equal(Zone.Graveyard, game.State.Object(dreadnought).Zone);
    }

    [Fact]
    public void Twelve_power_of_other_creatures_pays_and_the_dreadnought_stays()
    {
        var game = Started();
        var giants = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Vanilla("Giant", "{4}{R}", 6, 6), P0)).ToList();
        var dreadnought = CastDreadnought(game);
        // The agent picks only one Giant: the biggest of the rest is added until it's enough. Here both Giants, or the
        // Dreadnought itself; whichever is chosen, the total is 12 or more.
        var gone = game.State.Objects.Values.Where(x => x.Zone == Zone.Graveyard && x.Owner == P0).Sum(x => x.Card.Power ?? 0);
        Assert.True(gone >= 12);
        Assert.True(game.State.Object(dreadnought).Zone == Zone.Battlefield || giants.Any(g => game.State.Object(g).Zone == Zone.Battlefield));
    }

    [Fact]
    public void A_creature_land_doesnt_pay_for_its_own_animation_when_a_pain_land_can()
    {
        var game = Started();
        var conclave = Put(game, Cards.Named("Faerie Conclave"), P0);
        game.Emit(new Untapped(conclave));
        var wastes = Put(game, Cards.Named("Adarkar Wastes"), P0);
        var plains = Put(game, Cards.Basic("Plains"), P0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == conclave && !x.Text.StartsWith("{T}", StringComparison.OrdinalIgnoreCase)), P0);
        Assert.False(game.State.Object(conclave).Tapped);
        Assert.True(game.State.Object(wastes).Tapped);
        Assert.True(game.State.Object(plains).Tapped);
    }

    [Fact]
    public void A_creature_land_is_tapped_after_plain_lands_for_a_spell()
    {
        var game = Started();
        var conclave = Put(game, Cards.Named("Faerie Conclave"), P0);
        game.Emit(new Untapped(conclave));
        var island = Put(game, Cards.Basic("Island"), P0);
        var plains = Put(game, Cards.Basic("Plains"), P0);
        var spell = Put(game, Cards.Vanilla("Spell", "{1}{U}", 1, 1), P0, Zone.Hand);
        game.Take(new CastSpell(spell), P0);
        Assert.False(game.State.Object(conclave).Tapped);
        Assert.True(game.State.Object(island).Tapped && game.State.Object(plains).Tapped);
        // With only the Conclave left for the blue, it pays.
        var second = Put(game, Cards.Vanilla("Spell", "{U}", 1, 1), P0, Zone.Hand);
        game.Take(new CastSpell(second), P0);
        Assert.True(game.State.Object(conclave).Tapped);
    }
}
