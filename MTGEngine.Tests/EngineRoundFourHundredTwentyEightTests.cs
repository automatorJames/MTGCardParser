using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and twenty-eight (override batch 317): Doom Foretold - each upkeep, that player sacrifices a nonland,
/// nontoken permanent; one who can't discards and loses 2 life, you draw, gain 2 life, make a 2/2 knight and sacrifice it.
/// </summary>
public sealed class EngineRoundFourHundredTwentyEightTests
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

    sealed class Plain : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                ChooseAttackers => DecisionResponse.Of(ImmutableList<ObjectId>.Empty),
                ChooseBlockers => new DecisionResponse(Blocks: []),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, ObjectId Doom, ObjectId Bear, int MyHand) TheirUpkeep(bool theyHavePermanent)
    {
        var agent = new Plain();
        var game = Started(agent, agent);
        var doom = Put(game, Cards.Named("Doom Foretold"), 0);
        var bear = theyHavePermanent ? Put(game, Creature("Bear", "{1}{G}", 2, 2), 1) : default;
        Put(game, Cards.Basic("Plains"), 1);
        Put(game, Creature("Squire", "{W}", 1, 2), 1, Zone.Hand);
        Settle(game);
        var hand = game.State.Player(P0).Hand.Count;
        game.PlayTurn(P1);
        return (game, doom, bear, hand);
    }

    [Fact]
    public void TheySacrificeANonlandNontokenPermanent()
    {
        var (game, doom, bear, _) = TheirUpkeep(theyHavePermanent: true);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(doom).Zone);
        Assert.Equal(20, game.State.Player(P1).Life);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    [Fact]
    public void OneWhoCantPaysAndItGoes()
    {
        var (game, doom, _, hand) = TheirUpkeep(theyHavePermanent: false);

        Assert.Equal(18, game.State.Player(P1).Life);
        Assert.Equal(22, game.State.Player(P0).Life);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
        Assert.Contains(game.State.Battlefield, x => x.Controller == P0 && x.Card.Subtypes.Contains("Knight"));
        Assert.Equal(Zone.Graveyard, game.State.Object(doom).Zone);
        Assert.Contains(game.Log.OfType<ZoneMoved>(), x => x.From == Zone.Hand && x.To == Zone.Graveyard && game.State.Object(x.Object)?.Owner == P1);
    }
}
