using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Override 984: Determined Iteration's populated token that gains haste and is sacrificed at the next end step, Stalking Leonin's
/// secretly chosen opponent (the one opponent) and its once-only exile of a creature attacking you, and MACH-1's surveil as it
/// enters or you gain life, once each turn.
/// </summary>
public sealed class OnsetOnceAndTokenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(bool yes = true, int seed = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(yes), new PassiveAgent(), seed);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;


    [Fact]
    public void Determined_iteration_populates_a_hasty_token_that_is_sacrificed_at_the_next_end_step()
    {
        var game = Started();
        Put(game, Cards.Named("Determined Iteration"), 0);
        var original = game.CreateCopyToken(Cards.Named("Grizzly Bears"), P0);
        game.Emit(new SummoningSicknessCleared(P0));

        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);

        var copies = game.State.Battlefield.Where(x => x.IsToken && x.Card.Name == "Grizzly Bears" && x.Id != original).ToList();
        var copy = Assert.Single(copies);
        Assert.True(Characteristics.Of(game.State, copy).HasKeyword("Haste"));
        Assert.False(Characteristics.Of(game.State, game.State.Object(original)).HasKeyword("Haste"));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == copy.Id);
        Assert.Contains(game.State.Battlefield, x => x.Id == original);
    }

    [Fact]
    public void Stalking_leonin_exiles_a_creature_attacking_you_once()
    {
        var game = Started();
        var leonin = Put(game, Cards.Named("Stalking Leonin"), 0);
        Settle(game);
        var first = Put(game, Cards.Named("Grizzly Bears"), 1);
        var second = Put(game, Cards.Named("Grizzly Bears"), 1);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [first, second], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(first, TargetRef.Of(P0)).Add(second, TargetRef.Of(P0))));
        game.Emit(new PriorityGiven(P0));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == leonin), P0);
        Settle(game);

        Assert.Equal(1, new[] { first, second }.Count(x => Where(game, x) == Zone.Exile));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == leonin);
    }

    [Fact]
    public void Stalking_leonin_has_nothing_to_exile_without_an_attacker()
    {
        var game = Started();
        var leonin = Put(game, Cards.Named("Stalking Leonin"), 0);
        Put(game, Cards.Named("Grizzly Bears"), 1);
        Settle(game);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == leonin);
    }

    [Fact]
    public void Mach_1_surveils_as_it_enters_and_not_again_for_life_gained_that_turn()
    {
        var game = Started();
        Put(game, Cards.Named("MACH-1, Swooping Scoundrel"), 0);
        Settle(game);
        Assert.Single(game.Log.OfType<Scryed>(), x => x.Surveil);

        game.Emit(new LifeChanged(P0, 2, "test"));
        Settle(game);
        Assert.Single(game.Log.OfType<Scryed>(), x => x.Surveil);

        game.Emit(new TurnBegan(3, P0));
        game.Emit(new LifeChanged(P0, 2, "test"));
        Settle(game);
        Assert.Equal(2, game.Log.OfType<Scryed>().Count(x => x.Surveil));
    }
}
