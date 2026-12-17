namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and eighteen, from a harness playtest: what's castable counts Gaea's Cradle's mana ("add {g} for
/// each creature you control") and Wall of Roots' ("put a -0/-1 counter on this creature: add {g}. Activate only once each
/// turn"), and payment uses them.
/// </summary>
public sealed class EngineRoundNineHundredEighteenTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static bool Castable(Game game, ObjectId spell) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell);

    [Fact]
    public void Gaeas_cradle_pays_a_green_for_each_creature()
    {
        var game = Started();
        var cradle = Put(game, Cards.Named("Gaea's Cradle"));
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));
        var spell = Put(game, Cards.Vanilla("Spell", "{G}{G}{G}", 3, 3), Zone.Hand);
        Assert.True(Castable(game, spell));
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.True(game.State.Object(cradle).Tapped);
    }

    [Fact]
    public void Gaeas_cradle_without_creatures_pays_nothing()
    {
        var game = Started();
        Put(game, Cards.Named("Gaea's Cradle"));
        var spell = Put(game, Cards.Vanilla("Spell", "{G}", 1, 1), Zone.Hand);
        Assert.False(Castable(game, spell));
    }

    [Fact]
    public void Wall_of_roots_pays_with_a_counter_once_each_turn_tapped_or_not()
    {
        var game = Started();
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        var wall = Put(game, Cards.Named("Wall of Roots"));
        game.Emit(new Tapped(wall));
        var spell = Put(game, Cards.Vanilla("Spell", "{2}{G}", 3, 3), Zone.Hand);
        Assert.True(Castable(game, spell));
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.Equal(1, game.State.Object(wall).Counters?.GetValueOrDefault("-0/-1"));
        game.ResolveStack();
        // Once this turn already.
        game.Emit(new Untapped(game.State.Battlefield.First(x => x.Card.Name == "Forest").Id));
        var again = Put(game, Cards.Vanilla("Again", "{1}{G}", 2, 2), Zone.Hand);
        Assert.False(Castable(game, again));
    }
}
