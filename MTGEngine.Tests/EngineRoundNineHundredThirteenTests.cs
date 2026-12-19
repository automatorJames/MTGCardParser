using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and thirteen, bot misplays from harness playtests. The Search bot sacrificed its fresh
/// Ravenous Baloth for 4 life because another creature of its was in combat: sacrificing for life is now judged on what
/// would be sacrificed being about to die (<see cref="Restraint.SacrificesForLife"/>). And with nothing of the
/// opponent's seen, Cabal Therapy named the bot's own Blastoderm: a name only its own cards have isn't guessed.
/// </summary>
public sealed class EngineRoundNineHundredThirteenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsPlayer && x.Player == targets.Player ? 1 : 0).Take(targets.Min)),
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

    static Game Started(Step step = Step.Main1)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(step, P0));
        return game;
    }

    static ActivateAbility Sacrifice(Game game, ObjectId baloth) => new(baloth, 0, "");

    [Fact]
    public void A_baloth_at_home_isnt_sacrificed_because_another_creature_is_in_combat()
    {
        var game = Started(Step.DeclareBlockers);
        var baloth = Put(game, Cards.Named("Ravenous Baloth"), P0);
        var attacker = Put(game, Cards.Vanilla("Attacker", "{1}", 3, 3), P0);
        var blocker = Put(game, Cards.Vanilla("Blocker", "{1}", 1, 1), P1);
        var state = game.State;
        state = state.WithObject(state.Object(attacker) with { Attacking = true });
        state = state.WithObject(state.Object(blocker) with { Blocking = attacker });
        Assert.True(Restraint.SacrificesForLife(state, P0, Sacrifice(game, baloth)));
    }

    [Fact]
    public void A_blocked_baloth_about_to_die_may_be_sacrificed_for_life()
    {
        var game = Started(Step.DeclareBlockers);
        var baloth = Put(game, Cards.Named("Ravenous Baloth"), P0);
        var blocker = Put(game, Cards.Vanilla("Blocker", "{1}", 5, 5), P1);
        var state = game.State;
        state = state.WithObject(state.Object(baloth) with { Attacking = true });
        state = state.WithObject(state.Object(blocker) with { Blocking = baloth });
        Assert.False(Restraint.SacrificesForLife(state, P0, Sacrifice(game, baloth)));
    }

    [Fact]
    public void A_baloth_is_kept_when_nothing_happens()
    {
        var game = Started();
        var baloth = Put(game, Cards.Named("Ravenous Baloth"), P0);
        Assert.True(Restraint.SacrificesForLife(game.State, P0, Sacrifice(game, baloth)));
    }

    [Fact]
    public void Cabal_therapy_with_nothing_of_theirs_seen_doesnt_name_its_own_creature()
    {
        var game = Started();
        Put(game, Cards.Named("Blastoderm"), P0);
        var therapy = Put(game, Cards.Named("Cabal Therapy"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        var options = System.Collections.Immutable.ImmutableList.Create("Blastoderm", "Cabal Therapy", "Mother of Runes");
        // The opponent's Mother of Runes was seen once (a graveyard), so it's a name of theirs.
        var mother = Put(game, Cards.Named("Mother of Runes"), P1, Zone.Graveyard);
        game.Take(new CastSpell(therapy), P0);
        var agent = new HeuristicAgent(3);
        for (var seed = 0; seed < 10; seed++)
        {
            var answer = new HeuristicAgent(seed).Decide(game.State, new ChooseOne(P0, Choices.Prompt("NonlandCardName"), options));
            Assert.Equal("Mother of Runes", options[answer.Index]);
        }
        Assert.Equal(Zone.Graveyard, game.State.Object(mother).Zone);
    }

    [Fact]
    public void With_nothing_of_theirs_at_all_it_names_something_not_its_own_when_it_can()
    {
        var game = Started();
        Put(game, Cards.Named("Blastoderm"), P0);
        var therapy = Put(game, Cards.Named("Cabal Therapy"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        game.Take(new CastSpell(therapy), P0);
        var options = System.Collections.Immutable.ImmutableList.Create("Blastoderm", "Cabal Therapy", "Lightning Bolt");
        for (var seed = 0; seed < 10; seed++)
            Assert.Equal("Lightning Bolt", options[new HeuristicAgent(seed).Decide(game.State, new ChooseOne(P0, Choices.Prompt("NonlandCardName"), options)).Index]);
    }
}
