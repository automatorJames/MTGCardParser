
namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredNinetySevenTests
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

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    // Sweep backlog (r925): the Defilers' "you may pay 2 life" asked without its life cost on the prompt, so the bots' "don't pay
    // life you can't spare" rules never saw it.
    [Fact]
    public void A_defilers_life_payment_is_asked_as_a_life_cost()
    {
        YesNo asked = null;
        var agent = new ScriptedAgent().Then((_, d) => { if (d is YesNo { Prompt: var p } y && p.Contains("life to cast")) asked = y; return null; });
        var game = Start(agent);
        Put(game, Cards.Named("Defiler of Faith"), P0, Zone.Battlefield);
        var knight = Put(game, Cards.Vanilla("Knight", "{1}{W}", 2, 2, "Knight"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 2));
        game.Take(new CastSpell(knight), P0);
        Assert.Equal(2, asked?.LifeCost);
    }

    // Sweep backlog (r899): "put two cards your opponents own from exile into their owners' graveyards" (Blight Herder) took
    // the first two exiled cards; which two is the player's choice, as from a graveyard.
    [Fact]
    public void A_counted_pick_from_exile_is_the_players_choice()
    {
        var game = Start(new ScriptedAgent().Then((_, d) => d is ChooseTargets t ? DecisionResponse.Of(t.Candidates.TakeLast(2)) : null));
        var exiled = Enumerable.Range(0, 3).Select(i => Put(game, Cards.Vanilla($"Exiled {i}", "{1}", 1, 1), P1, Zone.Exile)).ToList();
        var herder = Put(game, Cards.Named("Blight Herder"), P0, Zone.Stack);
        var pick = Cards.Named("Blight Herder").Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.ObjectSelector>().First(x => x.Filter?.Zone?.Zone == "Exile");
        var picked = Resolver.ForEffect(pick, new EffectContext(game, P0, herder, new Dictionary<MTGRulesIR.Model.IrNode, System.Collections.Immutable.ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // Negative case: not the first two, which were taken before.
        Assert.Equal(exiled.Skip(1), picked);
    }

    // Sweep backlog (r900): sacrificing a damage sweeper ("{r}, sacrifice this creature: it deals 2 damage to each creature
    // without flying", Bloodfire Dwarf) with nothing of the opponent's to hit is pointless, as a destroy-each one was.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Sacrificing_a_damage_sweeper_that_hits_nothing_of_theirs_is_pointless(bool theirCreature, bool pointless)
    {
        var game = Start();
        var dwarf = Put(game, Cards.Named("Bloodfire Dwarf"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        if (theirCreature)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Battlefield);
        var sacrifice = game.LegalActions(P0).OfType<ActivateAbility>().Single(a => a.Source == dwarf);
        // Negative case: with a creature of theirs to hit, it isn't.
        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, sacrifice));
    }

    // Sweep backlog (r898): Fable of the Mirror-Breaker's "you may discard up to two cards" asked yes or no, then how many;
    // how many, from none, is the whole choice.
    [Fact]
    public void May_discard_up_to_asks_only_how_many()
    {
        var yesNo = 0;
        ChooseTargets discard = null;
        var agent = new ScriptedAgent().Then((_, d) =>
        {
            if (d is YesNo) yesNo++;
            if (d is ChooseTargets { Prompt: "Discard" } t) { discard = t; return DecisionResponse.Of(Array.Empty<TargetRef>()); }
            return null;
        });
        var game = Start(agent);
        var fable = Put(game, Cards.Named("Fable of the Mirror-Breaker // Reflection of Kiki-Jiki"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Hand);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Hand);
        var may = Cards.Named("Fable of the Mirror-Breaker // Reflection of Kiki-Jiki").Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.Optional>().First(x => x.Effect is MTGRulesIR.Model.Discard);
        Interpreter.Execute(may, new EffectContext(game, P0, fable, new Dictionary<MTGRulesIR.Model.IrNode, System.Collections.Immutable.ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Equal(0, yesNo);
        // Negative case: the discard itself is still offered, from none.
        Assert.Equal(0, discard?.Min);
    }

    // Batch 996: Insatiable Avarice ({b}, spree "+ {2}" or "+ {b}{b}") was offered with two lands, walked through its modes,
    // and then couldn't be cast: the one mode it must have costs something too.
    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void A_spree_spell_is_castable_only_with_a_modes_cost_too(int swamps, bool castable)
    {
        var game = Start();
        var avarice = Put(game, Cards.Named("Insatiable Avarice"), P0, Zone.Hand);
        for (var i = 0; i < swamps; i++)
            Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        game.Emit(new StepBegan(Step.Main1, P0));
        // Negative case: with three, it is.
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == avarice));
    }
}
