using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and fifteen: offering, and lines a kin card already says (override batch 110).
/// </summary>
public sealed class EngineRoundTwoHundredFifteenTests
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

    const int Offering = -37;

    static CardDefinition Rat(string cost) => Cards.Vanilla("Rat", cost, 1, 1) with { Subtypes = ["Rat"] };

    static Game InUpkeep(int swamps, CardDefinition rat, out ObjectId patron, out ObjectId? fodder)
    {
        var game = Started();
        for (var i = 0; i < swamps; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        fodder = rat is null ? null : Put(game, rat, 0);
        patron = Put(game, Cards.Named("Patron of the Nezumi"), 0, Zone.Hand);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        return game;
    }

    static bool Offered(Game game, ObjectId patron) =>
        game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == patron && x.Alternative == Offering);

    [Fact]
    public void PatronOfTheNezumiIsOfferedAtInstantSpeedForTheDifference()
    {
        var game = InUpkeep(5, Rat("{1}{B}"), out var patron, out var rat);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == patron && x.Alternative != Offering);
        Assert.True(Offered(game, patron));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == patron && x.Alternative == Offering), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, patron));
        Assert.Equal(Zone.Graveyard, Where(game, rat.Value));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Swamp"), x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData(4, "{1}{B}", false)]
    [InlineData(5, "{W}{W}", true)]
    [InlineData(4, "{W}{W}", false)]
    [InlineData(3, "{3}{B}{B}", true)]
    public void OfferingTakesTheSacrificedCreaturesManaCostColorForColor(int swamps, string ratCost, bool offered)
    {
        var game = InUpkeep(swamps, Rat(ratCost), out var patron, out _);

        Assert.Equal(offered, Offered(game, patron));
    }

    [Fact]
    public void OfferingNeedsACreatureOfTheNamedType()
    {
        var game = InUpkeep(7, Bear(), out var patron, out _);

        Assert.False(Offered(game, patron));
    }

    [Fact]
    public void HaveForDinnerMakesAHumanAndAFood()
    {
        var game = Started();
        Flush(game);
        var card = Put(game, Cards.Named("Devouring Sugarmaw // Have for Dinner"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == Game.BackFaceCast), P0);
        Settle(game);

        Assert.Equal(1, OnBattlefield(game, "Human"));
        Assert.Equal(1, OnBattlefield(game, "Food"));
        Assert.Equal(Zone.Exile, Where(game, card));
    }
}
