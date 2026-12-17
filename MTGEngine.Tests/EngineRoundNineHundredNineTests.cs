using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and nine, from harness playtests. The Search bot passed with Seal of Fire ready and its
/// opponent on 2 (rollouts against a random opponent win by passing too, just later): an action that wins on its own is
/// now taken (<c>SearchAgent.WinsNow</c>). It sacrificed both its Mountains to Fireblast at an opponent on 16: a spell
/// cast for lands it sacrifices isn't tried unless it wins (<see cref="Restraint.SacrificesLands"/>). It animated Treetop
/// Village with Treetop's own {g}, tapping it: that's pointless. And Intuition's log shows the cards revealed and the
/// card the opponent chose.
/// </summary>
public sealed class EngineRoundNineHundredNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min)).Take(targets.Max)),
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

    static Game Started(IDecisionMaker first = null, Step step = Step.Main1)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first ?? new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(step, P0));
        return game;
    }

    static SearchAgent Search() => new(new HeuristicAgent(1), new SearchOptions(Rollouts: 4, Seed: 1, Parallelism: 1));

    [Fact]
    public void Seal_of_fire_is_sacrificed_at_an_opponent_on_two()
    {
        var game = Started(Search());
        var seal = Put(game, Cards.Named("Seal of Fire"), P0);
        game.Emit(new LifeChanged(P1, -18, "test"));
        game.Run(maxTurns: 1);
        Assert.True(game.State.Player(P1).Lost);
        Assert.Equal(Zone.Graveyard, game.State.Object(seal).Zone);
    }

    [Fact]
    public void Seal_of_fire_at_an_opponent_on_three_is_still_only_a_candidate()
    {
        var game = Started();
        var seal = Put(game, Cards.Named("Seal of Fire"), P0);
        game.Emit(new LifeChanged(P1, -17, "test"));
        var choose = new ChooseAction(P0, game.LegalActions(P0));
        Assert.Contains(Search().Plans(game, choose), p => choose.Options[p.Action] is ActivateAbility { } x && x.Source == seal);
    }

    [Fact]
    public void Fireblasts_mountains_arent_given_up_for_a_spell_that_doesnt_win()
    {
        var game = Started(Search());
        var mountains = new[] { Put(game, Cards.Basic("Mountain"), P0), Put(game, Cards.Basic("Mountain"), P0) };
        var fireblast = Put(game, Cards.Named("Fireblast"), P0, Zone.Hand);
        var sacrificing = Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == fireblast && x.Alternative >= 0);
        Assert.True(Restraint.SacrificesLands(game.State, sacrificing));
        Assert.False(Restraint.SacrificesLands(game.State, new CastSpell(fireblast)));
        game.Run(maxTurns: 1);
        Assert.All(mountains, x => Assert.Equal(Zone.Battlefield, game.State.Object(x).Zone));
        Assert.Equal(Zone.Hand, game.State.Object(fireblast).Zone);
    }

    [Fact]
    public void Fireblast_for_lethal_is_cast()
    {
        var game = Started(Search());
        Put(game, Cards.Basic("Mountain"), P0);
        Put(game, Cards.Basic("Mountain"), P0);
        Put(game, Cards.Named("Fireblast"), P0, Zone.Hand);
        game.Emit(new LifeChanged(P1, -16, "test"));
        game.Run(maxTurns: 1);
        Assert.True(game.State.Player(P1).Lost);
    }

    [Fact]
    public void Treetop_village_isnt_animated_with_its_own_green()
    {
        var game = Started(step: Step.BeginCombat);
        var treetop = Put(game, Cards.Named("Treetop Village"), P0);
        game.Emit(new Untapped(treetop));
        Put(game, Cards.Named("Volrath's Stronghold"), P0);
        var animate = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == treetop).ToList();
        var pointless = animate.Where(x => Restraint.Pointless(game.State, P0, x)).ToList();
        Assert.Single(pointless);
    }

    [Fact]
    public void Treetop_village_animated_with_a_forest_is_fine()
    {
        var game = Started(step: Step.BeginCombat);
        var treetop = Put(game, Cards.Named("Treetop Village"), P0);
        game.Emit(new Untapped(treetop));
        Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        var animate = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == treetop).ToList();
        Assert.NotEmpty(animate);
        Assert.DoesNotContain(animate, x => Restraint.Pointless(game.State, P0, x));
    }

    [Fact]
    public void Intuition_logs_the_three_revealed_and_the_opponents_pick()
    {
        var game = Started();
        foreach (var id in game.State.Player(P0).Library.ToList())
            game.MoveToZone(id, Zone.Exile);
        foreach (var name in new[] { "Alpha", "Beta", "Gamma" })
            Put(game, Cards.Vanilla(name, "{1}", 1, 1), P0, Zone.Library);
        foreach (var _ in Enumerable.Range(0, 5))
            Put(game, Cards.Basic("Island"), P0);
        var intuition = Put(game, Cards.Named("Intuition"), P0, Zone.Hand);
        var mark = game.Log.Count;
        game.Take(new CastSpell(intuition), P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        var events = game.Log.Skip(mark).ToList();
        var revealed = Assert.Single(events.OfType<Revealed>(), x => x.Objects.Count == 3 && x.To is null);
        var chose = Assert.Single(events.OfType<MTGEngine.Core.ChoiceMade>(), x => x.Player == P1);
        Assert.Contains(chose.Choice, new[] { "Alpha", "Beta", "Gamma" });
        Assert.Single(game.State.Player(P0).Hand);
    }
    // Round 915: an already tapped creature land isn't animated (Treetop Village at the opponent's end step).
    [Fact]
    public void A_tapped_treetop_village_isnt_animated()
    {
        var game = Started(step: Step.End);
        var treetop = Put(game, Cards.Named("Treetop Village"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        Assert.True(game.State.Object(treetop).Tapped);
        var animate = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == treetop).ToList();
        Assert.NotEmpty(animate);
        Assert.All(animate, x => Assert.True(Restraint.Pointless(game.State, P0, x)));
    }
}
