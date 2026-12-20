using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Quantities over cards as well as permanents, and the "costs that contain {x}" mana restriction: "where x is the greatest
/// power among creatures you control and creature cards in your graveyard" (Ambitious Dragonborn), "… among other dragons
/// you control and dragon cards in your graveyard" (Skanos Dragonheart, not counting itself), "the total mana value of
/// instant and sorcery cards in your graveyard" (Inferno Project), "spend this mana only on costs that contain {x}" (Rosheen
/// Meanderer).
/// </summary>
public sealed class StaticQuantityTests
{
    static readonly PlayerId P0 = new(0);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static void Lands(Game game, string land, int count)
    {
        foreach (var _ in Enumerable.Range(0, count))
            Put(game, Cards.Basic(land));
    }

    [Fact]
    public void Ambitious_dragonborn_enters_with_the_greatest_power_among_your_creatures_and_creature_cards()
    {
        var game = Started();
        Lands(game, "Forest", 4);
        Put(game, Cards.Named("Grizzly Bears"));
        Put(game, Cards.Named("Craw Wurm"), Zone.Graveyard);
        var dragonborn = Put(game, Cards.Named("Ambitious Dragonborn"), Zone.Hand);

        Cast(game, dragonborn);

        Assert.Equal(6, game.State.Object(dragonborn).CountersOf("+1/+1"));
    }

    [Fact]
    public void Inferno_project_enters_with_the_total_mana_value_of_instants_and_sorceries_in_your_graveyard()
    {
        var game = Started();
        Lands(game, "Mountain", 7);
        Put(game, Cards.Named("Lightning Bolt"), Zone.Graveyard);
        Put(game, Cards.Named("Opt"), Zone.Graveyard);
        Put(game, Cards.Named("Craw Wurm"), Zone.Graveyard);
        var project = Put(game, Cards.Named("Inferno Project"), Zone.Hand);

        Cast(game, project);

        Assert.Equal(2, game.State.Object(project).CountersOf("+1/+1"));
    }

    [Fact]
    public void Skanos_dragonheart_counts_other_dragons_not_itself()
    {
        var game = Started();
        var skanos = Put(game, Cards.Named("Skanos Dragonheart"));
        // (A 0/0 that entered with counters for Skanos's power, and two more: 6/6.)
        var other = Put(game, Cards.Named("Ambitious Dragonborn"));
        game.Emit(new CountersChanged(other, "+1/+1", 2));
        var otherPower = Characteristics.Of(game.State, game.State.Object(other)).Power;
        // What "the greatest power among other dragons you control and dragon cards in your graveyard" lowers to.
        Selector Dragons(bool cards) => new ObjectSelector(Quantifier.All, cards
            ? new ObjectFilter(Kinds: [new Term("Card", "ObjectKind")], Qualifiers: [new Qualifier("Dragon", Vocabulary: "CreatureType")], Zone: new ZoneRef("Graveyard", new PlayerSelector(PlayerKind.You)))
            : new ObjectFilter(Kinds: [new Term("Dragon", "CreatureType")], Controller: new Controlled(new PlayerSelector(PlayerKind.You), "Control")));
        var greatest = new Extreme("Power", new Union([Dragons(false), Dragons(true)]), Other: true);
        var ctx = new EffectContext(game, P0, skanos, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

        Assert.Equal(otherPower, Quantities.Evaluate(greatest, ctx));
        // With the other dragon smaller than Skanos, Skanos still leaves itself out.
        game.Emit(new CountersChanged(other, "+1/+1", -5));
        Assert.Equal(1, Quantities.Evaluate(greatest, ctx));
    }

    [Theory]
    [InlineData("Endless One", true)]
    [InlineData("Juggernaut", false)]
    public void Rosheen_meanderer_mana_pays_only_costs_with_x(string spell, bool castable)
    {
        var game = Started();
        Put(game, Cards.Named("Rosheen Meanderer"));
        var card = Put(game, Cards.Named(spell), Zone.Hand);

        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card));
    }
}
