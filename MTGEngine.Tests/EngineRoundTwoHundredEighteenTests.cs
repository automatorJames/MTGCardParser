using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and eighteen: additional blocks per equipment, unblocked damage for each non-human, and a sacrificed egg returning (override batch 113).
/// </summary>
public sealed class EngineRoundTwoHundredEighteenTests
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

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void KembasLegionBlocksOneMorePerEquipment()
    {
        var game = Started();
        var legion = Put(game, Cards.Named("Kemba's Legion"), 0);
        Assert.Equal(0, Traits(game, legion).ExtraBlocks);

        var first = Put(game, Cards.Named("Bonesplitter"), 0);
        game.Emit(new Attached(first, legion));
        Assert.Equal(1, Traits(game, legion).ExtraBlocks);

        var second = Put(game, Cards.Named("Bonesplitter"), 0);
        game.Emit(new Attached(second, legion));
        Assert.Equal(2, Traits(game, legion).ExtraBlocks);
    }

    [Fact]
    public void ZilorthaLetsNonHumansAssignDamageAsThoughUnblocked()
    {
        var game = Started();
        Put(game, Cards.Named("Invasion of Ikoria // Zilortha, Apex of Ikoria"), 0);
        var zilortha = game.State.Battlefield.Single(x => x.Card.Name.StartsWith("Invasion of Ikoria", StringComparison.Ordinal)).Id;
        game.Emit(new Transformed(zilortha));
        var bear = Put(game, Bear(), 0);
        var human = Put(game, Cards.Vanilla("Soldier", "{W}", 1, 1) with { Subtypes = ["Human", "Soldier"] }, 0);
        var theirs = Put(game, Bear(), 1);

        Assert.True(Traits(game, bear).Has("AssignsDamageAsThoughUnblocked"));
        Assert.False(Traits(game, human).Has("AssignsDamageAsThoughUnblocked"));
        Assert.False(Traits(game, theirs).Has("AssignsDamageAsThoughUnblocked"));
    }

    [Fact]
    public void BiolumeEggReturnsTransformedAtTheNextEndStepWhenSacrificed()
    {
        var game = Started();
        var egg = Put(game, Cards.Named("Biolume Egg // Biolume Serpent"), 0);

        Assert.True(game.Sacrifice(P0, egg));
        Settle(game);
        Assert.Equal(Zone.Graveyard, Where(game, egg));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        var serpent = Assert.Single(game.State.Battlefield, x => x.Card.Name == "Biolume Serpent");
        Assert.True(serpent.Transformed);
        Assert.Equal(P0, serpent.Controller);
    }

    [Fact]
    public void BiolumeEggDyingAnotherWayStaysDead()
    {
        var game = Started();
        var egg = Put(game, Cards.Named("Biolume Egg // Biolume Serpent"), 0);

        game.Destroy(egg);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, egg));
    }
}
