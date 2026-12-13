using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and thirty (override batch 616): Avatar Aang - whenever you waterbend, earthbend, firebend or airbend, draw a
/// card, then transform it once you've done all four this turn (a PlayerEvent "Bends" trigger; firebending and paid waterbend costs now
/// emit KeywordActionTaken; History reads each bend this turn); Aang, Master of Elements may transform back each upkeep for its reward.
/// </summary>
public sealed class EngineRoundSevenHundredThirtyTests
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

    static (Game Game, ObjectId Aang) Setup(IDecisionMaker first = null)
    {
        var game = Started(first ?? new EagerAgent(), new PassiveAgent());
        var aang = Put(game, Cards.Named("Avatar Aang // Aang, Master of Elements"), 0);
        Settle(game);
        return (game, aang);
    }

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static void Bend(Game game, string keyword, PlayerId player)
    {
        game.Emit(new KeywordActionTaken(keyword, player));
        Settle(game);
    }

    [Fact]
    public void BendingDrawsACard()
    {
        var (game, aang) = Setup();
        var before = Hand(game, P0);

        Bend(game, "Earthbend", P0);

        Assert.Equal(before + 1, Hand(game, P0));
        Assert.False(game.State.Object(aang).Transformed);
    }

    [Fact]
    public void AnOpponentBendingDoesNothing()
    {
        var (game, _) = Setup();
        var before = Hand(game, P0);

        Bend(game, "Airbend", P1);

        Assert.Equal(before, Hand(game, P0));
    }

    [Fact]
    public void AllFourTransformIt()
    {
        var (game, aang) = Setup();
        var before = Hand(game, P0);

        Bend(game, "Waterbend", P0);
        Bend(game, "Earthbend", P0);
        Bend(game, "Airbend", P0);
        Assert.False(game.State.Object(aang).Transformed);
        Bend(game, "Firebend", P0);

        Assert.True(game.State.Object(aang).Transformed);
        Assert.Equal(before + 4, Hand(game, P0));
    }

    [Fact]
    public void TheSameBendTwiceIsNotAllFour()
    {
        var (game, aang) = Setup();

        foreach (var keyword in new[] { "Waterbend", "Earthbend", "Airbend", "Airbend" })
            Bend(game, keyword, P0);

        Assert.False(game.State.Object(aang).Transformed);
    }

    [Fact]
    public void FirebendingIsFirebending()
    {
        var (game, aang) = Setup();
        var before = Hand(game, P0);

        game.Emit(new AttackersDeclared(P0, [aang]));
        Settle(game);

        Assert.Contains(game.Log.OfType<KeywordActionTaken>(), x => x is { Keyword: "Firebend", Player: var p } && p == P0);
        Assert.Equal(before + 1, Hand(game, P0));
    }

    [Fact]
    public void PayingAWaterbendCostIsWaterbending()
    {
        var (game, _) = Setup();
        var koi = Put(game, Cards.Named("Giant Koi"), 0);
        foreach (var land in new[] { "Island", "Island", "Island" })
            Put(game, Cards.Basic(land), 0);
        Settle(game);
        var before = Hand(game, P0);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == koi), P0);
        Settle(game);

        Assert.Contains(game.Log.OfType<KeywordActionTaken>(), x => x is { Keyword: "Waterbend", Player: var p } && p == P0);
        Assert.Equal(before + 1, Hand(game, P0));
    }

    [Fact]
    public void MasterOfElementsTransformsBackForItsReward()
    {
        var (game, aang) = Setup(new EagerAgent(yesNo: _ => true));
        game.Emit(new Transformed(aang));
        var hand = Hand(game, P0);
        var life = (game.State.Player(P0).Life, game.State.Player(P1).Life);

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.False(game.State.Object(aang).Transformed);
        Assert.Equal(hand + 4, Hand(game, P0));
        Assert.Equal((life.Item1 + 4, life.Item2 - 4), (game.State.Player(P0).Life, game.State.Player(P1).Life));
        Assert.Equal(4, game.State.Object(aang).CountersOf("+1/+1"));
    }

    [Fact]
    public void DecliningTheTransformGivesNothing()
    {
        var (game, aang) = Setup(new EagerAgent(yesNo: _ => false));
        game.Emit(new Transformed(aang));
        var hand = Hand(game, P0);

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.True(game.State.Object(aang).Transformed);
        Assert.Equal(hand, Hand(game, P0));
    }
}
