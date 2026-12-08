using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and seventy-four: override batch 80 — a process repeated for each permanent type, and two
/// replacements said in one line.
/// </summary>
public sealed class EngineRoundOneHundredSeventyFourTests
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

    [Fact]
    public void LinessasGrandeurReturnsACreatureArtifactEnchantmentAndLand()
    {
        var game = Started();
        var linessa = Put(game, Cards.Named("Linessa, Zephyr Mage"), 0);
        Put(game, Cards.Named("Linessa, Zephyr Mage"), 0, Zone.Hand);
        var theirs = new[]
        {
            Put(game, Cards.Named("Grizzly Bears"), 1),
            Put(game, Cards.Named("Millstone"), 1),
            Put(game, Cards.Named("Glorious Anthem"), 1),
            Put(game, Cards.Basic("Plains"), 1),
        };

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == linessa), P0);
        Settle(game);

        Assert.All(theirs, id => Assert.Equal(Zone.Hand, Where(game, id)));
    }

    [Fact]
    public void AnafenzaExilesAnOpponentsDyingCreatureAndCreatureCardsBoundForTheirGraveyard()
    {
        var game = Started();
        Put(game, Cards.Named("Anafenza, the Foremost"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);
        var giant = Put(game, Cards.Named("Hill Giant"), 1, Zone.Hand);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        var ours = Put(game, Cards.Named("Elite Vanguard"), 0);

        game.Destroy(bear);
        game.Discard(P1, giant);
        game.Discard(P1, bolt);
        game.Destroy(ours);
        Settle(game);

        Assert.True(Where(game, bear) == Zone.Exile, $"bear {Where(game, bear)}");
        Assert.True(Where(game, giant) == Zone.Exile, $"giant {Where(game, giant)}");
        Assert.Equal(Zone.Graveyard, Where(game, bolt));
        Assert.Equal(Zone.Graveyard, Where(game, ours));
    }
}
