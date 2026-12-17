using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and forty-one, from Sonnet subagent playtests (bot misplays): the Search bot paid 4 life for
/// Adanto Vanguard's indestructibility three times on an unblocked attacker, from 12 life to none; and cast a second Mox
/// Opal into the legend rule.
/// </summary>
public sealed class EngineRoundNineHundredFortyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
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
        if (game.State.Object(id) is { Zone: Zone.Battlefield, Tapped: true })
            game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(int life)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test", null));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ActivateAbility Shield(Game game, ObjectId vanguard) =>
        game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == vanguard);

    [Theory]
    // Unblocked, while another attacker of its own is blocked: nothing threatens the Vanguard.
    [InlineData(12, false, true)]
    // Blocked: indestructible keeps it alive.
    [InlineData(12, true, false)]
    // Blocked, but at 4 life the 4 life is the game.
    [InlineData(4, true, true)]
    public void Adanto_vanguards_indestructibility_is_bought_only_when_it_is_in_danger_and_with_life_to_spare(int life, bool vanguardBlocked, bool pointless)
    {
        var game = Started(life);
        var vanguard = Put(game, Cards.Named("Adanto Vanguard"), P0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0);
        var blocker = Put(game, Cards.Named("Grizzly Bears"), P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [vanguard, bear]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [(blocker, vanguardBlocked ? vanguard : bear)]));
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, Shield(game, vanguard)));
    }

    [Fact]
    public void An_indestructible_vanguard_isnt_made_indestructible_again()
    {
        var game = Started(20);
        var vanguard = Put(game, Cards.Named("Adanto Vanguard"), P0);
        var blocker = Put(game, Cards.Named("Grizzly Bears"), P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [vanguard]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [(blocker, vanguard)]));
        Assert.False(Restraint.Pointless(game.State, P0, Shield(game, vanguard)));
        game.Take(Shield(game, vanguard), P0);
        game.ResolveStack();
        Assert.True(Restraint.Pointless(game.State, P0, Shield(game, vanguard)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_second_copy_of_a_legend_already_controlled_isnt_cast(bool oneOut)
    {
        var game = Started(20);
        if (oneOut)
            Put(game, Cards.Named("Mox Opal"), P0);
        var opal = Put(game, Cards.Named("Mox Opal"), P0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == opal);
        Assert.Equal(oneOut, Restraint.DuplicateLegend(game.State, P0, cast));
    }
}
