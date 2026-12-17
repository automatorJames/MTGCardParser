namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and twenty-one, rules bugs from harness playtests: Standstill ("when a player casts a spell")
/// triggered on a land played; Lat-Nam's Legacy cast with nothing else in hand still drew two cards next upkeep.
/// </summary>
public sealed class EngineRoundNineHundredTwentyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            YesNo => new DecisionResponse(Yes: true),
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

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void Standstill_doesnt_trigger_on_a_land_played()
    {
        var game = Started();
        var standstill = Put(game, Cards.Named("Standstill"), P1);
        Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(standstill).Zone);
        Assert.Empty(game.State.Player(P0).Hand);
    }

    [Fact]
    public void Standstill_triggers_on_a_spell_cast()
    {
        var game = Started();
        var standstill = Put(game, Cards.Named("Standstill"), P1);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}", 2, 2), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Take(new CastSpell(bear), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(standstill).Zone);
        Assert.Equal(3, game.State.Player(P1).Hand.Count);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    public void Lat_nams_legacy_draws_next_upkeep_only_if_a_card_was_shuffled(bool other, int drawn)
    {
        var game = Started();
        var legacy = Put(game, Cards.Named("Lat-Nam's Legacy"), P0, Zone.Hand);
        if (other)
            Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        game.Take(new CastSpell(legacy), P0);
        game.ResolveStack();
        Assert.Empty(game.State.Player(P0).Hand);
        Assert.Equal(drawn > 0 ? 1 : 0, game.State.DelayedTriggers.Count);
    }
    // An unpaid echo sacrifices the creature, and no echo-paid counter follows it to the graveyard.
    [Fact]
    public void An_unpaid_echo_marks_nothing()
    {
        var game = Started();
        var granger = Put(game, Cards.Named("Yavimaya Granger"), P0);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        var mark = game.Log.Count;
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(granger).Zone);
        Assert.DoesNotContain(game.Log.Skip(mark), e => e is CountersChanged { Kind: "echo-paid" });
    }
}
