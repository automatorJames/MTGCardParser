using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFortyTwoTests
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

    // Batch 1042: Garruk Relentless's 0, "that creature deals damage equal to its power to him", had the creature deal it to
    // itself, and Garruk kept his loyalty.
    [Fact]
    public void Garruk_relentless_takes_the_creatures_damage()
    {
        var game = Start(new Greedy());
        var garruk = Put(game, Cards.Named("Garruk Relentless // Garruk, the Veil-Cursed"), P0, Zone.Battlefield);
        game.Emit(new CountersChanged(garruk, "loyalty", 3));
        var bears = Put(game, Cards.Named("Craw Wurm"), P1, Zone.Battlefield);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == garruk && x.Text.Contains("3 damage", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);

        Assert.Contains(game.Log.OfType<DamageDealt>(), x => x.Source == bears && x.Target == TargetRef.Of(garruk) && x.Amount == 6);
        Assert.DoesNotContain(game.Log.OfType<DamageDealt>(), x => x.Source == bears && x.Target == TargetRef.Of(bears));
    }

    // (Oko, the Trickster's "prevent all damage that would be dealt to him this turn" named the copied creature.)
    [Fact]
    public void Okos_pronoun_is_oko()
    {
        var ability = Cards.Named("Oko, the Trickster").Abilities.OfType<MTGRulesIR.Model.LoyaltyAbility>()
            .First(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a.Effect).Any(n => n is MTGRulesIR.Model.BecomeCopy));
        Assert.DoesNotContain(MTGRulesIR.Lowering.NodeWalker.Nodes(ability.Effect), n => n is MTGRulesIR.Model.Reference { Text: "him" });
    }

    // Batch 1042: Chord of Calling ({X}{G}{G}{G}, convoke) was offered only at X = 0 with three Forests and three untapped
    // green creatures.
    [Fact]
    public void Chord_of_calling_counts_convoke_toward_x()
    {
        var game = Start();
        for (var n = 0; n < 3; n++)
        {
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
            Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        }
        var chord = Put(game, Cards.Named("Chord of Calling"), P0, Zone.Hand);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new PriorityGiven(P0));

        Assert.Equal(3, game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == chord).Max(x => x.MaxX));
    }

    // Batch 1042 note: Prismatic Strands' flashback ("tap an untapped white creature you control") offered with two white
    // creatures: its cost taps one, so that's right; pinned with none.
    [Fact]
    public void Prismatic_strands_flashback_needs_an_untapped_white_creature()
    {
        var game = Start();
        var strands = Put(game, Cards.Named("Prismatic Strands"), P0, Zone.Graveyard);
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == strands);

        Put(game, Cards.Named("Savannah Lions"), P0, Zone.Battlefield);
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == strands);
    }

    // Batch 1042: Search cast Dark Ritual twice with only Disenchant left in hand: its black mana can't pay {W}, and there
    // was no artifact or enchantment to destroy.
    [Fact]
    public void Dark_ritual_isnt_cast_for_a_card_its_mana_cant_pay_or_with_no_target()
    {
        var game = Start();
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var ritual = Put(game, Cards.Named("Dark Ritual"), P0, Zone.Hand);
        Put(game, Cards.Named("Disenchant"), P0, Zone.Hand);
        Put(game, Cards.Named("Sol Ring"), P1, Zone.Battlefield);
        var cast = new CastSpell(ritual);
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.RitualForNothing(game.State, P0, cast));

        // A Plains for the {W}: then the ritual's mana pays the rest, which the Swamp alone, spent on the ritual, can't.
        Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.RitualForNothing(game.State, P0, cast));
    }
}
