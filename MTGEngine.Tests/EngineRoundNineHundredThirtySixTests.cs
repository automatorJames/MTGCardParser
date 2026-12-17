using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and thirty-six, from harness playtests (bot misplays): Faithless Looting cast with an empty
/// hand, throwing away the two cards it drew; Faerie Conclave animated at the beginning of combat, then not attacking with
/// nothing to stop it.
/// </summary>
public sealed class EngineRoundNineHundredThirtySixTests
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

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Faithless_looting_isnt_cast_with_nothing_else_in_hand(bool another, bool nothing)
    {
        var game = Started();
        Put(game, Cards.Basic("Mountain"), P0);
        if (another)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Hand);
        var looting = Put(game, Cards.Named("Faithless Looting"), P0, Zone.Hand);
        Assert.Equal(nothing, Restraint.FindsNothing(game.State, P0, game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == looting)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void An_animated_faerie_conclave_attacks_in_every_plan_when_nothing_could_stop_it(bool flier, bool always)
    {
        var game = Started();
        var conclave = Put(game, Cards.Named("Faerie Conclave"), P0);
        game.Emit(new Untapped(conclave));
        Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Named("Grizzly Bears"), P0);
        Put(game, Cards.Named("Grizzly Bears"), P1);
        if (flier)
            Put(game, Cards.Named("Wind Drake"), P1);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == conclave && !x.Text.StartsWith("{T}: Add", StringComparison.Ordinal)), P0);
        game.ResolveStack();
        Assert.True(Characteristics.Of(game.State, game.State.Object(conclave)).IsCreature);
        Assert.False(game.State.Object(conclave).Tapped);
        var plans = CombatPlans.Attacks(game.State, P0);
        Assert.Equal(always, plans.All(x => x.Contains(conclave)));
    }
}
