using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and seventy-six: modular—sunburst, override batch 81 — a token with devour — and tokens entering
/// under the replacements that apply to entering permanents.
/// </summary>
public sealed class EngineRoundOneHundredSeventySixTests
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
    public void DragonBroodmothersTokenDevoursTwoCountersForEachCreatureSacrificed()
    {
        var game = Started();
        Put(game, Cards.Named("Dragon Broodmother"), 0);
        var bears = new[] { Put(game, Cards.Named("Grizzly Bears"), 0), Put(game, Cards.Named("Grizzly Bears"), 0) };

        game.PlayTurn(P0);

        var token = Assert.Single(game.State.Battlefield, x => x.IsToken && x.Card.Subtypes.Contains("Dragon"));
        var eaten = game.Log.OfType<ZoneMoved>().Count(x => x is { From: Zone.Battlefield, To: Zone.Graveyard } && game.State.Object(x.Object)?.Owner == P0);
        Assert.True(eaten >= 2, $"eaten {eaten}");
        Assert.Equal(2 * eaten, token.CountersOf("+1/+1"));
        Assert.All(bears, id => Assert.Equal(Zone.Graveyard, Where(game, id)));
    }

    [Fact]
    public void ArcboundWandererEntersWithACounterForEachColorSpentAndPassesThemOnWhenItDies()
    {
        var game = Started();
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        game.Emit(new ManaAdded(P0, Color.Green, 3));
        var wanderer = CastOnly(game, Cards.Named("Arcbound Wanderer"));
        Settle(game);
        Assert.Equal(2, game.State.Object(wanderer).CountersOf("+1/+1"));

        var ornithopter = Put(game, Cards.Named("Ornithopter"), 0);
        game.Destroy(wanderer);
        Settle(game);

        Assert.Equal(2, game.State.Object(ornithopter).CountersOf("+1/+1"));
    }

    [Fact]
    public void ATokenEntersTappedUnderAnOpponentsAuthorityOfTheConsuls()
    {
        // Found on the way: tokens entered without the replacements that apply to entering permanents.
        var game = Started();
        Put(game, Cards.Named("Authority of the Consuls"), 1);
        Flush(game);

        CastOnly(game, Cards.Named("Raise the Alarm"));
        Settle(game);

        var soldiers = game.State.Battlefield.Where(x => x.IsToken && x.Controller == P0).ToList();
        Assert.Equal(2, soldiers.Count);
        Assert.All(soldiers, x => Assert.True(x.Tapped));
    }

    [Fact]
    public void ATokenEntersWithGrumgullysAdditionalCounter()
    {
        var game = Started();
        Put(game, Cards.Named("Grumgully, the Generous"), 0);
        Flush(game);

        CastOnly(game, Cards.Named("Dragon Fodder"));
        Settle(game);

        var goblins = game.State.Battlefield.Where(x => x.IsToken && x.Controller == P0).ToList();
        Assert.Equal(2, goblins.Count);
        Assert.All(goblins, x => Assert.Equal(1, x.CountersOf("+1/+1")));
    }
}
