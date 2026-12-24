using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFortyFourTests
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

    // Batch 1044: Search cast Retraction Helix on its Rona after she had tapped, and once the turn she entered: the {T}
    // ability it grants could never be used.
    [Fact]
    public void Retraction_helix_needs_a_creature_that_can_tap()
    {
        var game = Start();
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Craw Wurm"), P1, Zone.Battlefield);
        game.Emit(new TurnBegan(3, P0));
        var helix = Put(game, Cards.Named("Retraction Helix"), P0, Zone.Hand);
        game.Emit(new Tapped(bears));
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.SpellWasted(game.State, P0, new CastSpell(helix)));

        game.Emit(new Untapped(bears));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.Wasted(game.State, P0, helix, Cards.Named("Retraction Helix").Abilities.OfType<MTGRulesIR.Model.SpellAbility>()), "Wasted");
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.SpellWasted(game.State, P0, new CastSpell(helix)));
    }

    // The user's report: in the early game Search cast Jump Scare on an attacker no one had blocked, for two more damage.
    [Theory]
    [InlineData("Jump Scare", 20, false, true)]
    [InlineData("Turn Inside Out", 20, false, true)]
    [InlineData("Horrid Vigor", 20, false, true)]
    [InlineData("Jump Scare", 20, true, false)]  // blocked: a fight to win
    [InlineData("Jump Scare", 4, false, false)]  // two and two more: the game
    [InlineData("Jump Scare", 5, false, true)]
    [InlineData("Giant Growth", 5, false, false)]
    public void A_trick_is_kept_for_a_fight(string trick, int life, bool blocked, bool kept)
    {
        var game = Start();
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var wurm = Put(game, Cards.Named("Craw Wurm"), P1, Zone.Battlefield);
        var card = Put(game, Cards.Named(trick), P0, Zone.Hand);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        bool Kept() => MTGEngine.Agents.Heuristics.Restraint.SpendsTrick(game.State, P0, new CastSpell(card));
        if (!blocked)
            Assert.Equal(kept, Kept());
        game.Emit(new AttackersDeclared(P0, [bears]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        if (blocked)
            game.Emit(new BlockersDeclared(P1, [(wurm, bears)]));
        Assert.Equal(kept, Kept());
    }
}
