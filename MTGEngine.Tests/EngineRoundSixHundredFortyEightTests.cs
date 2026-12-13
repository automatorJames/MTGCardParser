using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and forty-eight (override batch 536): life bidding (BidLife) - Pain's Reward, Illicit Auction and Mages' Contest.
/// You open the bidding, players in turn may top the high bid until it stands; the high bidder pays it and gets what was bid for.
/// </summary>
public sealed class EngineRoundSixHundredFortyEightTests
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

    // Bids the least it can, up to a limit; opens at Opening.
    sealed class Bidder(int limit, int opening = 0) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when q.Prompt.StartsWith("Top the high bid of ") => new DecisionResponse(Yes: int.Parse(q.Prompt.Split(' ')[5]) + 1 <= limit),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when asked.Prompt == "Start the bidding at" => new DecisionResponse(Number: opening),
                ChooseNumber asked => new DecisionResponse(Number: asked.Min),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(3, false)]
    public void PainsRewardGoesToTheHighBidder(int limit, bool youWin)
    {
        var game = Started(new Bidder(limit, opening: 3), new Bidder(4));
        Put(game, Cards.Basic("Swamp"), 0);
        Put(game, Cards.Basic("Swamp"), 0);
        Put(game, Cards.Basic("Swamp"), 0);
        var reward = Put(game, Cards.Named("Pain's Reward"), 0, Zone.Hand);
        for (var i = 0; i < 8; i++)
        {
            Put(game, Cards.Basic("Plains"), 0, Zone.Library);
            Put(game, Cards.Basic("Plains"), 1, Zone.Library);
        }
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        var (life0, life1) = (game.State.Player(P0).Life, game.State.Player(P1).Life);
        var (hand0, hand1) = (game.State.Player(P0).Hand.Count - 1, game.State.Player(P1).Hand.Count);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == reward), P0);
        Settle(game);

        // 3, topped to 4 by the other, then 5 by you if you will; the other won't go to 5.
        Assert.Equal(youWin ? life0 - 5 : life0, game.State.Player(P0).Life);
        Assert.Equal(youWin ? life1 : life1 - 4, game.State.Player(P1).Life);
        Assert.Equal(youWin ? hand0 + 4 : hand0, game.State.Player(P0).Hand.Count);
        Assert.Equal(youWin ? hand1 : hand1 + 4, game.State.Player(P1).Hand.Count);
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(1, false)]
    public void IllicitAuctionGivesTheCreatureToTheHighBidder(int limit, bool youWin)
    {
        var game = Started(new Bidder(limit), new Bidder(1));
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var auction = Put(game, Cards.Named("Illicit Auction"), 0, Zone.Hand);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        var (life0, life1) = (game.State.Player(P0).Life, game.State.Player(P1).Life);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == auction), P0);
        Settle(game);

        // 0, topped to 1, then 2 by you if you will.
        Assert.Equal(youWin ? P0 : P1, game.State.Object(bear).Controller);
        Assert.Equal(youWin ? life0 - 2 : life0, game.State.Player(P0).Life);
        Assert.Equal(youWin ? life1 : life1 - 1, game.State.Player(P1).Life);
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(1, false)]
    public void MagesContestCountersWhenYouWin(int limit, bool youWin)
    {
        var game = Started(new Bidder(limit), new Bidder(3));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var contest = Put(game, Cards.Named("Mages' Contest"), 0, Zone.Hand);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Island"), 1);
        var divination = Put(game, Cards.Named("Divination"), 1, Zone.Hand);
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var (life0, life1) = (game.State.Player(P0).Life, game.State.Player(P1).Life);

        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == divination), P1);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == contest), P0);
        Settle(game);

        // You open at 1; the other tops to 2, you to 3, which the other (up to 3) won't top.
        Assert.Equal(youWin ? life0 - 3 : life0, game.State.Player(P0).Life);
        Assert.Equal(youWin ? life1 : life1 - 2, game.State.Player(P1).Life);
        Assert.Equal(youWin, game.Log.OfType<ZoneMoved>().Any(x => x.Object == divination && x.From == Zone.Stack) && !game.Log.OfType<Drew>().Any(x => x.Player == P1));
    }
}
