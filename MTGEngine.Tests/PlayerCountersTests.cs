using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// A player's counters other than poison and energy (experience, rad): getting them, counting them, conditions on them,
/// losing them, proliferating them, and rad counters milling at the beginning of the precombat main phase.
/// </summary>
public sealed class PlayerCountersTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static Game Started(string theirLibrary = null)
    {
        var mine = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var theirs = theirLibrary is null ? mine : Cards.DeckOf("B", (Cards.Named(theirLibrary), 30));
        var game = GameExtensions.Started(mine, theirs, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static EffectContext Context(Game game) =>
        new(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    static Effect Get(PlayerKind who, string kind, int count) =>
        new PutCounters(new PlayerSelector(who), new CounterSpec(kind, new Fixed(count)));

    [Fact]
    public void You_get_an_experience_counter_and_it_counts()
    {
        var game = Started();
        Interpreter.Execute(Get(PlayerKind.You, "experience", 1), Context(game));
        Interpreter.Execute(Get(PlayerKind.You, "experience", 2), Context(game));

        Assert.Equal(3, game.State.Player(P0).CountersOf("experience"));
        var counted = new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term("Counter", "ObjectKind")], Qualifiers: [new Qualifier("experience", Vocabulary: "CounterKind")], Controller: new Controlled(new PlayerSelector(PlayerKind.You), "Has"))));
        Assert.Equal(3, Quantities.Evaluate(counted, Context(game)));
        var threeOrMore = new HasCountersCondition(new PlayerSelector(PlayerKind.You), new CounterSpec("experience", new Bound(new Fixed(3), Comparison.GreaterOrEqual)));
        Assert.True(Conditions.Evaluate(threeOrMore, Context(game)));
    }

    [Fact]
    public void Proliferate_and_losing_all_rad_counters()
    {
        var game = Started();
        Interpreter.Execute(Get(PlayerKind.EachOpponent, "rad", 2), Context(game));
        var has = new HasCountersCondition(new PlayerSelector(PlayerKind.AnyOpponent), new CounterSpec("rad", new Fixed(1)));
        Assert.True(Conditions.Evaluate(has, Context(game)));

        game.Emit(new PlayerCountersChanged(P1, "rad", 1));
        Assert.Equal(3, game.State.Player(P1).CountersOf("rad"));

        Interpreter.Execute(new RemoveCounters(new PlayerSelector(PlayerKind.EachOpponent), new CounterSpec("rad", new Special("All"))), Context(game));
        Assert.Equal(0, game.State.Player(P1).CountersOf("rad"));
        Assert.False(Conditions.Evaluate(has, Context(game)));
    }

    [Fact]
    public void Rad_counters_mill_and_cost_life_for_each_nonland_card()
    {
        var game = Started("Grizzly Bears");
        game.Emit(new PlayerCountersChanged(P1, "rad", 3));
        var graveyard = game.State.Player(P1).Graveyard.Count;

        game.PlayTurn(P1);

        Assert.Equal(graveyard + 3, game.State.Player(P1).Graveyard.Count);
        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(0, game.State.Player(P1).CountersOf("rad"));
    }

    [Fact]
    public void Rad_counters_stay_for_milled_lands()
    {
        var game = Started();
        game.Emit(new PlayerCountersChanged(P1, "rad", 2));

        game.PlayTurn(P1);

        Assert.Equal(20, game.State.Player(P1).Life);
        Assert.Equal(2, game.State.Player(P1).CountersOf("rad"));
    }
}
