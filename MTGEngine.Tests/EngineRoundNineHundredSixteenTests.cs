namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and sixteen: Shadowmoor's filter lands in payment. Mystic Gate ("{t}: add {c}"; "{w/u}, {t}:
/// add {w}{w}, {w}{u}, or {u}{u}") with a Plains pays {U}{U}, and with an Island {W}{W}: the mix that pays is the one made,
/// the Gate used as a filter rather than for its colorless.
/// </summary>
public sealed class EngineRoundNineHundredSixteenTests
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

    [Theory]
    [InlineData("Plains", "{U}{U}")]
    [InlineData("Island", "{W}{W}")]
    [InlineData("Plains", "{W}{U}")]
    public void Mystic_gate_filters_a_basics_mana_into_the_mix_needed(string basic, string cost)
    {
        var game = Started();
        var land = Put(game, Cards.Basic(basic));
        var gate = Put(game, Cards.Named("Mystic Gate"));
        var spell = Put(game, Cards.Vanilla("Spell", cost, 2, 2), Zone.Hand);
        Assert.True(Castable(game, spell));
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.True(game.State.Object(land).Tapped);
        Assert.True(game.State.Object(gate).Tapped);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void Mystic_gate_and_a_plains_cant_pay_three()
    {
        var game = Started();
        Put(game, Cards.Basic("Plains"));
        Put(game, Cards.Named("Mystic Gate"));
        var spell = Put(game, Cards.Vanilla("Spell", "{1}{U}{U}", 3, 3), Zone.Hand);
        Assert.False(Castable(game, spell));
    }

    [Fact]
    public void Mystic_gate_taps_for_colorless_when_that_pays()
    {
        var game = Started();
        Put(game, Cards.Basic("Island"));
        var gate = Put(game, Cards.Named("Mystic Gate"));
        var spell = Put(game, Cards.Vanilla("Spell", "{1}{U}", 2, 2), Zone.Hand);
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.True(game.State.Object(gate).Tapped);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
    }
}
