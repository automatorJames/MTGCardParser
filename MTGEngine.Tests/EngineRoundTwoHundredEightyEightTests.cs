using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and eighty-eight (override batch 177):
/// <c>History.ObjectEvents.Sacrificed</c> (Urza's Miter), Shizuko Caller of Autumn, Sway of the Stars,
/// Reversal of Fortune, Coax from the Blind Eternities, and Wandering Archaic // Explore the Vastlands.
/// </summary>
public sealed class EngineRoundTwoHundredEightyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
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
            game.Emit(new ManaAdded(new PlayerId(player), color, 10));
    }

    // ---- 1. Shizuko, Caller of Autumn ----

    [Fact]
    public void ShizukoAddsThreeGreenAndKeepsManaForActivePlayerOnUpkeep()
    {
        var game = Started();
        Put(game, Cards.Named("Shizuko, Caller of Autumn"), 0);

        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.Equal(3, game.State.Player(P1).Pool.Total);
        Assert.Equal(game.State.Turn, Assert.Single(game.State.Player(P1).KeptManaList).UntilTurn);
    }

    // ---- 2. Sway of the Stars ----

    [Fact]
    public void SwayOfTheStarsShufflesEverythingDrawsSevenAndSetsLifeToSeven()
    {
        var game = Started();
        Flush(game);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var gyCard = Put(game, Cards.Basic("Swamp"), 1, Zone.Graveyard);
        var sway = Put(game, Cards.Named("Sway of the Stars"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == sway), P0);
        Settle(game);

        Assert.Empty(game.State.Battlefield);
        Assert.Equal(7, game.State.Player(P0).Hand.Count);
        Assert.Equal(7, game.State.Player(P1).Hand.Count);
        Assert.Equal(7, game.State.Player(P0).Life);
        Assert.Equal(7, game.State.Player(P1).Life);
        Assert.NotEqual(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.NotEqual(Zone.Graveyard, game.State.Object(gyCard).Zone);
    }

    // ---- 3. Reversal of Fortune ----

    [Fact]
    public void ReversalOfFortuneCopiesOpponentsInstantAndCastsItFree()
    {
        var game = Started();
        Flush(game);
        var oppBolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        var reversal = Put(game, Cards.Named("Reversal of Fortune"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == reversal), P0);
        Settle(game);

        // Opponent took 3 from the free cast copy, and still has their original Lightning Bolt in hand.
        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(Zone.Hand, game.State.Object(oppBolt).Zone);
    }

    // ---- 4. Coax from the Blind Eternities ----

    [Fact]
    public void CoaxFromTheBlindEternitiesReturnsExiledEldraziToHand()
    {
        var game = Started();
        Flush(game);
        var eldraziCard = Cards.Vanilla("Eldrazi", "{6}", 5, 5) with { Subtypes = ["Eldrazi"] };
        var eldrazi = Put(game, eldraziCard, 0, Zone.Exile);
        var coax = Put(game, Cards.Named("Coax from the Blind Eternities"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == coax), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(eldrazi).Zone);
    }

    // ---- 5. Urza's Miter ----

    [Fact]
    public void UrzasMiterDrawsWhenArtifactIsDestroyedButNotWhenSacrificed()
    {
        var game = Started();
        Flush(game);
        Put(game, Cards.Named("Urza's Miter"), 0);
        var relic1 = Put(game, Cards.Named("Lens of Clarity"), 0);
        var relic2 = Put(game, Cards.Named("Lens of Clarity"), 0);
        var handBefore = game.State.Player(P0).Hand.Count;

        // Destroyed (not sacrificed) -> triggers, pays {3}, draws 1.
        game.Destroy(relic1);
        Settle(game);
        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);

        // Sacrificed -> does NOT trigger.
        game.Sacrifice(P0, relic2);
        Settle(game);
        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);
    }

    // ---- 6. Wandering Archaic // Explore the Vastlands ----

    [Fact]
    public void ExploreTheVastlandsFindsLandAndInstantAndGainsThreeLife()
    {
        var game = Started();
        Flush(game);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        var land = Put(game, Cards.Basic("Island"), 0, Zone.Library);
        var card = Put(game, Cards.Named("Wandering Archaic // Explore the Vastlands"), 0, Zone.Hand);

        var castBack = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && x.Alternative == Game.BackFaceCast);
        Assert.NotNull(castBack);
        game.Take(castBack, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(bolt).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(land).Zone);
        Assert.Equal(23, game.State.Player(P0).Life);
        Assert.Equal(23, game.State.Player(P1).Life);
    }
}
