namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and twenty-seven, from harness playtests: Portent's delayed draw offered for ordering "for
/// Chain of Vapor" (the card it had moved, by then in a hand); Daze paid for with no word in the log.
/// </summary>
public sealed class EngineRoundNineHundredTwentySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(bool pays) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            YesNo => new DecisionResponse(Yes: pays),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(bool pays = true)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(pays), new Agent(pays), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_counter_unless_paid_says_whether_it_was_paid(bool pays)
    {
        var game = Started(pays);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}", 2, 2), P0, Zone.Hand);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Island"), P0);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Take(new CastSpell(bear), P0);
        var leak = Put(game, Cards.Named("Mana Leak"), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Blue, 2));
        game.Take(new CastSpell(leak), P1);
        var mark = game.Log.Count;
        game.ResolveStack();
        var said = Assert.Single(game.Log.Skip(mark).OfType<UnlessPaidDecided>());
        Assert.Equal(P0, said.Player);
        Assert.Equal(pays, said.Paid);
        Assert.Equal("{3}", said.Cost);
        Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void A_delayed_trigger_isnt_offered_for_a_card_in_a_hand()
    {
        var game = Started();
        var portent = Put(game, Cards.Named("Portent"), P0, Zone.Graveyard);
        var chain = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}", 2, 2), P0);
        var source = game.State.Object(portent)!;
        var delayed = new DelayedTrigger(1, null, null, P0, portent, null, null);
        var inHand = new PendingTrigger(source, null, TargetRef.Of(chain), P0, delayed);
        Assert.Equal("Portent (delayed trigger)", game.DescribeTrigger(inHand, [inHand]));
        // On the battlefield, or for a player, it still says whom it's for.
        var onBattlefield = inHand with { Subject = TargetRef.Of(bear) };
        Assert.Equal("Portent (delayed trigger), for Bear", game.DescribeTrigger(onBattlefield, [onBattlefield]));
        var forPlayer = inHand with { Subject = TargetRef.Of(P1) };
        Assert.EndsWith($", for {game.State.Player(P1).Name}", game.DescribeTrigger(forPlayer, [forPlayer]));
    }
}
