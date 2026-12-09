using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and six: where mana came from, for "for each mana from a treasure spent to cast it".
/// </summary>
public sealed class EngineRoundTwoHundredSixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int OnBattlefield(Game game, string name) => game.State.Battlefield.Count(x => x.Card.Name == name || x.Card.Subtypes.Contains(name));

    /// <summary>A treasure for <paramref name="player"/>, its mana ability activated: one mana of the color the agent picks, from it.</summary>
    static ObjectId CrackTreasure(Game game)
    {
        var treasure = game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == treasure), P0);
        return treasure;
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void KalainCountersForEachManaFromATreasureSpentOnTheCreature(bool treasure, int counters)
    {
        var game = Started();
        Put(game, Cards.Named("Kalain, Reclusive Painter"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        if (treasure)
            CrackTreasure(game);
        else
            Put(game, Cards.Basic("Forest"), 0);
        Assert.Equal(treasure ? 1 : 0, game.State.Player(P0).Pool.Total);
        var bear = Put(game, Bear(), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(counters, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Fact]
    public void BatColonyMakesABatForEachManaFromACaveSpentToCastIt()
    {
        var game = Started();
        Put(game, Cards.Named("Volatile Fault"), 0);
        Put(game, Cards.Named("Volatile Fault"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        var colony = Put(game, Cards.Named("Bat Colony"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == colony), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, colony));
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Bat")));
    }

    [Fact]
    public void SpoilsOfTheHuntPumpsForTreasureManaThenTheCreatureDealsItsOwnPower()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var victim = Put(game, Cards.Vanilla("Victim", "{3}{G}", 3, 3), 1);
        Put(game, Cards.Basic("Forest"), 0);
        CrackTreasure(game);
        CrackTreasure(game);
        var spoils = Put(game, Cards.Named("Spoils of the Hunt"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spoils), P0);
        Settle(game);

        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(bear)).Power);
        Assert.Equal(Zone.Graveyard, Where(game, victim));
    }
}
