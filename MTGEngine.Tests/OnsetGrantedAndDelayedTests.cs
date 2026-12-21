using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Override 987 and "its flashback cost is equal to its mana cost": Return the Past's flashback during your turn and Arcane Artisan's delayed exile of the tokens created with it.
/// </summary>
public sealed class OnsetGrantedAndDelayedTests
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
    public void Return_the_past_gives_graveyard_instants_and_sorceries_flashback_during_your_turn()
    {
        var game = Started();
        Put(game, Cards.Named("Return the Past"), 0);
        Lands(game, "Mountain", 1);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        Assert.True(CanCast(game, bolt));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal(37, game.State.Player(P0).Life + game.State.Player(P1).Life);
        Assert.Equal(Zone.Exile, Where(game, bolt));

        var second = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        Lands(game, "Mountain", 1);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new PriorityGiven(P0));
        Assert.False(CanCast(game, second));
    }

    [Fact]
    public void Arcane_artisan_tokens_are_exiled_at_the_next_end_step_after_it_leaves()
    {
        var game = Started();
        var artisan = Put(game, Cards.Named("Arcane Artisan"), 0);
        Settle(game);
        var made = game.CreateCopyToken(Cards.Named("Grizzly Bears"), P0);
        game.Emit(new ChoiceRecorded(made, "CreatedWith", artisan.Value.ToString()));
        var other = Put(game, Cards.Named("Grizzly Bears"), 0);
        Settle(game);

        game.MoveToZone(artisan, Zone.Graveyard, P0);
        Settle(game);
        Assert.Contains(game.State.Battlefield, x => x.Id == made);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == made);
        Assert.Contains(game.State.Battlefield, x => x.Id == other);
    }
}
