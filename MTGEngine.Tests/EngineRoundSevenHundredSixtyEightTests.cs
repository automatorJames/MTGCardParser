using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and sixty-eight: the intervening "if" checked as the ability triggers covers a first step whose result
/// the rest only acts on ("if there are seven or more cards in your graveyard, exile a card at random from your graveyard. You may play
/// that card this turn"): false, Tersa Lightshatter's attack trigger doesn't trigger.
/// </summary>
public sealed class EngineRoundSevenHundredSixtyEightTests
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

    static int Triggers(Game game, ObjectId source) =>
        game.Log.OfType<Triggered>().Count(x => x.Item.Source == source);

    // Its enters trigger aside: the ones since it attacked.
    static (Game Game, ObjectId Tersa, int Before) Attack(int graveyard)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var tersa = Put(game, Cards.Named("Tersa Lightshatter"), 0);
        for (var i = 0; i < graveyard; i++)
            Put(game, Creature($"Dead {i}", "{1}", 1, 1), 0, Zone.Graveyard);
        Settle(game);
        var before = Triggers(game, tersa);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [tersa]));
        Settle(game);
        return (game, tersa, before);
    }

    [Fact]
    public void TersaDoesntTriggerWithAThinGraveyard()
    {
        var (game, tersa, before) = Attack(6);

        Assert.Equal(0, Triggers(game, tersa) - before);
        Assert.Equal(6, game.State.Player(P0).Graveyard.Count);
    }

    [Fact]
    public void TersaExilesACardWithSevenInTheGraveyard()
    {
        var (game, tersa, before) = Attack(7);

        Assert.Equal(1, Triggers(game, tersa) - before);
        Assert.Equal(6, game.State.Player(P0).Graveyard.Count);
        Assert.Single(game.State.Player(P0).Exile);
    }
}
