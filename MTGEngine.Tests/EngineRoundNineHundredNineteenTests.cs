using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and nineteen, bot misplays from harness playtests: Dark Ritual cast with nothing to spend its
/// mana on (Cephalid Coliseum's threshold ability counted as a use without threshold), and Skycloud Expanse activated for
/// mana that just empties.
/// </summary>
public sealed class EngineRoundNineHundredNineteenTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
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

    static bool Ritual(Game game, ObjectId card) =>
        Restraint.RitualForNothing(game.State, P0, game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card));

    static bool Filtering(Game game, ObjectId land) =>
        Restraint.RitualForNothing(game.State, P0, game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == land));

    [Fact]
    public void Dark_ritual_with_a_coliseum_without_threshold_is_for_nothing()
    {
        var game = Started();
        Put(game, Cards.Basic("Swamp"));
        Put(game, Cards.Named("Cephalid Coliseum"));
        var ritual = Put(game, Cards.Named("Dark Ritual"), Zone.Hand);
        Assert.True(Ritual(game, ritual));
    }

    [Fact]
    public void Dark_ritual_for_a_three_drop_is_worth_it()
    {
        var game = Started();
        Put(game, Cards.Basic("Swamp"));
        var ritual = Put(game, Cards.Named("Dark Ritual"), Zone.Hand);
        Put(game, Cards.Vanilla("Three", "{2}{B}", 3, 3), Zone.Hand);
        Assert.False(Ritual(game, ritual));
    }

    [Fact]
    public void Skycloud_expanse_with_nothing_to_cast_is_for_nothing()
    {
        var game = Started();
        Put(game, Cards.Basic("Island"));
        var expanse = Put(game, Cards.Named("Skycloud Expanse"));
        Assert.True(Filtering(game, expanse));
    }

    [Fact]
    public void Skycloud_expanse_for_a_spell_it_pays_is_worth_it()
    {
        var game = Started();
        Put(game, Cards.Basic("Island"));
        var expanse = Put(game, Cards.Named("Skycloud Expanse"));
        Put(game, Cards.Vanilla("Two", "{W}{U}", 2, 2), Zone.Hand);
        Assert.False(Filtering(game, expanse));
    }
}
