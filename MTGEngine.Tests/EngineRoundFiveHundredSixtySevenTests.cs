using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and sixty-seven (override batch 455): Phyrexian Portal - the opponent splits your top ten into two piles;
/// you exile one and take a card from the other into your hand.
/// </summary>
public sealed class EngineRoundFiveHundredSixtySevenTests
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

    // The opponent's split: four cards in the first pile, six in the second.
    sealed class SplitAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets { Min: 0 } targets && targets.Candidates.Count == 10 ? DecisionResponse.Of(targets.Candidates.Take(4)) : new EagerAgent().Decide(state, decision);
    }

    sealed class SecondPileAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne { Prompt: "Choose a pile" } ? new DecisionResponse(1) : new EagerAgent().Decide(state, decision);
    }

    static Func<Zone, int> Ported(IDecisionMaker you)
    {
        var game = Started(you, new SplitAgent());
        var portal = Put(game, Cards.Named("Phyrexian Portal"), 0);
        var top = Enumerable.Range(0, 10).Select(i => Put(game, Creature($"Card {i}", "{1}", 1, 1, "Spirit"), 0, Zone.Library)).ToList();
        Settle(game);
        game.Emit(new ManaAdded(P0, Color.Black, 3));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == portal), P0);
        Settle(game);

        return zone => top.Count(x => game.State.Object(x).Zone == zone);
    }

    [Fact]
    public void ExileOnePileTutorFromTheOther()
    {
        var In = Ported(new EagerAgent());
        Assert.Equal(4, In(Zone.Exile));
        Assert.Equal(1, In(Zone.Hand));
        Assert.Equal(5, In(Zone.Library));
    }

    [Fact]
    public void OrTheBiggerPile()
    {
        var In = Ported(new SecondPileAgent());
        Assert.Equal(6, In(Zone.Exile));
        Assert.Equal(1, In(Zone.Hand));
        Assert.Equal(3, In(Zone.Library));
    }
}
