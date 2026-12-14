using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and sixty-one: "whenever you discard a card, exile that card from your graveyard" (Necropotence, Bag of
/// Holding, Tinybones): the trigger's subject is the player, so "that card" found nothing; the discarded card now goes with the
/// trigger (EffectContext.EventObjects) and is what "that card" and "it" name, while "that player" stays the player.
/// </summary>
public sealed class EngineRoundSevenHundredSixtyOneTests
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

    static (Game Game, ObjectId Card) Discarding(string card, int holder, int discarder)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named(card), holder);
        var discarded = Put(game, Creature("Spare", "{4}", 4, 4), discarder, Zone.Hand);
        Settle(game);
        game.Discard(new PlayerId(discarder), discarded);
        Settle(game);
        return (game, discarded);
    }

    [Fact]
    public void NecropotenceExilesTheDiscardedCard()
    {
        var (game, card) = Discarding("Necropotence", 0, 0);

        Assert.Equal(Zone.Exile, game.State.Object(card).Zone);
    }

    [Fact]
    public void BagOfHoldingExilesTheDiscardedCard()
    {
        var (game, card) = Discarding("Bag of Holding", 0, 0);

        Assert.Equal(Zone.Exile, game.State.Object(card).Zone);
    }

    [Fact]
    public void TinybonesExilesWhatTheOpponentDiscardsWithAStashCounter()
    {
        var (game, card) = Discarding("Tinybones, Bauble Burglar", 0, 1);

        Assert.Equal(Zone.Exile, game.State.Object(card).Zone);
        Assert.Equal(1, game.State.Object(card).CountersOf("stash"));
    }

    [Fact]
    public void TinybonesIgnoresWhatYouDiscard()
    {
        var (game, card) = Discarding("Tinybones, Bauble Burglar", 0, 0);

        Assert.Equal(Zone.Graveyard, game.State.Object(card).Zone);
    }

    [Fact]
    public void MegrimStillHurtsThePlayerWhoDiscarded()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Megrim"), 0);
        var discarded = Put(game, Creature("Spare", "{4}", 4, 4), 1, Zone.Hand);
        Settle(game);
        var life = game.State.Player(P1).Life;

        game.Discard(P1, discarded);
        Settle(game);

        Assert.Equal(life - 2, game.State.Player(P1).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(discarded).Zone);
    }
}
