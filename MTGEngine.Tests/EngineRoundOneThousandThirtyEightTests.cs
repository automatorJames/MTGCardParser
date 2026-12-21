using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyEightTests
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

    // Batch 1038: one Ichorid's upkeep trigger exiled the other from the graveyard, and the other's trigger still returned it
    // from exile (603.4: "if this card is in your graveyard" is checked again as it resolves).
    [Fact]
    public void An_exiled_ichorids_trigger_does_nothing()
    {
        var game = Start(new Greedy());
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Named("Ichorid"), P0, Zone.Graveyard);
        Put(game, Cards.Named("Shambling Shell"), P0, Zone.Graveyard);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Single(game.State.Battlefield, x => x.Card.Name == "Ichorid");
    }

    // Batch 1038: Search tapped Boseiju, Who Shelters All and paid 2 life for {C} it never spent, twice; the payer still taps
    // it for a spell that needs it.
    [Fact]
    public void Boseiju_isnt_tapped_on_its_own_but_pays_for_a_spell()
    {
        var game = Start();
        var boseiju = Put(game, Cards.Named("Boseiju, Who Shelters All"), P0, Zone.Battlefield);
        game.Emit(new Untapped(boseiju));
        var ring = Put(game, Cards.Named("Sol Ring"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == boseiju);

        Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, activate));
        Assert.Contains(game.LegalActions(P0), x => x is CastSpell c && c.Card == ring);
    }

    // Batch 1038: Search cast Hard-Hitting Question with its 3-power Surge Engine into a 4/5 Tyrant of Kher Ridges.
    [Theory]
    [InlineData("Grizzly Bears", false)]
    [InlineData("Tyrant of Kher Ridges", true)]
    public void A_bite_that_kills_nothing_finds_nothing(string theirs, bool nothing)
    {
        var game = Start();
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Hill Giant"), P0, Zone.Battlefield);
        Put(game, Cards.Named(theirs), P1, Zone.Battlefield);
        var question = Put(game, Cards.Named("Hard-Hitting Question"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == question);

        Assert.Equal(nothing, MTGEngine.Agents.Heuristics.Restraint.FindsNothing(game.State, P0, cast));
    }
}
