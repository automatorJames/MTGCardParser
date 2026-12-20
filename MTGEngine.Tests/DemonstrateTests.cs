using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>Demonstrate: as the spell is cast its caster may copy it, and if they do, the opponent copies it too (Healing Technique).</summary>
public sealed class DemonstrateTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(bool yes) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Min),
                ChooseOne => new DecisionResponse(0),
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
        return id;
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 1)]
    public void Demonstrating_copies_the_spell_for_both_players(bool demonstrate, int spells)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Agent(demonstrate), new Agent(true), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Forest"), P0, Zone.Graveyard);
        Put(game, Cards.Basic("Plains"), P1, Zone.Graveyard);
        var technique = Put(game, Cards.Named("Healing Technique"), P0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == technique), P0);
        game.CheckStateAndTriggers();
        // The spell, and its demonstrate trigger on top.
        Assert.Equal(2, game.State.Stack.Count);
        game.ResolveStack();
        game.CheckStateAndTriggers();

        var copies = game.Log.OfType<SpellCopied>().ToList();
        Assert.Equal(spells - 1, copies.Count);
        Assert.Equal(demonstrate, copies.Any(x => x.Item.Controller == P1));
    }
}
