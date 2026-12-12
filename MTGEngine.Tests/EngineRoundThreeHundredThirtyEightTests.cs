using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and thirty-eight (override batch 227): Mindstorm Crown - Special CardsInYourHandAtTurnStart, the
/// hand now less what came into it this turn (draws, moves, creations) with what left it put back.
/// </summary>
public sealed class EngineRoundThreeHundredThirtyEightTests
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

    static void EmptyHand(Game game, PlayerId player)
    {
        foreach (var card in game.State.Player(player).Hand.ToList())
            game.MoveToZone(card, Zone.Graveyard);
    }

    static (Game Game, int Hand) Upkeep(bool emptyAtStart, bool emptyDuringUpkeep = false)
    {
        var game = Started();
        Put(game, Cards.Named("Mindstorm Crown"), 0);
        if (emptyAtStart)
            EmptyHand(game, P0);
        else
            Put(game, Creature("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        if (emptyDuringUpkeep)
            EmptyHand(game, P0);
        Settle(game);
        return (game, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void AnEmptyHandAtTheTurnsStartDraws()
    {
        var (game, hand) = Upkeep(emptyAtStart: true);

        Assert.Equal(1, hand);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    [Fact]
    public void ACardInHandAtTheTurnsStartDealsOneDamage()
    {
        var (game, _) = Upkeep(emptyAtStart: false);

        Assert.Equal(19, game.State.Player(P0).Life);
    }

    [Fact]
    public void EmptyingTheHandDuringUpkeepStillCountsWhatItHadAtTheStart()
    {
        var (game, hand) = Upkeep(emptyAtStart: false, emptyDuringUpkeep: true);

        Assert.Equal(0, hand);
        Assert.Equal(19, game.State.Player(P0).Life);
    }
}
