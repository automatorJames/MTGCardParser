using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and ninety-five: a keyword cost to prevent an effect, and excess noncombat damage.
/// </summary>
public sealed class EngineRoundOneHundredNinetyFiveTests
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
    [InlineData(true, 4)]
    [InlineData(false, 3)]
    public void WaterbendingLessonDiscardsUnlessYouWaterbend(bool pay, int hand)
    {
        var game = Started(new EagerAgent(pay));
        Put(game, Bear("Kept"), 0, Zone.Hand);
        for (var i = 0; i < 3; i++)
            Put(game, Bear(), 0, Zone.Library);
        Flush(game);

        CastOnly(game, Cards.Named("Waterbending Lesson"));
        Settle(game);

        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
    }

    [Theory]
    [InlineData("Lightning Bolt", 19)]
    [InlineData("Shock", 20)]
    public void ToralfDealsTheExcessOfNoncombatDamage(string burn, int life)
    {
        var game = Started();
        Put(game, Cards.Named("Toralf, God of Fury // Toralf's Hammer"), 0);
        var bear = Put(game, Bear(), 1);
        Flush(game);

        CastOnly(game, Cards.Named(burn));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(life, game.State.Player(P1).Life);
    }

    [Fact]
    public void ToralfCountsAPlaneswalkersLoyaltyAsWhatIsLethal()
    {
        var game = Started();
        Put(game, Cards.Named("Toralf, God of Fury // Toralf's Hammer"), 0);
        var jace = Put(game, Cards.Named("Jace Beleren"), 1);
        game.Emit(new CountersChanged(jace, "loyalty", 2 - game.State.Object(jace).CountersOf("loyalty")));
        Flush(game);

        CastOnly(game, Cards.Named("Lightning Bolt"));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, jace));
        Assert.Equal(19, game.State.Player(P1).Life);
    }

    [Theory]
    [InlineData(true, 2, Zone.Exile)]
    [InlineData(false, 1, Zone.Graveyard)]
    public void UrzasTomeAsksYouToExileAHistoricCard(bool exile, int hand, Zone ringEnds)
    {
        // Found on the way: "discard a card unless you exile a historic card" asked an opponent.
        var game = Started(new EagerAgent(exile));
        var tome = Put(game, Cards.Named("Urza's Tome"), 0);
        var ring = Put(game, Cards.Named("Sol Ring"), 0, Zone.Graveyard);
        Put(game, Bear("Kept"), 0, Zone.Hand);
        Put(game, Bear(), 0, Zone.Library);
        Flush(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == tome), P0);
        Settle(game);

        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
        Assert.Equal(ringEnds, Where(game, ring));
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 18)]
    public void DelayingShieldAsksYouToPayForEachDelayCounter(bool pay, int life)
    {
        // Found on the way: "you lose 1 life unless you pay {1}{w}" asked an opponent.
        var game = Started(new EagerAgent(pay));
        var shield = Put(game, Cards.Named("Delaying Shield"), 0);
        game.Emit(new CountersChanged(shield, "delay", 2));
        Flush(game);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(life, game.State.Player(P0).Life);
    }
}
