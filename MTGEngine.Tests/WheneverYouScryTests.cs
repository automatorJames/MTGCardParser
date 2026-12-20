using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Whenever you scry, … for each card looked at while scrying this way" and "… where x is the number of cards looked at while
/// scrying this way": the cards the scry looked at, at the top and the bottom together.
/// </summary>
public sealed class WheneverYouScryTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Bear(string name) => Cards.Basic("Forest") with { Name = name, Types = ["Creature"], Subtypes = [], Power = 2, Toughness = 2 };

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    /// <summary>P0 scries <paramref name="top"/> cards kept on top and <paramref name="bottom"/> put on the bottom.</summary>
    static void Scry(Game game, int top, int bottom)
    {
        var library = game.P0().Library;
        game.Emit(new Scryed(P0, [.. library.Take(top)], [.. library.Skip(top).Take(bottom)]));
        Settle(game);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 2)]
    public void Celeborn_grows_for_each_card_looked_at(int top, int bottom)
    {
        var game = Started();
        var celeborn = Put(game, Cards.Named("Celeborn the Wise"), 0);
        var before = Characteristics.Of(game.State, game.State.Object(celeborn)).Power;

        Scry(game, top, bottom);

        Assert.Equal(before + top + bottom, Characteristics.Of(game.State, game.State.Object(celeborn)).Power);
    }

    [Fact]
    public void Elrond_puts_counters_on_up_to_as_many_creatures_as_cards_looked_at()
    {
        var game = Started();
        Put(game, Cards.Named("Elrond, Master of Healing"), 0);
        var bears = Enumerable.Range(0, 3).Select(i => Put(game, Bear($"Bear {i}"), 0)).ToList();

        Scry(game, 2, 0);

        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.CountersOf("+1/+1") > 0));
    }

    [Fact]
    public void The_mariner_taps_as_many_permanents_as_cards_looked_at()
    {
        var game = Started();
        Put(game, Cards.Named("Elvish Mariner"), 0);
        foreach (var i in Enumerable.Range(0, 3))
            Put(game, Bear($"Their Bear {i}"), 1);

        Scry(game, 0, 2);

        Assert.Equal(2, game.BattlefieldOf(0).Concat(game.BattlefieldOf(1)).Count(x => x.Tapped));
    }

    [Fact]
    public void Elminster_discounts_the_next_instant_or_sorcery_by_the_cards_looked_at()
    {
        var game = Started();
        Put(game, Cards.Named("Elminster"), 0);

        Scry(game, 2, 1);

        var change = Assert.Single(game.State.CostChangeList);
        Assert.Equal(3, change.X);
    }

    [Fact]
    public void A_surveil_isnt_a_scry()
    {
        var game = Started();
        var celeborn = Put(game, Cards.Named("Celeborn the Wise"), 0);
        var before = Characteristics.Of(game.State, game.State.Object(celeborn)).Power;
        game.Emit(new Scryed(P0, [.. game.P0().Library.Take(2)], [], Surveil: true));
        Settle(game);

        Assert.Equal(before, Characteristics.Of(game.State, game.State.Object(celeborn)).Power);
    }
}
