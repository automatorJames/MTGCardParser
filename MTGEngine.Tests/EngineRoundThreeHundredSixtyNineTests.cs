using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and sixty-nine (override batch 258): "the exiled cards used to craft it" - each material marked
/// with the card it crafted (Game.CraftedInto); Jadeheart Attendant gains their mana value, Mastercraft Raptor's power is their
/// total power.
/// </summary>
public sealed class EngineRoundThreeHundredSixtyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    static void Craft(Game game, ObjectId artifact, int mana)
    {
        game.Emit(new ManaAdded(P0, Color.Green, mana));
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == artifact), P0);
        Settle(game);
    }

    [Fact]
    public void JadeheartGainsTheMaterialsManaValue()
    {
        var game = Started();
        var seedstones = Put(game, Cards.Named("Jade Seedstones // Jadeheart Attendant"), 0);
        Put(game, Cards.Named("Serra Angel"), 0, Zone.Graveyard);

        Craft(game, seedstones, 7);

        Assert.True(game.State.Object(seedstones).Transformed);
        Assert.Equal(Zone.Battlefield, game.State.Object(seedstones).Zone);
        Assert.Equal(25, game.State.Player(P0).Life);
    }

    [Fact]
    public void TheRaptorsPowerIsItsMaterialsPower()
    {
        var game = Started();
        var lattice = Put(game, Cards.Named("Saheeli's Lattice // Mastercraft Raptor"), 0);
        Put(game, Creature("Old Rex", "{3}{R}", 5, 4, "Dinosaur"), 0, Zone.Graveyard);

        Craft(game, lattice, 4);

        Assert.True(game.State.Object(lattice).Transformed);
        Assert.Equal(5, Stats(game, lattice).Power);
    }

    [Fact]
    public void WithSeveralDinosaursThePowerIsTheirTotal()
    {
        var game = Started();
        var lattice = Put(game, Cards.Named("Saheeli's Lattice // Mastercraft Raptor"), 0);
        var rex = Put(game, Creature("Old Rex", "{3}{R}", 5, 4, "Dinosaur"), 0, Zone.Graveyard);
        var pup = Put(game, Creature("Raptor Pup", "{1}{R}", 3, 1, "Dinosaur"), 0, Zone.Graveyard);

        Craft(game, lattice, 4);

        var exiled = new[] { rex, pup }.Where(x => game.State.Object(x).Zone == Zone.Exile).ToList();
        Assert.NotEmpty(exiled);
        Assert.Equal(exiled.Sum(x => game.State.Object(x).Card.Power ?? 0), Stats(game, lattice).Power);
    }

    [Fact]
    public void WithoutADinosaurThereIsNoCraft()
    {
        var game = Started();
        var lattice = Put(game, Cards.Named("Saheeli's Lattice // Mastercraft Raptor"), 0);
        Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        game.Emit(new ManaAdded(P0, Color.Red, 5));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == lattice);
    }

    [Fact]
    public void AnAttendantThatWasntCraftedGainsNothing()
    {
        var game = Started();
        var seedstones = Put(game, Cards.Named("Jade Seedstones // Jadeheart Attendant"), 0, Zone.Hand);
        Put(game, Cards.Named("Serra Angel"), 0, Zone.Exile);
        game.Emit(new Transformed(seedstones));
        game.MoveToZone(seedstones, Zone.Battlefield);
        Settle(game);

        Assert.Equal(20, game.State.Player(P0).Life);
    }
}
