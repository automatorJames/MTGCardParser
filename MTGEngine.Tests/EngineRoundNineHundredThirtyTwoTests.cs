using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and thirty-two, from harness playtests (bot misplays): Wild Mongrel discarding cards to pump
/// itself out of combat; Putrid Imp discarding for flying with no blocker to evade, and again with flying; Forsaken City's
/// upkeep exiling the only land from hand.
/// </summary>
public sealed class EngineRoundNineHundredThirtyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public ObjectId? Target;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when Target is { } aim && targets.Candidates.Contains(TargetRef.Of(aim)) => DecisionResponse.Of([TargetRef.Of(aim)]),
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first ?? new Agent(), second ?? new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ActivateAbility Activation(Game game, ObjectId source) =>
        game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source);

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Wild_mongrel_discards_to_pump_only_in_a_fight(bool attacking, bool pointless)
    {
        var game = Started();
        var mongrel = Put(game, Cards.Named("Wild Mongrel"), P0);
        Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        var action = Activation(game, mongrel);
        var state = attacking ? game.State.WithObject(game.State.Object(mongrel) with { Attacking = true }) : game.State;
        Assert.Equal(pointless, Restraint.Pointless(state, P0, action));
    }

    [Fact]
    public void Wild_mongrel_pumps_in_answer_to_a_spell_aimed_at_it()
    {
        var them = new Agent();
        var game = Started(second: them);
        var mongrel = Put(game, Cards.Named("Wild Mongrel"), P0);
        them.Target = mongrel;
        Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        Put(game, Cards.Basic("Mountain"), P1);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Assert.Contains(game.State.Stack, x => x.Targets.Any(t => t.Object == mongrel));
        Assert.False(Restraint.Pointless(game.State, P0, Activation(game, mongrel)));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    public void Putrid_imp_discards_for_flying_only_past_an_untapped_blocker(bool blockerTapped, bool alreadyFlying, bool pointless)
    {
        var game = Started();
        var imp = Put(game, Cards.Named("Putrid Imp"), P0);
        Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        Put(game, Cards.Basic("Swamp"), P0, Zone.Hand);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P1);
        if (blockerTapped)
            game.Emit(new Tapped(bear));
        if (alreadyFlying)
        {
            game.Take(Activation(game, imp), P0);
            game.ResolveStack();
        }
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, Activation(game, imp)));
    }

    [Fact]
    public void Forsaken_city_exiles_a_spell_rather_than_the_only_land()
    {
        var game = Started(new HeuristicAgent(1, yesChance: 1));
        var city = Put(game, Cards.Named("Forsaken City"), P0);
        game.Emit(new Tapped(city));
        var island = Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        var spell = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        Assert.Equal(Zone.Hand, game.State.Object(island).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(spell).Zone);
    }
}
