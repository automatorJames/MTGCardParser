using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwelveTests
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

    // Batch 1011: "whenever you play a land from exile or cast a spell from exile, create a 1/1 thopter" (Pia Nalaar, Consul of
    // Revival) made no thopter for a land played from exile; the "played" half never matched (Rocco, Street Chef; Gwen Stacy).
    [Theory]
    [InlineData(Zone.Exile, 1)]
    [InlineData(Zone.Hand, 0)]
    public void Pia_Nalaar_makes_a_thopter_for_a_land_played_from_exile(Zone from, int thopters)
    {
        var game = Start();
        Put(game, Cards.Named("Pia Nalaar, Consul of Revival"), P0, Zone.Battlefield);
        var land = Put(game, Cards.Basic("Mountain"), P0, from);
        game.MoveToZone(land, Zone.Battlefield, P0);
        game.Emit(new LandPlayed(P0, land, from));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        // Negative case: a land played from the hand makes none.
        Assert.Equal(thopters, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Thopter")));
    }

    // Batch 1011: convoke (Markov Baron) tapped its controller's only flier, a Bloodletter of Aclazotz, and left a ground
    // creature untapped. The creatures least needed as blockers convoke first.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Convoke_taps_the_flier_last(bool spare)
    {
        var game = Start();
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var flier = Put(game, Cards.Named("Bloodletter of Aclazotz"), P0, Zone.Battlefield);
        var ground = Put(game, Cards.Vanilla("Big Bear", "{3}{G}", 4, 4, "Bear"), P0, Zone.Battlefield);
        if (spare)
            Put(game, Cards.Vanilla("Small Bear", "{G}", 1, 1, "Bear"), P0, Zone.Battlefield);
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse("{2}{B}"), convoke: true);
        Assert.NotNull(plan);
        Assert.Contains(plan, x => x.Source.Id == ground);
        // Negative case: with no other creature to tap, the flier convokes.
        Assert.Equal(!spare, plan.Any(x => x.Source.Id == flier));
    }

    // Batch 1011: the search bot cast Voltage Surge's 2 damage at a 0/4 Overgrown Arch, which survived, beside a 1/1 it would
    // have killed. A target the damage wouldn't kill isn't tried while there's one it would.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Search_doesnt_aim_burn_at_a_creature_it_wont_kill(bool killable)
    {
        var game = Start();
        var surge = Put(game, Cards.Named("Voltage Surge"), P0, Zone.Stack);
        var arch = Put(game, Cards.Named("Overgrown Arch"), P1, Zone.Battlefield);
        var bear = Put(game, killable ? Cards.Vanilla("Pest", "{B}", 1, 1, "Pest") : Cards.Vanilla("Wall", "{1}{W}", 0, 5, "Wall"), P1, Zone.Battlefield);
        var prompt = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(arch), TargetRef.Of(bear)], 1, 1, Source: surge,
            Slot: game.State.Object(surge).Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<ObjectSelector>().First(x => x.Quantifier == Quantifier.Target));
        var kept = SearchAgent.Killing(game.State, prompt, HeuristicAgent.Rank(game.State, prompt));
        // Negative case: with nothing it would kill, the Arch is still tried.
        Assert.Equal(!killable, kept.Any(x => x.Target == TargetRef.Of(arch)));
        Assert.Contains(kept, x => x.Target == TargetRef.Of(bear));
    }

    // Batch 1011: Nahiri, the Harbinger's -8 ("search your library for an artifact or creature card, put it onto the battlefield,
    // then shuffle. it gains haste. return it to your hand at the beginning of the next end step") gave Emrakul no haste and
    // never returned it.
    [Fact]
    public void Nahiri_the_Harbinger_ultimate_gives_haste_and_returns_the_card()
    {
        var game = Start(new HeuristicAgent(1));
        var nahiri = Put(game, Cards.Named("Nahiri, the Harbinger"), P0, Zone.Battlefield);
        var bear = Put(game, Cards.Vanilla("Big Bear", "{3}{G}", 4, 4, "Bear"), P0, Zone.Library);
        var ultimate = game.State.Object(nahiri).Card.Abilities.OfType<MTGRulesIR.Model.LoyaltyAbility>().Last();
        Interpreter.Execute(ultimate.Effect, new EffectContext(game, P0, nahiri, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Contains("Haste", Characteristics.Of(game.State, game.State.Object(bear)).Keywords);
        // Negative case: until the end step it stays.
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        Assert.Equal(Zone.Hand, (game.State.Object(bear) ?? game.State.Player(P0).Hand.Select(game.State.Object).First(x => x.Card.Name == "Big Bear")).Zone);
    }

    // Batch 1011: Lukka, Coppercoat Outcast's +1 exiled a creature card with "you may cast this card from exile as long as you
    // control a lukka planeswalker", but it was never castable: the granted permission wasn't one the engine read.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_creature_Lukka_exiled_is_castable_while_Lukka_stays(bool lukkaStays)
    {
        var game = Start();
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var lukka = Put(game, Cards.Named("Lukka, Coppercoat Outcast"), P0, Zone.Battlefield);
        var bear = Put(game, Cards.Vanilla("Big Bear", "{3}{G}", 4, 4, "Bear"), P0, Zone.Library);
        // On top: the +1 exiles the top three.
        game.Emit(new LibraryShuffled(P0, [bear, .. game.State.Player(P0).Library.Where(x => x != bear)]));
        var plus = game.State.Object(lukka).Card.Abilities.OfType<MTGRulesIR.Model.LoyaltyAbility>().First();
        Interpreter.Execute(plus.Effect, new EffectContext(game, P0, lukka, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        if (!lukkaStays)
            game.MoveToZone(lukka, Zone.Graveyard, P0);
        // Negative case: with no Lukka, it can't be cast.
        Assert.Equal(lukkaStays, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == bear));
    }
}
