
namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredNinetySixTests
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

    // Batch 995: Vendilion Clique's "that player reveals the chosen card, puts it on the bottom of their library, then draws a
    // card" had the Clique's controller draw: the last verb lowered with no subject fell to "you" (17 cards: Decimator Web,
    // Shocker, Undercity Plague, Urza's Guilt …).
    [Fact]
    public void Vendilion_Clique_has_the_chosen_player_draw()
    {
        var agent = new ScriptedAgent()
            .Then((_, d) => d is ChooseTargets { Prompt: "Choose a target" } t ? DecisionResponse.Of([TargetRef.Of(P1)]) : null)
            .Then((_, d) => d is YesNo ? new DecisionResponse(Yes: true) : null)
            .Then((_, d) => d is ChooseTargets t ? DecisionResponse.Of(t.Candidates.Take(1)) : null);
        var game = Start(agent);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Hand);
        Put(game, Cards.Basic("Island"), P0, Zone.Library);
        Put(game, Cards.Basic("Forest"), P1, Zone.Library);
        var (mine, theirs) = (game.State.Player(P0).Hand.Count, game.State.Player(P1).Hand.Count);
        Put(game, Cards.Named("Vendilion Clique"), P0, Zone.Battlefield);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(theirs, game.State.Player(P1).Hand.Count);
        // Negative case: the Clique's controller draws nothing.
        Assert.Equal(mine, game.State.Player(P0).Hand.Count);
    }

    // Sweep backlog (r982): as-enters choices beyond a card name, color or creature type are made before the permanent enters
    // (614.1c, 614.12), so they're on it as it arrives: Thran Portal's basic land type.
    [Fact]
    public void Every_as_enters_choice_but_an_objects_is_made_before_entry()
    {
        var game = Start();
        var portal = Put(game, Cards.Named("Thran Portal"), P0, Zone.Hand);
        game.MoveToZone(portal, Zone.Battlefield);
        Assert.Contains(game.Log.OfType<ZoneMoved>(), x => x.Object == portal && x.To == Zone.Battlefield && x.EntryChoices is { Count: > 0 });
        // Negative case: Metamorphic Alteration's "choose a creature" is still made once it's there.
        var alteration = Put(game, Cards.Named("Metamorphic Alteration"), P0, Zone.Hand);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
        game.MoveToZone(alteration, Zone.Battlefield);
        Assert.DoesNotContain(game.Log.OfType<ZoneMoved>(), x => x.Object == alteration && x.EntryChoices is { Count: > 0 });
    }

    // Batch 995: Riparian Tiger's "you may pay {e}{e}" was asked with no energy, and "yes" paid nothing.
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void A_may_pay_energy_is_asked_only_with_the_energy(int energy, bool asked)
    {
        var seen = false;
        var agent = new ScriptedAgent().Then((_, d) => { if (d is YesNo y && y.Prompt.Contains("{E}", StringComparison.OrdinalIgnoreCase)) seen = true; return null; });
        var game = Start(agent);
        game.Emit(new EnergyChanged(P0, energy));
        var tiger = Put(game, Cards.Named("Riparian Tiger"), P0, Zone.Battlefield);
        var trigger = Cards.Named("Riparian Tiger").Abilities.OfType<MTGRulesIR.Model.TriggeredAbility>().First(t => MTGRulesIR.Lowering.NodeWalker.Nodes(t).Any(n => n is MTGRulesIR.Model.Optional));
        Interpreter.Execute(trigger.Effect, new EffectContext(game, P0, tiger, new Dictionary<MTGRulesIR.Model.IrNode, System.Collections.Immutable.ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // Negative case: with two energy it's asked.
        Assert.Equal(asked, seen);
    }

    // Batch 995: riot's choice read "PutCounters" (Burning-Tree Vandal), as fabricate's did before round 992.
    [Fact]
    public void Riots_options_read_as_what_they_do()
    {
        var choice = Cards.Named("Burning-Tree Vandal").Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.ChoiceOf>().Single();
        Assert.Equal(["Enter with a +1/+1 counter", "Gain haste until end of turn"], choice.Options.Select(Interpreter.Describe));
        // Negative case: a plain counter effect isn't given riot's words.
        Assert.NotEqual("Enter with a +1/+1 counter", Interpreter.Describe(new MTGRulesIR.Model.PutCounters(new MTGRulesIR.Model.Self(), new MTGRulesIR.Model.CounterSpec("+1/+1", new MTGRulesIR.Model.Fixed(1)))));
    }

    // Batch 995: Skewer the Critics exiled by Light Up the Stage was offered only for {2}{r}, not its spectacle cost {r},
    // though the opponent had lost life.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_card_cast_from_exile_by_permission_keeps_its_spectacle_cost(bool opponentLostLife)
    {
        var game = Start();
        var skewer = Put(game, Cards.Named("Skewer the Critics"), P0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(skewer, P0, game.State.Object(skewer).ZoneChangeCount, game.State.Turn + 1, false)));
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        game.Emit(new StepBegan(Step.Main1, P0));
        if (opponentLostLife)
            game.Emit(new LifeChanged(P1, -2, "damage", null));
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == skewer).ToList();
        // Negative case: with no life lost, no spectacle.
        Assert.Equal(opponentLostLife, casts.Any(x => x.Alternative != 0));
    }
}
