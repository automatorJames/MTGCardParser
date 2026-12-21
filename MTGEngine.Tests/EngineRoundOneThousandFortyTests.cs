using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFortyTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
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

    /// <summary>Picks the most X offered, and the first of everything else.</summary>
    sealed class Greedy : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber { Prompt: "Choose X" } number => new DecisionResponse(Number: number.Max),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            _ => _rest.Decide(state, decision),
        };
    }

    // Batch 1040: Damnation destroyed Kalitas, Traitor of Ghet with the opponent's creatures, and they died rather than being
    // exiled for Zombies (614: Kalitas is still there as the creatures die together).
    [Fact]
    public void Kalitas_exiles_creatures_destroyed_with_it()
    {
        var game = Start(new Greedy());
        var kalitas = Put(game, Cards.Named("Kalitas, Traitor of Ghet"), P0, Zone.Battlefield);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var damnation = Put(game, Cards.Named("Damnation"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == damnation), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(kalitas).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(bears).Zone);
        Assert.Contains(game.State.Battlefield, x => x.Controller == P0 && x.IsToken);
    }

    // Batch 1040: Search at 3 life sent both its 3/4s, leaving a 1/2 against three 2/3s, and died to the swing back.
    [Fact]
    public void Attackers_are_held_back_against_a_lethal_swing_back()
    {
        var game = Start();
        var big = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Named("Kitchen Finks"), P0, Zone.Battlefield)).ToImmutableHashSet();
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        game.Emit(new LifeChanged(P0, 3 - game.State.Player(P0).Life, "test"));

        var kept = MTGEngine.Agents.Search.CombatPlans.KeepBlockers(game.State, P0, big);

        Assert.False(MTGEngine.Agents.Search.CombatPlans.DeadOnTheSwingBack(game.State, P0, kept));
        Assert.Single(kept);
    }

    // Batch 1040: at 3 life against a 4/4 trampling Arrogant Wurm, Search chumped it with one 2/2 and died to the 2 over.
    [Fact]
    public void Spare_blockers_go_onto_a_lethal_trampler()
    {
        var game = Start();
        var wurm = Put(game, Cards.Named("Arrogant Wurm"), P1, Zone.Battlefield);
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        // (At 2: one 2/2 lets 2 trample over; the playtest's two flying Imps made it lethal at 3.)
        game.Emit(new LifeChanged(P0, 2 - game.State.Player(P0).Life, "test"));
        game.Emit(new AttackersDeclared(P1, [wurm], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(wurm, TargetRef.Of(P0))));

        var blocks = MTGEngine.Agents.Search.CombatPlans.Sensible(game.State, P0);

        Assert.True(blocks.Count(x => x.Attacker == wurm) >= 2);
        Assert.True(MTGEngine.Agents.Search.CombatPlans.Through(game.State, P0, blocks) < 2);
    }
}
