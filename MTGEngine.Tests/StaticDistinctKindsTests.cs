using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>"This spell costs {1} less to cast for each creature type among creatures you control" (Valiant Changeling), "the number of different powers among creatures you control" (Celebrate the Harvest): a count of distinct creature types or powers.</summary>
public sealed class StaticDistinctKindsTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Theory]
    [InlineData("Craw Wurm", true)]
    [InlineData("Grizzly Bears", false)]
    public void Valiant_changeling_costs_less_for_each_creature_type(string second, bool castable)
    {
        var game = Started();
        foreach (var land in new[] { "Plains", "Plains", "Forest", "Forest", "Forest" })
            Put(game, Cards.Basic(land));
        Put(game, Cards.Named("Grizzly Bears"));
        Put(game, Cards.Named(second));
        var changeling = Put(game, Cards.Named("Valiant Changeling"), Zone.Hand);

        // Bear and Wurm: two types, {3}{W}{W} for five lands; two Bears are one type, {4}{W}{W}.
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == changeling));
    }

    [Fact]
    public void Celebrate_the_harvest_counts_different_powers()
    {
        var game = Started();
        Put(game, Cards.Named("Grizzly Bears"));
        Put(game, Cards.Named("Grizzly Bears"));
        Put(game, Cards.Named("Craw Wurm"));
        // What "where x is the number of different powers among creatures you control" lowers to.
        var powers = new DistinctCount("Powers", new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Controller: new Controlled(new PlayerSelector(PlayerKind.You), "Control"))));

        Assert.Equal(2, Quantities.Evaluate(powers, new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))));
    }
}
