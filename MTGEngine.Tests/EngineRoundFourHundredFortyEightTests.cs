using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and forty-eight (override batch 337): Eluge, the Shoreless Sea - the first instant or sorcery each turn costs
/// {U} (or {1}) less per flooded land - with colored cost reductions taking generic mana when the color is missing, unless (Edgewalker,
/// Ragemonger, Bard Class) they reduce only colored mana.
/// </summary>
public sealed class EngineRoundFourHundredFortyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    static ManaCost CostOf(Game game, ObjectId id) => game.CostToCast(game.State.Object(id), P0, game.State.Object(id).Card.ManaCost, null);

    static Game Flooded(int lands)
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        Put(game, Cards.Named("Eluge, the Shoreless Sea"), 0);
        for (var i = 0; i < lands; i++)
            game.Emit(new CountersChanged(Put(game, Cards.Basic("Island"), 0), "flood", 1));
        Settle(game);
        return game;
    }

    // {2}{U} less {U}{U}: the blue, then one generic.
    [Fact]
    public void BlueThenGeneric() => Assert.Equal(ManaCost.Parse("{1}").ToString(), (CostOfIn(2, "Divination")).ToString());

    static ManaCost CostOfIn(int lands, string card)
    {
        var game = Flooded(lands);
        return CostOf(game, Put(game, Cards.Named(card), 0, Zone.Hand));
    }

    [Fact]
    public void BothBlues() => Assert.Equal(0, CostOfIn(2, "Counterspell").ManaValue);

    // {R} has no blue and no generic to take.
    [Fact]
    public void RedStaysRed() => Assert.Equal(ManaCost.Parse("{R}").ToString(), (CostOfIn(2, "Lightning Bolt")).ToString());

    [Fact]
    public void UnfloodedFullPrice() => Assert.Equal(ManaCost.Parse("{2}{U}").ToString(), (CostOfIn(0, "Divination")).ToString());

    [Fact]
    public void OnlyTheFirstEachTurn()
    {
        var game = Flooded(2);
        Put(game, Cards.Basic("Mountain"), 0);
        Settle(game);
        Cast(game, Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand));

        Assert.Equal(ManaCost.Parse("{2}{U}").ToString(), (CostOf(game, Put(game, Cards.Named("Divination"), 0, Zone.Hand))).ToString());
    }

    // "This effect reduces only the amount of colored mana you pay": {W}{B} less takes {W} of {3}{W} but no generic for the {B}.
    [Theory]
    [InlineData("Edgewalker", "Cleric", "{3}{W}", "{3}")]
    [InlineData("Ragemonger", "Minotaur", "{3}{R}", "{3}")]
    [InlineData("Edgewalker", "Cleric", "{3}{W}{B}", "{3}")]
    public void ColoredOnly(string lord, string type, string cost, string expected)
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        Put(game, Cards.Named(lord), 0);
        Settle(game);

        Assert.Equal(ManaCost.Parse(expected).ToString(), (CostOf(game, Put(game, Creature("Follower", cost, 2, 2, type), 0, Zone.Hand))).ToString());
    }

    [Fact]
    public void BardClassLegendaryColoredOnly()
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        var bard = Put(game, Cards.Named("Bard Class"), 0);
        // The reduction is its level-2 ability.
        game.Emit(new CountersChanged(bard, "class-level", 1));
        Settle(game);

        var legend = Creature("Hero", "{4}{G}", 2, 2) with { Supertypes = ["Legendary"] };
        Assert.Equal(ManaCost.Parse("{4}").ToString(), (CostOf(game, Put(game, legend, 0, Zone.Hand))).ToString());
    }
}
