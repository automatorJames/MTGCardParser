using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and sixty-nine: override batch 76 — destroyed only if it has the least power, a discarded
/// card's colors — and an instant's damage to an opponent or battle.
/// </summary>
public sealed class EngineRoundOneHundredSixtyNineTests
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

    [Theory]
    [InlineData("Grizzly Bears", "Hill Giant", true)]
    [InlineData("Hill Giant", "Grizzly Bears", false)]
    [InlineData("Grizzly Bears", "Grizzly Bears", true)]
    public void WretchedBanquetDestroysOnlyTheLeastPowerful(string theirs, string ours, bool destroyed)
    {
        // The opponent's creature is the target; ours is the one it's measured against (a tie counts as least).
        var game = Started();
        var target = Put(game, Cards.Named(theirs), 1);
        Put(game, Cards.Named(ours), 0);
        Flush(game);

        CastOnly(game, Cards.Named("Wretched Banquet"));
        Settle(game);

        Assert.Equal(destroyed ? Zone.Graveyard : Zone.Battlefield, Where(game, target));
    }

    [Theory]
    [InlineData("Boros Charm", 16)]
    [InlineData("Lightning Bolt", 18)]
    public void StormscaleAnarchDealsFourWhenTheDiscardedCardWasMulticolored(string discarded, int life)
    {
        var game = Started();
        var anarch = Put(game, Cards.Named("Stormscale Anarch"), 0);
        Put(game, Cards.Named(discarded), 0, Zone.Hand);
        Flush(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == anarch), P0);
        Settle(game);

        Assert.Equal(life, game.State.Player(P1).Life);
    }

    [Fact]
    public void SatyrFiredancerHitsACreatureWhenYourInstantDamagesAnOpponent()
    {
        // Found on the way: a spell dealing damage was judged as a permanent, so "whenever an instant or sorcery spell you
        // control deals damage" never fired.
        var game = Started();
        Put(game, Cards.Named("Satyr Firedancer"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);
        Flush(game);

        var bolt = Put(game, Cards.Named("Lava Spike"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);

        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(Zone.Graveyard, Where(game, bear));
    }

    [Fact]
    public void BloodfeatherPhoenixReturnsWhenYourInstantDamagesAnOpponent()
    {
        var game = Started();
        var phoenix = Put(game, Cards.Named("Bloodfeather Phoenix"), 0, Zone.Graveyard);
        Flush(game);

        CastOnly(game, Cards.Named("Lightning Bolt"));
        Settle(game);

        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(Zone.Battlefield, Where(game, phoenix));
        Assert.True(Characteristics.Of(game.State, game.State.Object(phoenix)).HasKeyword("Haste"));
    }
}
