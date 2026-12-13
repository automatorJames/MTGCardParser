using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and five (override batch 493): Memory Vessel - each player exiles seven, may play those, and can't play from
/// hand until your next turn.
/// </summary>
public sealed class EngineRoundSixHundredFiveTests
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

    sealed record Setup(Game Game, ObjectId MyExiled, ObjectId MyHand, ObjectId TheirExiled, ObjectId TheirHand);

    static Setup Activated()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var vessel = Put(game, Cards.Named("Memory Vessel"), 0);
        var myExiled = Put(game, Cards.Basic("Plains"), 0, Zone.Library);
        var myHand = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        var theirExiled = Put(game, Cards.Basic("Mountain"), 1, Zone.Library);
        var theirHand = Put(game, Cards.Basic("Swamp"), 1, Zone.Hand);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == vessel), P0);
        Settle(game);
        return new(game, myExiled, myHand, theirExiled, theirHand);
    }

    static bool CanPlay(Game game, PlayerId player, ObjectId land) => game.LegalActions(player).OfType<PlayLand>().Any(x => x.Card == land);

    [Fact]
    public void YouPlayYourExiledCardsNotYourHand()
    {
        var s = Activated();
        Assert.Equal(Zone.Exile, s.Game.State.Object(s.MyExiled).Zone);

        Assert.True(CanPlay(s.Game, P0, s.MyExiled));
        Assert.False(CanPlay(s.Game, P0, s.MyHand));
        Assert.False(CanPlay(s.Game, P0, s.TheirExiled));
    }

    [Fact]
    public void TheyPlayTheirsOnTheirTurn()
    {
        var s = Activated();
        s.Game.Emit(new TurnBegan(s.Game.State.Turn + 1, P1));
        s.Game.Emit(new StepBegan(Step.Main1, P1));

        Assert.True(CanPlay(s.Game, P1, s.TheirExiled));
        Assert.False(CanPlay(s.Game, P1, s.TheirHand));
    }

    [Fact]
    public void YourNextTurnRestoresTheHand()
    {
        var s = Activated();
        s.Game.PlayTurn(P1);
        s.Game.PlayTurn(P0);
        s.Game.Emit(new TurnBegan(s.Game.State.Turn + 1, P1));
        s.Game.Emit(new StepBegan(Step.Main1, P1));

        Assert.True(CanPlay(s.Game, P1, s.TheirHand));
    }

    [Fact]
    public void ExperimentalFrenzyBarsTheHandNowToo()
    {
        // "You can't play lands or cast spells from your hand": the restriction's zone read against where the card is.
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Experimental Frenzy"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        Assert.False(CanPlay(game, P0, forest));
    }
}
