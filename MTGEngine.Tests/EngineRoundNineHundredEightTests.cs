namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and eight, from harness playtests: automatic payment taps painless sources before ones that
/// hurt (Islands before City of Brass, Yavimaya Coast's colorless before its green); Sylvan Library's "pay 4 life or put
/// the card on top" names the card and where it goes; an activated ability whose line also limits when it's activated
/// (Weathered Wayfarer) keeps its printed text.
/// </summary>
public sealed class EngineRoundNineHundredEightTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent : IDecisionMaker
    {
        public List<string> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo yesNo)
                Asked.Add(yesNo.Prompt);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, targets.Max))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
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

    static Game EmptyHanded(Agent agent = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), agent ?? new Agent(), new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library);
        return game;
    }

    [Fact]
    public void Islands_pay_a_blue_spell_before_city_of_brass()
    {
        var game = EmptyHanded();
        var city = Put(game, Cards.Named("City of Brass"));
        var island = Put(game, Cards.Basic("Island"));
        var spell = Put(game, Cards.Vanilla("Spell", "{U}", 1, 1), Zone.Hand);
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.True(game.State.Object(island).Tapped);
        Assert.False(game.State.Object(city).Tapped);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    [Fact]
    public void City_of_brass_still_pays_when_nothing_else_can()
    {
        var game = EmptyHanded();
        var city = Put(game, Cards.Named("City of Brass"));
        var spell = Put(game, Cards.Vanilla("Spell", "{R}", 1, 1), Zone.Hand);
        game.Take(new CastSpell(spell), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        Assert.Equal(Zone.Battlefield, game.State.Object(spell).Zone);
        Assert.True(game.State.Object(city).Tapped);
        Assert.Equal(19, game.State.Player(P0).Life);
    }

    [Fact]
    public void A_pain_land_pays_a_generic_with_its_painless_colorless()
    {
        var game = EmptyHanded();
        Put(game, Cards.Basic("Island"));
        var coast = Put(game, Cards.Named("Yavimaya Coast"));
        var spell = Put(game, Cards.Vanilla("Spell", "{1}{U}", 2, 2), Zone.Hand);
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.True(game.State.Object(coast).Tapped);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    [Fact]
    public void Sylvan_library_asks_about_each_card_by_name()
    {
        var agent = new Agent();
        var game = EmptyHanded(agent);
        Put(game, Cards.Named("Sylvan Library"));
        game.Emit(new StepBegan(Step.Draw, P0));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        var asked = agent.Asked.Where(x => x.StartsWith("Pay 4 life")).ToList();
        Assert.Equal(2, asked.Count);
        Assert.All(asked, x => Assert.Equal("Pay 4 life to keep Island? If you don't, Island goes on top of your library.", x));
        Assert.DoesNotContain(agent.Asked, x => x.Contains("prevent"));
    }

    [Fact]
    public void Weathered_wayfarer_keeps_its_printed_text_beside_its_activation_limit()
    {
        var wayfarer = Cards.Named("Weathered Wayfarer");
        var ability = Assert.Single(wayfarer.Abilities.OfType<ActivatedAbility>());
        Assert.StartsWith("{W}, {T}: Search your library for a land card", Interpreter.Printed(ability.Effect));
    }

    [Fact]
    public void Lion_eye_diamond_keeps_its_printed_text_too()
    {
        var diamond = Cards.Named("Lion's Eye Diamond");
        var ability = Assert.Single(diamond.Abilities.OfType<ActivatedAbility>());
        Assert.Contains("Discard your hand", Interpreter.Printed(ability.Effect));
    }
}
