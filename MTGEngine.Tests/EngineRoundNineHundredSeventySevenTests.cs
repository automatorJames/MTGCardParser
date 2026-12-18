namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and seventy-seven, from playtest batch 976.
/// </summary>
public sealed class EngineRoundNineHundredSeventySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    [Fact]
    public void Spellskite_is_pointless_against_player_targeting_or_untargeted_stack_items()
    {
        // Search paid 2 life for Spellskite targeting Scheming Symmetry (targets players) and untargeted triggers.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Swamp"), P0);
        Put(game, Cards.Basic("Mountain"), P0);
        var skite = Put(game, Cards.Named("Spellskite"), P1);
        var symmetry = Put(game, Cards.Named("Scheming Symmetry"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == symmetry), P0);
        var redirect = game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == skite);
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P1, redirect));

        // Negative case: Lightning Bolt targeting a player can legally be redirected to Spellskite.
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P1, redirect));
    }

    [Fact]
    public void Heuristic_does_not_activate_Memorial_to_Glory_on_its_own_upkeep()
    {
        // Search activated Memorial to Glory during its own upkeep before seeing its draw step.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Plains"), P0);
        var memorial = Put(game, Cards.Named("Memorial to Glory"), P0);
        game.Emit(new Untapped(memorial));
        var actions = game.LegalActions(P0);
        Assert.Contains(actions.OfType<ActivateAbility>(), x => x.Source == memorial);

        var heuristic = new MTGEngine.Agents.Heuristics.HeuristicAgent(seed: 1, abilityChance: 1.0);
        var upkeepChoice = heuristic.Decide(game.State, new ChooseAction(P0, actions));
        Assert.IsType<PassPriority>(actions[upkeepChoice.Index]);

        // Negative case: on the opponent's end step, the same heuristic will activate Memorial to Glory.
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.End, P1));
        var endActions = game.LegalActions(P0);
        var endChoice = heuristic.Decide(game.State, new ChooseAction(P0, endActions));
        var chosen = Assert.IsType<ActivateAbility>(endActions[endChoice.Index]);
        Assert.Equal(memorial, chosen.Source);
    }

    [Fact]
    public void Delver_of_Secrets_reveal_prompt_names_the_looked_at_card()
    {
        // Delver's "You may reveal that card" prompt omitted the name of the top card the player just looked at.
        var prompts = new List<string>();
        var recorder = new PromptRecorder(prompts);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), recorder, new PassiveAgent(), 0);
        Put(game, Cards.Named("Delver of Secrets // Insectile Aberration"), P0);
        var growth = Put(game, Cards.Named("Mutagenic Growth"), P0, Zone.Hand);
        game.MoveToZone(growth, Zone.Library, P0, position: 0);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        var revealPrompt = Assert.Single(prompts, p => p.Contains("reveal", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Mutagenic Growth", revealPrompt);
    }

    sealed class PromptRecorder(List<string> prompts) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo yes)
            {
                prompts.Add(yes.Prompt);
                return new DecisionResponse(Yes: true);
            }
            return new PassiveAgent().Decide(state, decision);
        }
    }
}
