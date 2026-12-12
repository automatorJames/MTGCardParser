using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and eighty-two (override batch 371): Liar's Pendulum - name a card; the target opponent guesses whether a card
/// with that name is in your hand; you may reveal your hand, and if you do and they guessed wrong, you draw a card.
/// </summary>
public sealed class EngineRoundFourHundredEightyTwoTests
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

    // Names the given card and answers whether to reveal.
    sealed class NamingAgent(string name, bool reveal) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne one => new DecisionResponse(Math.Max(0, one.Options.IndexOf(name))),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(1)),
                YesNo => new DecisionResponse(Yes: reveal),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, int Hand) Swing(bool guessesItIsThere, bool reveal)
    {
        var game = Started(new NamingAgent("Lightning Bolt", reveal), new EagerAgent(_ => guessesItIsThere));
        var pendulum = Put(game, Cards.Named("Liar's Pendulum"), 0);
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        var hand = game.State.Player(P0).Hand.Count;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == pendulum), P0);
        Settle(game);
        return (game, hand);
    }

    [Fact]
    public void AWrongGuessAndARevealDraws()
    {
        var (game, hand) = Swing(guessesItIsThere: false, reveal: true);

        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void ARightGuessDoesnt()
    {
        var (game, hand) = Swing(guessesItIsThere: true, reveal: true);

        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void NorAWrongGuessUnrevealed()
    {
        var (game, hand) = Swing(guessesItIsThere: false, reveal: false);

        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
    }
}
