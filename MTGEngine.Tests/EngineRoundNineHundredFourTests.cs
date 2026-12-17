using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and four, bot misplays from harness playtests. The Search bot cast Cabal Ritual with nothing
/// to spend its mana on (<see cref="Restraint.RitualForNothing"/>); fed its Shaman en-Kors to Starlit Sanctum and Worthy
/// Cause for a point or two of life with nothing threatening them (<see cref="Restraint.SacrificesForLife"/>); paid for
/// Anthropede's "when you do, destroy target room" with its own room the only one (<see cref="Restraint.ReflexOnlyAtOwn"/>,
/// which the "you may" prompt's new <see cref="YesNo.Source"/> makes possible); and passed its end step holding Opt only
/// to discard it at cleanup.
/// </summary>
public sealed class EngineRoundNineHundredFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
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
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(step, P0));
        return game;
    }

    // 1. Rituals.

    [Fact]
    public void A_ritual_with_nothing_to_cast_after_it_is_held()
    {
        var game = Started(step: Step.BeginCombat);
        Put(game, Cards.Basic("Swamp"), P0);
        Put(game, Cards.Basic("Swamp"), P0);
        var ritual = Put(game, Cards.Named("Cabal Ritual"), P0, Zone.Hand);
        Put(game, Cards.Vanilla("Big", "{3}{B}", 4, 4), P0, Zone.Hand);
        // A creature can't be cast in combat: nothing to spend the mana on.
        Assert.True(Restraint.RitualForNothing(game.State, P0, new CastSpell(ritual)));
    }

    [Fact]
    public void A_ritual_that_casts_something_in_a_main_phase_is_not_held()
    {
        var game = Started();
        Put(game, Cards.Basic("Swamp"), P0);
        Put(game, Cards.Basic("Swamp"), P0);
        var ritual = Put(game, Cards.Named("Cabal Ritual"), P0, Zone.Hand);
        Put(game, Cards.Vanilla("Big", "{3}{B}", 4, 4), P0, Zone.Hand);
        Assert.False(Restraint.RitualForNothing(game.State, P0, new CastSpell(ritual)));
    }

    [Fact]
    public void A_ritual_is_held_when_the_lands_cast_everything_anyway()
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Swamp"), P0);
        var ritual = Put(game, Cards.Named("Dark Ritual"), P0, Zone.Hand);
        Put(game, Cards.Vanilla("Bear", "{1}{B}", 2, 2), P0, Zone.Hand);
        Assert.True(Restraint.RitualForNothing(game.State, P0, new CastSpell(ritual)));
    }

    // 2. Sacrificing creatures for life.

    [Fact]
    public void Worthy_cause_with_nothing_threatening_is_held()
    {
        var game = Started();
        Put(game, Cards.Named("Shaman en-Kor"), P0);
        var cause = Put(game, Cards.Named("Worthy Cause"), P0, Zone.Hand);
        Assert.True(Restraint.SacrificesForLife(game.State, P0, new CastSpell(cause)));
        // At 4 life the life matters.
        game.Emit(new LifeChanged(P0, -16, "test"));
        Assert.False(Restraint.SacrificesForLife(game.State, P0, new CastSpell(cause)));
    }

    [Fact]
    public void Starlit_sanctum_drain_is_held_unless_it_wins()
    {
        var game = Started();
        var sanctum = Put(game, Cards.Named("Starlit Sanctum"), P0);
        Put(game, Cards.Named("Shaman en-Kor"), P0);
        game.Emit(new ManaAdded(P0, Color.White, 1));
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        var abilities = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == sanctum).ToList();
        Assert.Equal(2, abilities.Count);
        Assert.All(abilities, x => Assert.True(Restraint.SacrificesForLife(game.State, P0, x)));
        // The opponent at 1: the drain wins.
        game.Emit(new LifeChanged(P1, -19, "test"));
        Assert.Contains(abilities, x => !Restraint.SacrificesForLife(game.State, P0, x));
    }

    [Fact]
    public void A_spell_that_sacrifices_for_more_than_life_is_not_held_by_the_life_rule()
    {
        var game = Started();
        Put(game, Cards.Named("Shaman en-Kor"), P0);
        var ritual = Put(game, Cards.Named("Cabal Ritual"), P0, Zone.Hand);
        Assert.False(Restraint.SacrificesForLife(game.State, P0, new CastSpell(ritual)));
    }

    // 3. Anthropede.

    [Fact]
    public void Anthropede_declines_when_the_only_room_is_its_own()
    {
        var game = Started();
        var anthropede = Put(game, Cards.Named("Anthropede"), P0);
        Put(game, Cards.Named("Painter's Studio // Defaced Gallery"), P0);
        Assert.True(Restraint.ReflexOnlyAtOwn(game.State, P0, anthropede));
        var answer = new HeuristicAgent(1).Decide(game.State, new YesNo(P0, "You may: discard a card or pay {2}") { Source = anthropede });
        Assert.False(answer.Yes);
    }

    [Fact]
    public void Anthropede_pays_when_the_opponent_has_a_room()
    {
        var game = Started();
        var anthropede = Put(game, Cards.Named("Anthropede"), P0);
        Put(game, Cards.Named("Painter's Studio // Defaced Gallery"), P0);
        Put(game, Cards.Named("Painter's Studio // Defaced Gallery"), P1);
        Assert.False(Restraint.ReflexOnlyAtOwn(game.State, P0, anthropede));
    }

    [Fact]
    public void Anthropedes_may_prompt_names_its_source()
    {
        var asked = new List<YesNo>();
        var game = Started(new Recording(asked));
        Put(game, Cards.Named("Painter's Studio // Defaced Gallery"), P1);
        var anthropede = Put(game, Cards.Named("Anthropede"), P0, Zone.Hand);
        foreach (var _ in Enumerable.Range(0, 6))
            Put(game, Cards.Basic("Forest"), P0);
        game.Take(new CastSpell(anthropede), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        Assert.Contains(asked, x => x.Source == anthropede);
    }

    sealed class Recording(List<YesNo> asked) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo yes)
                asked.Add(yes);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    // 4. A card that would be discarded is cast.

    [Theory]
    [InlineData(8, false)]
    [InlineData(7, true)]
    public void At_its_end_step_over_hand_size_the_bot_casts_rather_than_passes(int hand, bool passes)
    {
        var game = Started(step: Step.End);
        Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Named("Opt"), P0, Zone.Hand);
        foreach (var _ in Enumerable.Range(0, hand - 1))
            Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        var choose = new ChooseAction(P0, game.LegalActions(P0));
        Assert.Contains(choose.Options, x => x is CastSpell);
        var plans = new SearchAgent(new HeuristicAgent(1), new SearchOptions(Rollouts: 2, Seed: 1, Parallelism: 1)).Plans(game, choose);
        Assert.Equal(passes, plans.Any(p => choose.Options[p.Action] is PassPriority));
    }
}
