using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Single-card statics read by override 861: Omnath's unspent-mana pump, Liu Bei's named companions, Sword of the Squeak's
/// base power or toughness 1, K-9's ward while untapped, Hooded Horror's "most creatures or tied", and Bloodspore Thrinax's
/// counters for each creature that enters after it.
/// </summary>
public sealed class FixedOneOffStaticsTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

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

    static ObjectId Put(Game game, CardDefinition card, int player = 0)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, int power, int toughness, params string[] supertypes) =>
        new(name, ManaCost.Parse("{1}{G}"), [.. supertypes], ["Creature"], ["Bear"], power, toughness, null, [], [], []);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void OmnathGrowsWithUnspentMana()
    {
        var game = Started();
        var omnath = Put(game, Cards.Named("Omnath, Locus of the Void"));
        var before = Traits(game, omnath).Power;
        game.Emit(new ManaAdded(P0, Color.Green, 3));
        Assert.Equal(before + 3, Traits(game, omnath).Power);
    }

    [Fact]
    public void LiuBeiNeedsANamedCompanion()
    {
        var game = Started();
        var liu = Put(game, Cards.Named("Liu Bei, Lord of Shu"));
        Assert.Equal(2, Traits(game, liu).Power);
        Put(game, Creature("Zhang Fei, Fierce Warrior", 4, 4, "Legendary"));
        Assert.Equal(4, Traits(game, liu).Power);
    }

    [Fact]
    public void SwordOfTheSqueakCountsBaseOnes()
    {
        var game = Started();
        var bearer = Put(game, Creature("Bearer", 3, 3));
        var sword = Put(game, Cards.Named("Sword of the Squeak"));
        game.Emit(new Attached(sword, bearer));
        Put(game, Creature("Mouse", 1, 3));
        Put(game, Creature("Wall", 0, 1));
        Put(game, Creature("Bear", 2, 2));
        Assert.Equal(3 + 2, Traits(game, bearer).Power);
    }

    [Fact]
    public void K9WardsOtherLegendsWhileUntapped()
    {
        var game = Started();
        var k9 = Put(game, Cards.Named("K-9, Mark I"));
        var legend = Put(game, Creature("Legend", 2, 2, "Legendary"));
        var plain = Put(game, Creature("Plain", 2, 2));
        Assert.True(Traits(game, legend).HasKeyword("Ward"));
        Assert.False(Traits(game, plain).HasKeyword("Ward"));
        game.Emit(new Tapped(k9));
        Assert.False(Traits(game, legend).HasKeyword("Ward"));
    }

    [Fact]
    public void BloodsporeThrinaxPassesItsCountersOn()
    {
        var game = Started();
        var thrinax = Put(game, Cards.Named("Bloodspore Thrinax"));
        game.Emit(new CountersChanged(thrinax, "+1/+1", 2));
        var bear = Put(game, Creature("Bear", 2, 2));
        Assert.Equal(2, game.State.Object(bear).CountersOf("+1/+1"));
    }
}
