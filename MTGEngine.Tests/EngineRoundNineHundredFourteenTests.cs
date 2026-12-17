namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and fourteen, from a harness playtest: payment runs mana through filters ("{1}, {t}: add
/// {w}{u}", Skycloud Expanse) when the sources alone can't pay. An Island and Skycloud Expanse pay {W}{U}, or an X of 2
/// for Decree of Justice's cycling trigger, where before only the Island counted.
/// </summary>
public sealed class EngineRoundNineHundredFourteenTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent : IDecisionMaker
    {
        public int? MostX;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseNumber number)
            {
                MostX = number.Max;
                return new DecisionResponse(Number: number.Max);
            }
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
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

    static Game Started(Agent agent = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), agent ?? new Agent(), new Agent(), 0);
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static bool Castable(Game game, ObjectId spell) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell);

    [Fact]
    public void An_island_and_skycloud_expanse_pay_white_and_blue()
    {
        var game = Started();
        var island = Put(game, Cards.Basic("Island"));
        var expanse = Put(game, Cards.Named("Skycloud Expanse"));
        var spell = Put(game, Cards.Vanilla("Spell", "{W}{U}", 2, 2), Zone.Hand);
        Assert.True(Castable(game, spell));
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.True(game.State.Object(island).Tapped);
        Assert.True(game.State.Object(expanse).Tapped);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void Skycloud_expanse_alone_pays_nothing()
    {
        var game = Started();
        Put(game, Cards.Named("Skycloud Expanse"));
        var spell = Put(game, Cards.Vanilla("Spell", "{W}", 1, 1), Zone.Hand);
        Assert.False(Castable(game, spell));
    }

    [Fact]
    public void Skycloud_expanse_stays_untapped_when_islands_pay()
    {
        var game = Started();
        Put(game, Cards.Basic("Island"));
        Put(game, Cards.Basic("Island"));
        var expanse = Put(game, Cards.Named("Skycloud Expanse"));
        var spell = Put(game, Cards.Vanilla("Spell", "{1}{U}", 2, 2), Zone.Hand);
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.False(game.State.Object(expanse).Tapped);
    }

    [Fact]
    public void The_most_x_counts_the_filters_extra_mana()
    {
        var game = Started();
        Put(game, Cards.Basic("Island"));
        Put(game, Cards.Named("Skycloud Expanse"));
        Assert.Equal(2, ManaPayment.MaxX(game.State, P0, ManaCost.Parse("{X}")));
    }

    [Fact]
    public void Decree_of_justice_cycled_with_an_island_and_skycloud_left_makes_two_soldiers()
    {
        var agent = new Agent();
        var game = Started(agent);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Plains"));
        Put(game, Cards.Basic("Island"));
        Put(game, Cards.Named("Skycloud Expanse"));
        var decree = Put(game, Cards.Named("Decree of Justice"), Zone.Hand);
        var cycle = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == decree);
        game.Take(cycle, P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        Assert.Equal(2, agent.MostX);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.IsToken));
    }
}
