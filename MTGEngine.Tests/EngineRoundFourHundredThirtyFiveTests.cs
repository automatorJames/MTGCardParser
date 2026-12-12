using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and thirty-five (override batch 324): The Deck of Many Things - a d20 with the cards in your hand
/// subtracted, your hand discarded at 0 or less, the table read from the modified result.
/// </summary>
public sealed class EngineRoundFourHundredThirtyFiveTests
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

    // Activates the deck once in the first main phase, predicting the d20 from a copy of the game's random source.
    sealed class Roller(Func<Game> game) : IDecisionMaker
    {
        public ObjectId Deck;
        public int? Predicted;
        public int HandAtActivation;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction choose when Predicted is null && state.Step == Step.Main1 && choose.Options.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == Deck) is { } activate:
                    Predicted = game().Rng.Copy().Next(1, 21);
                    HandAtActivation = state.Player(choose.Player).Hand.Count;
                    return DecisionResponse.Choose(choose.Options.IndexOf(activate));
                case ChooseAttackers:
                    return DecisionResponse.Of(ImmutableList<ObjectId>.Empty);
                case ChooseBlockers:
                    return new DecisionResponse(Blocks: []);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    // Your hand: that many cards, and whatever the turn draws.
    static (Game Game, Roller Roller) Rolled(int hand)
    {
        Game game = null;
        var you = new Roller(() => game);
        game = Started(you, new PassiveAgent());
        you.Deck = Put(game, Cards.Named("The Deck of Many Things"), 0);
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Island"), 0);
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library, P0, position: 0);
        for (var i = 0; i < hand; i++)
            Put(game, Creature("Squire", "{W}", 1, 2), 0, Zone.Hand);
        Settle(game);
        game.PlayTurn(P0);
        return (game, you);
    }

    [Fact]
    public void ABigHandIsDiscarded()
    {
        var (game, roller) = Rolled(hand: 21);

        Assert.NotNull(roller.Predicted);
        Assert.True(roller.HandAtActivation >= 21);
        Assert.Equal(roller.Predicted - roller.HandAtActivation, game.LastDieRoll);
        Assert.Empty(game.State.Player(P0).Hand);
    }

    [Fact]
    public void TheResultIsTheRollLessTheHand()
    {
        var (game, roller) = Rolled(hand: 5);

        Assert.Equal(roller.Predicted - roller.HandAtActivation, game.LastDieRoll);
        if (game.LastDieRoll > 0)
            Assert.NotEmpty(game.State.Player(P0).Hand);
    }

    [Fact]
    public void ASmallHandsRollStands()
    {
        var (game, roller) = Rolled(hand: 0);

        Assert.Equal(roller.Predicted - roller.HandAtActivation, game.LastDieRoll);
        Assert.True(game.LastDieRoll > 0);
        Assert.DoesNotContain(game.State.Player(P0).Graveyard, id => game.State.Object(id).Card.Name == "Squire");
    }
}
